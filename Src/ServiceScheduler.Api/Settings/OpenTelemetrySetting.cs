namespace ServiceScheduler.Api.Settings;

public class OpenTelemetrySetting
{
    public const string SectionName = "OpenTelemtry";
    public string ServiceName { get; init; } = string.Empty;
    public string SerOtlpTraceEndpointviceName { get; init; } = string.Empty;
    public string OtlpMetricEndpoint { get; init; } = string.Empty;
    public string LokiUrl { get; init; } = string.Empty;
}
