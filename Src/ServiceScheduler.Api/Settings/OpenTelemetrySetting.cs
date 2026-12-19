namespace ServiceScheduler.Api.Settings;

public class OpenTelemetrySetting
{
    public const string SectionName = "OpenTelemetry";
    public string ServiceName { get; init; } = "ServiceSchedulerApi";
    public string OtlpTraceEndpoint { get; init; } = string.Empty;
    public string OtlpMetricEndpoint { get; init; } = string.Empty;
    public string LokiUrl { get; init; } = string.Empty;
}
