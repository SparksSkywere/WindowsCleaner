using System.IO;
using Microsoft.Win32;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services;

public sealed class RegistryCleanerService
{
    private readonly LogService _log;
    private readonly BackupService _backup;
    private readonly ElevationService _elevation;

    public RegistryCleanerService(LogService log, BackupService backup, ElevationService elevation)
    {
        _log = log;
        _backup = backup;
        _elevation = elevation;
    }

    public Task<IReadOnlyList<RegistryIssue>> ScanAsync(IProgress<CleanProgress>? progress, CancellationToken ct) =>
        Task.Run(() =>
        {
            var issues = new List<RegistryIssue>();
            progress?.Report(new CleanProgress { Message = "Scanning uninstall keys...", IsIndeterminate = true });
            ScanBrokenUninstall(issues, ct);

            progress?.Report(new CleanProgress { Message = "Scanning file associations...", IsIndeterminate = true });
            ScanInvalidFileExtensions(issues, ct);

            progress?.Report(new CleanProgress { Message = "Scanning startup entries...", IsIndeterminate = true });
            ScanOrphanedStartup(issues, ct);

            progress?.Report(new CleanProgress { Message = "Scanning MUI cache...", IsIndeterminate = true });
            ScanMuiCache(issues, ct);

            progress?.Report(new CleanProgress { Message = "Scanning App Paths...", IsIndeterminate = true });
            ScanAppPaths(issues, ct);

            _log.Info($"Registry scan found {issues.Count} issue(s).");
            return (IReadOnlyList<RegistryIssue>)issues;
        }, ct);

