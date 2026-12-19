namespace ServiceScheduler.Api.Models;

public class ServiceType
{
    public Guid Id { get; set; }

    /// <summary>Stable code, for example <c>OIL_CHANGE</c>.</summary>
    public required string Code { get; set; }

    public required string Name { get; set; }

    /// <summary>How long the service takes. An appointment ends this many minutes after it starts.</summary>
    public int DurationMinutes { get; set; }
}
