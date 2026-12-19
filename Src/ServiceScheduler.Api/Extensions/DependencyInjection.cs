using Microsoft.OpenApi;
using ServiceScheduler.Api.Helpers;
using ServiceScheduler.Api.Settings;

namespace ServiceScheduler.Api.Extensions;

public static class DependencyInjection
{
    private const string ApiTitle = "Service Scheduler API";

    private const string ApiDescription =
        """
        Books vehicle service appointments for a dealership.

        A booking succeeds only if a service bay **and** a technician qualified for the service type are both free
        for the whole appointment. The server picks the bay and the technician, and works out the end time from the
        service type's duration.

        **Every response has the same body:** `Success`, `Code`, `Message`, `DetailMessage` and `Data`. `Code` says
        exactly what happened; `Data` holds the result on success and is `null` on an error.

        | Code | HTTP status | Meaning |
        |---|---|---|
        | 0 to 5 | 200 or 201 | Success |
        | 1002 | 400 | The request is not valid |
        | 1003 | 404 | Not found |
        | 1300 to 1304 | 409 | The time is not available |
        | 1400 to 1408 | 422 | The request breaks a booking rule |
        | 1101 | 503 | The database cannot be reached |
        | 1001 | 500 | Unexpected error |

        **Names and times.** Property and parameter names are PascalCase. Times are ISO 8601 and are returned in UTC.

        **Tracing.** Every response has an `X-Trace-Id` header. Quote it when reporting a problem.
        """;

    public static IServiceCollection AddExtensions(this IServiceCollection services, IConfiguration configuration)
    {
        // One set of business counters and timers for the whole application.
        services.AddSingleton<SchedulerMetrics>();

        var openTelemetry = configuration.GetSection(OpenTelemetrySetting.SectionName).Get<OpenTelemetrySetting>() ?? new();

        services.AddStructuredLogging(configuration, openTelemetry);
        services.AddTracingAndMetrics(configuration, openTelemetry);

        services.AddOpenApi(options =>
        {
            // The title and introduction shown at the top of Swagger UI, and the text beside each group of endpoints.
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = ApiTitle;
                document.Info.Version = configuration["Version"];
                document.Info.Description = ApiDescription;

                document.Tags = new HashSet<OpenApiTag>
                {
                    new() { Name = "Appointments", Description = "Book a service appointment and read it back." },
                    new() { Name = "Availability", Description = "Find the free start times before booking." }
                };

                return Task.CompletedTask;
            });

            options.AddSchemaTransformer((schema, context, _) =>
            {
                // Times are written by a custom JSON converter, so the generator has to be told what they look like.
                if (context.JsonTypeInfo.Type == typeof(DateTimeOffset))
                {
                    schema.Type = JsonSchemaType.String;
                    schema.Format = "date-time";
                }

                return Task.CompletedTask;
            });
        });

        return services;
    }
}
