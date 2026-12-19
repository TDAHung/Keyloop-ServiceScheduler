using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Enrichers.Span;
using Serilog.Sinks.Grafana.Loki;
using ServiceScheduler.Api.Helpers;
using ServiceScheduler.Api.Settings;

namespace ServiceScheduler.Api.Extensions;

/// <summary>Logs, traces and metrics. Where they are sent comes from the <c>OpenTelemetry</c> settings section; an
/// empty address switches that destination off, so the API also runs with no monitoring stack beside it.</summary>
public static class ObservabilityExtensions
{
    /// <summary>The label Loki files the logs under, and the label Prometheus puts on the metrics.</summary>
    private const string ServiceNameLabel = "service_name";

    /// <summary>Requests for the API documentation are not worth a trace.</summary>
    private static readonly string[] UntracedPaths = ["/swagger", "/openapi"];

    /// <summary>Structured logs through Serilog. Sinks, levels and format are read from the <c>Serilog</c> settings
    /// section; the Loki sink is added here when <c>OpenTelemetry:LokiUrl</c> is set. Every line written during a
    /// request carries that request's trace ID, which is how Grafana links a log line to its trace.</summary>
    public static IServiceCollection AddStructuredLogging(
        this IServiceCollection services, IConfiguration configuration, OpenTelemetrySetting setting)
        => services.AddSerilog(logger =>
        {
            logger
                .ReadFrom.Configuration(configuration)
                .Enrich.WithSpan()
                .Enrich.WithProperty("Service", setting.ServiceName);

            if (!string.IsNullOrWhiteSpace(setting.LokiUrl))
            {
                logger.WriteTo.GrafanaLoki(
                    setting.LokiUrl,
                    labels: [new LokiLabel { Key = ServiceNameLabel, Value = setting.ServiceName }]);
            }
        });

    /// <summary>Traces and metrics through OpenTelemetry, for incoming requests, outgoing HTTP calls, database
    /// commands and the .NET runtime, plus the scheduler's own business metrics. They are exported over OTLP to the
    /// collector when an address is set.</summary>
    public static IServiceCollection AddTracingAndMetrics(
        this IServiceCollection services, IConfiguration configuration, OpenTelemetrySetting setting)
    {
        var version = configuration["Version"];

        // The log uploads to Loki are the API's own housekeeping, not part of any request, so they get no trace.
        var lokiAddress = Uri.TryCreate(setting.LokiUrl, UriKind.Absolute, out var lokiUri) ? lokiUri.Authority : null;

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(
                setting.ServiceName, serviceVersion: string.IsNullOrWhiteSpace(version) ? null : version))
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(options => options.Filter = context =>
                        !UntracedPaths.Any(path => context.Request.Path.StartsWithSegments(path)))
                    .AddHttpClientInstrumentation(options => options.FilterHttpRequestMessage = request =>
                        lokiAddress is null
                        || !string.Equals(request.RequestUri?.Authority, lokiAddress, StringComparison.OrdinalIgnoreCase))
                    .AddNpgsql();

                if (!string.IsNullOrWhiteSpace(setting.OtlpTraceEndpoint))
                    tracing.AddOtlpExporter(exporter => exporter.Endpoint = new Uri(setting.OtlpTraceEndpoint));
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddNpgsqlInstrumentation()
                    .AddMeter(SchedulerMetrics.MeterName);

                if (!string.IsNullOrWhiteSpace(setting.OtlpMetricEndpoint))
                    metrics.AddOtlpExporter(exporter => exporter.Endpoint = new Uri(setting.OtlpMetricEndpoint));
            });

        return services;
    }
}
