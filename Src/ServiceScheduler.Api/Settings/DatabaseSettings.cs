namespace ServiceScheduler.Api.Settings;

public class DatabaseSettings
{
    public const string SectionName = "Database";
    public bool InitializeOnStartup { get; init; } = false;
}
