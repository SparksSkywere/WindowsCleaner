namespace WindowsCleaner.Models;

public sealed class StartupEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Command { get; set; } = "";
    public string Location { get; set; } = "";
    public string Source { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool RequiresElevation { get; set; }
    public string Hive { get; set; } = "";
    public string KeyPath { get; set; } = "";
    public string? MetadataPath { get; set; }
}

public sealed class InstalledProgram
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string Version { get; set; } = "";
    public string InstallLocation { get; set; } = "";
    public string UninstallString { get; set; } = "";
    public string QuietUninstallString { get; set; } = "";
    public long EstimatedSizeBytes { get; set; }
    public string RegistryKey { get; set; } = "";
}

public sealed class BrowserExtension
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Browser { get; set; } = "";
    public string Version { get; set; } = "";
    public string Profile { get; set; } = "";
    public string Path { get; set; } = "";
}

public sealed class RestorePointInfo
{
    public uint SequenceNumber { get; set; }
    public string Description { get; set; } = "";
    public DateTime CreationTime { get; set; }
    public string Type { get; set; } = "";
}

public sealed class DiskNode
{
    public string Path { get; set; } = "";
    public string Name { get; set; } = "";
    public long SizeBytes { get; set; }
    public bool IsDirectory { get; set; }
    public List<DiskNode> Children { get; set; } = [];
}

public sealed class DuplicateGroup
{
    public string Hash { get; set; } = "";
    public long SizeBytes { get; set; }
    public List<string> Paths { get; set; } = [];
}

public sealed class ProcessInfoItem
{
    public int ProcessId { get; set; }
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public double WorkingSetMb { get; set; }
}

public sealed class CloudCacheItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Provider { get; set; } = "";
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public long SizeBytes { get; set; }
    public bool IsSelected { get; set; } = true;
}
