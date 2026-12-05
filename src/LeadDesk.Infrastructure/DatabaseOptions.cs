namespace LeadDesk.Infrastructure;

/// <summary>Startup database behaviour. Both switches are off unless configured (Development turns them on).</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public bool MigrateOnStartup { get; init; }

    public bool SeedDemoData { get; init; }
}
