using System.Text.Json.Serialization;

namespace WindowsCleaner.Models;

public sealed class AppConfig
{
    [JsonPropertyName("general")]
    public GeneralSettings General { get; set; } = new();

    [JsonPropertyName("clean")]
    public CleanSettings Clean { get; set; } = new();

    [JsonPropertyName("exclusions")]
    public ExclusionSettings Exclusions { get; set; } = new();

    [JsonPropertyName("cookies")]
    public CookieSettings Cookies { get; set; } = new();

    [JsonPropertyName("schedule")]
    public ScheduleSettings Schedule { get; set; } = new();

    [JsonPropertyName("advanced")]
    public AdvancedSettings Advanced { get; set; } = new();
}

public sealed class GeneralSettings
{
    public bool ConfirmBeforeClean { get; set; } = true;
    public bool ConfirmBeforeRegistryFix { get; set; } = true;
    public bool StartMinimized { get; set; }
    public string LastModule { get; set; } = "HealthCheck";
    public string Theme { get; set; } = "system";
}

public sealed class CleanSettings
{
    public bool CleanTemp { get; set; } = true;
    public bool CleanRecycleBin { get; set; } = true;
    public bool CleanThumbnails { get; set; } = true;
    public bool CleanWindowsUpdate { get; set; }
    public bool CleanDeliveryOptimization { get; set; } = true;
    public bool CleanErrorReports { get; set; } = true;
    public bool CleanRecentDocs { get; set; }
    public bool CleanPrefetch { get; set; }
    public bool CleanMemoryDumps { get; set; } = true;
    public bool CleanBrowserCache { get; set; } = true;
    public bool CleanBrowserCookies { get; set; }
    public bool CleanBrowserHistory { get; set; }
    public bool CleanBrowserFormData { get; set; }
    public bool CleanAppCaches { get; set; } = true;
    public bool CleanJumpLists { get; set; }
    public bool CleanLogFiles { get; set; } = true;
    public bool CleanFontCache { get; set; } = true;
    public bool CleanShaderCache { get; set; } = true;
    public bool CleanIconCache { get; set; } = true;
    public bool CleanInternetCache { get; set; } = true;
    public bool CleanOldWindows { get; set; }
    public bool CleanDnsCache { get; set; }
    public bool CleanClipboard { get; set; }
    public bool CleanBrowserDownloads { get; set; }
    public bool CleanBrowserSessions { get; set; }
}

public sealed class ExclusionSettings
{
    public List<string> Paths { get; set; } = [];
    public List<string> FilePatterns { get; set; } = [];
}

public sealed class CookieSettings
{
    public List<string> KeepDomains { get; set; } =
    [
        "google.com",
        "microsoft.com",
        "live.com",
        "github.com"
    ];
}

public sealed class ScheduleSettings
{
    public bool Enabled { get; set; }
    public int Hour { get; set; } = 10;
    public int Minute { get; set; }
}

public sealed class AdvancedSettings
{
    public bool CreateRegistryBackup { get; set; } = true;
    public string BackupDirectory { get; set; } = "backups";
    public int LogRetentionDays { get; set; } = 30;
    public bool ShowDetailedProgress { get; set; } = true;
}
