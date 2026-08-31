namespace WindowsCleaner.Models;

public sealed class CleanItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ProviderId { get; set; } = "";
    public string Category { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Path { get; set; } = "";
    public long SizeBytes { get; set; }
    public CleanItemKind Kind { get; set; } = CleanItemKind.File;
    public bool IsSelected { get; set; } = true;
    public bool RequiresElevation { get; set; }
    public Dictionary<string, string> Metadata { get; set; } = new();
}

public enum CleanItemKind
{
    File,
    Directory,
    RecycleBin,
    Registry,
    Other
}

public sealed class CleanResult
{
    public int ItemsProcessed { get; set; }
    public int ItemsSucceeded { get; set; }
    public int ItemsFailed { get; set; }
    public int ItemsSkipped { get; set; }
    public long BytesFreed { get; set; }
    public List<string> Errors { get; set; } = [];
}

public sealed class CleanProgress
{
    public string Message { get; set; } = "";
    public double Percent { get; set; }
    public bool IsIndeterminate { get; set; } = true;
}

public sealed class CleanContext
{
    public AppConfig Config { get; init; } = new();
    public HashSet<string> EnabledProviderIds { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<string> ExcludedPaths { get; init; } = [];
    public IReadOnlyList<string> CookieKeepDomains { get; init; } = [];
    public IProgress<CleanProgress>? Progress { get; init; }
}

public sealed class RegistryIssue
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public string Hive { get; set; } = "";
    public string KeyPath { get; set; } = "";
    public string? ValueName { get; set; }
    public string? ValueData { get; set; }
    public bool IsSelected { get; set; } = true;
}

public sealed class HealthCheckItem
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public long SizeBytes { get; set; }
    public HealthSeverity Severity { get; set; } = HealthSeverity.Info;
    public bool IsSelected { get; set; } = true;
    public string ActionId { get; set; } = "";
}

public enum HealthSeverity
{
    Info,
    Warning,
    Critical
}

public enum AppModule
{
    HealthCheck,
    CustomClean,
    Registry,
    Tools
}

public enum ToolKind
{
    Startup,
    Uninstaller,
    BrowserPlugins,
    SystemRestore,
    DiskAnalyzer,
    DuplicateFinder,
    DriveWiper,
    CloudCleaner,
    Performance
}
