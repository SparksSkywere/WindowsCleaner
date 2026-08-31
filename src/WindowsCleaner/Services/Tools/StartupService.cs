using System.IO;
using Microsoft.Win32;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Tools;

public sealed class StartupService
{
    private const string DisabledPrefix = "MSFT_WCleaner_Disabled_";
    private readonly LogService _log;

    public StartupService(LogService log) => _log = log;

    public Task<IReadOnlyList<StartupEntry>> GetEntriesAsync(CancellationToken ct = default) =>
        Task.Run(() =>
        {
            var list = new List<StartupEntry>();
            AddRegistry(list, Registry.CurrentUser, "HKCU",
                @"Software\Microsoft\Windows\CurrentVersion\Run", false, ct);
            AddRegistry(list, Registry.LocalMachine, "HKLM",
                @"Software\Microsoft\Windows\CurrentVersion\Run", true, ct);

            AddFolder(list,
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                "Startup Folder (User)", false, ct);
            AddFolder(list,
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),
                "Startup Folder (All Users)", true, ct);

            return (IReadOnlyList<StartupEntry>)list;
        }, ct);

    public Task<bool> SetEnabledAsync(StartupEntry entry, bool enabled, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            try
            {
                if (entry.Source.StartsWith("Folder", StringComparison.OrdinalIgnoreCase) ||
                    entry.Location.Contains("Startup", StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(entry.Command) == false && Directory.Exists(Path.GetDirectoryName(entry.Location)))
                {
                    // Folder entries: rename .lnk to .lnk.disabled
                    var path = entry.MetadataPath ?? entry.Location;
                    if (enabled)
                    {
                        if (path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
                        {
                            var target = path[..^".disabled".Length];
                            File.Move(path, target);
                            entry.Location = target;
                        }
                    }
                    else if (File.Exists(path) && !path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
                    {
                        var target = path + ".disabled";
                        File.Move(path, target);
                        entry.Location = target;
                    }

                    entry.Enabled = enabled;
                    return true;
                }

                var hive = entry.Hive == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser;
                using var key = hive.OpenSubKey(entry.KeyPath, writable: true);
                if (key is null) return false;

                if (enabled)
                {
                    var disabledName = DisabledPrefix + entry.Name;
                    var data = key.GetValue(disabledName);
                    if (data is not null)
                    {
                        key.SetValue(entry.Name, data);
                        key.DeleteValue(disabledName, false);
                    }
                }
                else
                {
                    var data = key.GetValue(entry.Name);
                    if (data is not null)
                    {
                        key.SetValue(DisabledPrefix + entry.Name, data);
                        key.DeleteValue(entry.Name, false);
                    }
                }

                entry.Enabled = enabled;
                _log.Info($"{(enabled ? "Enabled" : "Disabled")} startup: {entry.Name}");
                return true;
            }
            catch (Exception ex)
            {
                _log.Error($"Startup toggle failed: {ex.Message}");
                return false;
            }
        }, ct);

    public Task<bool> DeleteAsync(StartupEntry entry, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            try
            {
                if (!string.IsNullOrEmpty(entry.MetadataPath) && File.Exists(entry.MetadataPath))
                {
                    File.Delete(entry.MetadataPath);
                    _log.Info($"Removed startup shortcut: {entry.Name}");
                    return true;
                }

                var hive = entry.Hive == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser;
                using var key = hive.OpenSubKey(entry.KeyPath, writable: true);
                if (key is null) return false;

                key.DeleteValue(entry.Name, false);
                key.DeleteValue(DisabledPrefix + entry.Name, false);
                _log.Info($"Removed startup value: {entry.Name}");
                return true;
            }
            catch (Exception ex)
            {
                _log.Error($"Startup delete failed: {ex.Message}");
                return false;
            }
        }, ct);

    private static void AddRegistry(List<StartupEntry> list, RegistryKey hive, string hiveName, string path, bool elevation, CancellationToken ct)
    {
        using var key = hive.OpenSubKey(path);
        if (key is null) return;

        foreach (var name in key.GetValueNames())
        {
            ct.ThrowIfCancellationRequested();
            var enabled = !name.StartsWith(DisabledPrefix, StringComparison.OrdinalIgnoreCase);
            var display = enabled ? name : name[DisabledPrefix.Length..];
            list.Add(new StartupEntry
            {
                Name = display,
                Command = key.GetValue(name)?.ToString() ?? "",
                Location = $"{hiveName}\\{path}",
                Source = "Registry",
                Enabled = enabled,
                RequiresElevation = elevation,
                Hive = hiveName,
                KeyPath = path,
                MetadataPath = null
            });
        }
    }

    private static void AddFolder(List<StartupEntry> list, string folder, string source, bool elevation, CancellationToken ct)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            ct.ThrowIfCancellationRequested();
            var enabled = !file.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
            list.Add(new StartupEntry
            {
                Name = Path.GetFileNameWithoutExtension(enabled ? file : file[..^".disabled".Length]),
                Command = file,
                Location = file,
                Source = source,
                Enabled = enabled,
                RequiresElevation = elevation,
                MetadataPath = file
            });
        }
    }
}