    public async Task<(int Fixed, string? BackupPath)> FixAsync(
        IEnumerable<RegistryIssue> issues,
        bool createBackup,
        CancellationToken ct)
    {
        var selected = issues.Where(i => i.IsSelected).ToList();
        string? backupPath = null;

        if (createBackup && selected.Count > 0)
            backupPath = _backup.CreateRegistryBackup(selected);

        var fixedCount = 0;
        await Task.Run(() =>
        {
            foreach (var issue in selected)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    if (FixIssue(issue))
                        fixedCount++;
                }
                catch (Exception ex)
                {
                    _log.Warn($"Could not fix {issue.Description}: {ex.Message}");
                }
            }
        }, ct).ConfigureAwait(false);

        _log.Success($"Fixed {fixedCount} registry issue(s).");
        return (fixedCount, backupPath);
    }

    private static bool FixIssue(RegistryIssue issue)
    {
        if (!string.IsNullOrEmpty(issue.ValueName))
        {
            using var key = BackupService.OpenKey(issue.Hive, issue.KeyPath, writable: true);
            if (key is null) return false;
            key.DeleteValue(issue.ValueName, throwOnMissingValue: false);
            return true;
        }

        var hive = issue.Hive.ToUpperInvariant() switch
        {
            "HKLM" or "HKEY_LOCAL_MACHINE" => Registry.LocalMachine,
            "HKCU" or "HKEY_CURRENT_USER" => Registry.CurrentUser,
            "HKCR" or "HKEY_CLASSES_ROOT" => Registry.ClassesRoot,
            _ => null
        };
        if (hive is null) return false;

        var parentPath = Path.GetDirectoryName(issue.KeyPath.Replace('/', '\\'))?.Replace('/', '\\') ?? "";
        var subName = Path.GetFileName(issue.KeyPath.Replace('/', '\\'));
        if (string.IsNullOrEmpty(subName)) return false;

        using var parent = string.IsNullOrEmpty(parentPath)
            ? hive
            : hive.OpenSubKey(parentPath, writable: true);
        if (parent is null) return false;
        parent.DeleteSubKeyTree(subName, throwOnMissingSubKey: false);
        return true;
    }

    private static void ScanBrokenUninstall(List<RegistryIssue> issues, CancellationToken ct)
    {
        string[] roots =
        [
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
        ];

        foreach (var root in roots)
        {
            ct.ThrowIfCancellationRequested();
            using var key = Registry.LocalMachine.OpenSubKey(root);
            if (key is null) continue;

            foreach (var subName in key.GetSubKeyNames())
            {
                using var sub = key.OpenSubKey(subName);
                if (sub is null) continue;

                var displayName = sub.GetValue("DisplayName") as string;
                var uninstall = sub.GetValue("UninstallString") as string;
                var location = sub.GetValue("InstallLocation") as string;

                if (string.IsNullOrWhiteSpace(displayName) && string.IsNullOrWhiteSpace(uninstall))
                {
                    issues.Add(new RegistryIssue
                    {
                        Category = "Broken Uninstall Entries",
                        Description = $"Empty uninstall key: {subName}",
                        Hive = "HKLM",
                        KeyPath = $"{root}\\{subName}"
                    });
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(location) &&
                    !Directory.Exists(Environment.ExpandEnvironmentVariables(location)) &&
                    !string.IsNullOrWhiteSpace(uninstall))
                {
                    // Only flag if uninstall string also points to missing exe
                    var exe = ExtractPath(uninstall);
                    if (!string.IsNullOrEmpty(exe) && !File.Exists(exe))
                    {
                        issues.Add(new RegistryIssue
                        {
                            Category = "Broken Uninstall Entries",
                            Description = $"{displayName ?? subName} — install path missing",
                            Hive = "HKLM",
                            KeyPath = $"{root}\\{subName}"
                        });
                    }
                }
            }
        }
    }

    private static void ScanInvalidFileExtensions(List<RegistryIssue> issues, CancellationToken ct)
    {
        using var classes = Registry.ClassesRoot;
        foreach (var name in classes.GetSubKeyNames())
        {
            ct.ThrowIfCancellationRequested();
            if (!name.StartsWith('.') || name.Length > 12)
                continue;

            using var ext = classes.OpenSubKey(name);
            var progId = ext?.GetValue(null) as string;
            if (string.IsNullOrWhiteSpace(progId))
                continue;

            using var prog = classes.OpenSubKey(progId);
            if (prog is null)
            {
                issues.Add(new RegistryIssue
                {
                    Category = "Invalid File Extensions",
                    Description = $"Extension {name} points to missing ProgID '{progId}'",
                    Hive = "HKCR",
                    KeyPath = name
                });
            }
        }
    }

    private static void ScanOrphanedStartup(List<RegistryIssue> issues, CancellationToken ct)
    {
        ScanStartupKey(issues, Registry.CurrentUser, "HKCU",
            @"Software\Microsoft\Windows\CurrentVersion\Run", ct);
        ScanStartupKey(issues, Registry.LocalMachine, "HKLM",
            @"Software\Microsoft\Windows\CurrentVersion\Run", ct);
    }

    private static void ScanStartupKey(List<RegistryIssue> issues, RegistryKey hive, string hiveName, string path, CancellationToken ct)
    {
        using var key = hive.OpenSubKey(path);
        if (key is null) return;

        foreach (var valueName in key.GetValueNames())
        {
            ct.ThrowIfCancellationRequested();
            var data = key.GetValue(valueName)?.ToString() ?? "";
            var exe = ExtractPath(data);
            if (!string.IsNullOrEmpty(exe) && !File.Exists(exe))
            {
                issues.Add(new RegistryIssue
                {
                    Category = "Orphaned Startup Entries",
                    Description = $"{valueName} → missing file",
                    Hive = hiveName,
                    KeyPath = path,
                    ValueName = valueName,
                    ValueData = data
                });
            }
        }
    }

    private static void ScanMuiCache(List<RegistryIssue> issues, CancellationToken ct)
    {
        const string path = @"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache";
        using var key = Registry.CurrentUser.OpenSubKey(path);
        if (key is null) return;

        foreach (var valueName in key.GetValueNames())
        {
            ct.ThrowIfCancellationRequested();
            if (valueName is "@" or "LangID") continue;

            // MUI cache entries often look like "C:\path\app.exe.FriendlyAppName"
            var candidate = valueName;
            foreach (var suffix in new[] { ".FriendlyAppName", ".ApplicationCompany" })
            {
                if (candidate.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    candidate = candidate[..^suffix.Length];
            }

            if (candidate.Contains('\\') && !File.Exists(candidate))
            {
                issues.Add(new RegistryIssue
                {
                    Category = "MUI Cache",
                    Description = $"Stale MUI entry for missing file",
                    Hive = "HKCU",
                    KeyPath = path,
                    ValueName = valueName,
                    ValueData = key.GetValue(valueName)?.ToString()
                });
            }
        }
    }

    private static void ScanAppPaths(List<RegistryIssue> issues, CancellationToken ct)
    {
        const string root = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";
        using var key = Registry.LocalMachine.OpenSubKey(root);
        if (key is null) return;

        foreach (var subName in key.GetSubKeyNames())
        {
            ct.ThrowIfCancellationRequested();
            using var sub = key.OpenSubKey(subName);
            var def = sub?.GetValue(null) as string;
            if (string.IsNullOrWhiteSpace(def)) continue;

            var path = Environment.ExpandEnvironmentVariables(def.Trim('"'));
            if (!File.Exists(path))
            {
                issues.Add(new RegistryIssue
                {
                    Category = "Invalid App Paths",
                    Description = $"{subName} → missing {path}",
                    Hive = "HKLM",
                    KeyPath = $"{root}\\{subName}"
                });
            }
        }
    }

    private static string? ExtractPath(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return null;

        command = Environment.ExpandEnvironmentVariables(command.Trim());
        if (command.StartsWith('"'))
        {
            var end = command.IndexOf('"', 1);
            if (end > 1)
                return command[1..end];
        }

        var space = command.IndexOf(' ');
        return space > 0 ? command[..space] : command;
    }
}
