using System.IO;
using Microsoft.Win32;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Cleaners;

/// <summary>
/// Explorer privacy leftovers (jump lists, recent items, MRU).
/// Registry MRU values are deleted only when jump lists / recent docs are enabled.
/// </summary>
public sealed class PrivacyCleaner : CleanerProviderBase
{
    public override string Id => "privacy";
    public override string Category => "Privacy";
    public override string DisplayName => "Privacy";

    public override bool IsEnabledByDefault(AppConfig config) =>
        config.Clean.CleanJumpLists || config.Clean.CleanRecentDocs;

    public override Task<IReadOnlyList<CleanItem>> AnalyzeAsync(CleanContext ctx, CancellationToken ct)
    {
        var items = new List<CleanItem>();
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        if (ctx.Config.Clean.CleanJumpLists)
        {
            var automatic = Path.Combine(roaming, "Microsoft", "Windows", "Recent", "AutomaticDestinations");
            var custom = Path.Combine(roaming, "Microsoft", "Windows", "Recent", "CustomDestinations");

            foreach (var (name, path) in new[]
                     {
                         ("Jump Lists (Automatic)", automatic),
                         ("Jump Lists (Custom)", custom)
                     })
            {
                ct.ThrowIfCancellationRequested();
                if (!Directory.Exists(path) || PathHelper.IsExcluded(path, ctx.ExcludedPaths))
                    continue;

                var size = PathHelper.TryGetDirectorySize(path, ct);
                if (size <= 0) continue;

                items.Add(new CleanItem
                {
                    ProviderId = Id,
                    Category = Category,
                    Name = name,
                    Description = path,
                    Path = path,
                    SizeBytes = size,
                    Kind = CleanItemKind.Directory,
                    IsSelected = true
                });
            }
        }

        if (ctx.Config.Clean.CleanRecentDocs)
        {
            ct.ThrowIfCancellationRequested();
            var notifications = Path.Combine(local, "Microsoft", "Windows", "Notifications");
            if (Directory.Exists(notifications) && !PathHelper.IsExcluded(notifications, ctx.ExcludedPaths))
            {
                var size = PathHelper.TryGetDirectorySize(notifications, ct, TimeSpan.FromSeconds(2));
                if (size > 0)
                {
                    items.Add(new CleanItem
                    {
                        ProviderId = Id,
                        Category = Category,
                        Name = "Notification Cache",
                        Description = notifications,
                        Path = notifications,
                        SizeBytes = size,
                        Kind = CleanItemKind.Directory,
                        IsSelected = true
                    });
                }
            }

            AddRegistryMru(items, "Run dialog MRU",
                Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU");
            AddRegistryMru(items, "Typed paths (Explorer)",
                Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\TypedPaths");
            AddRegistryMru(items, "Recent Docs (registry)",
                Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\RecentDocs");
            AddRegistryMru(items, "ComDlg32 Open/Save MRU",
                Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\ComDlg32\OpenSavePidlMRU");
            AddRegistryMru(items, "ComDlg32 LastVisited MRU",
                Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\ComDlg32\LastVisitedPidlMRU");
        }

        return Task.FromResult<IReadOnlyList<CleanItem>>(items);
    }

    public override async Task<CleanResult> CleanAsync(
        IEnumerable<CleanItem> items,
        CleanContext ctx,
        IProgress<CleanProgress>? progress,
        CancellationToken ct)
    {
        var list = items.Where(i => i.ProviderId == Id && i.IsSelected).ToList();
        var result = new CleanResult();
        var index = 0;

        await Task.Run(() =>
        {
            foreach (var item in list)
            {
                ct.ThrowIfCancellationRequested();
                index++;
                progress?.Report(new CleanProgress
                {
                    Message = $"Cleaning {item.Name}...",
                    Percent = list.Count == 0 ? 100 : index * 100.0 / list.Count,
                    IsIndeterminate = false
                });

                try
                {
                    long freed;
                    if (item.Kind == CleanItemKind.Registry &&
                        item.Metadata.TryGetValue("key", out var keyPath))
                    {
                        DeleteRegistryValues(keyPath);
                        freed = 0;
                    }
                    else
                    {
                        freed = DeleteItem(item, ct);
                    }

                    result.ItemsProcessed++;
                    result.ItemsSucceeded++;
                    result.BytesFreed += freed;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    result.ItemsProcessed++;
                    result.ItemsFailed++;
                    result.Errors.Add($"{item.Name}: {ex.Message}");
                }
            }
        }, ct).ConfigureAwait(false);

        return result;
    }

    private void AddRegistryMru(List<CleanItem> items, string name, RegistryKey hive, string keyPath)
    {
        try
        {
            using var key = hive.OpenSubKey(keyPath);
            if (key is null)
                return;

            var count = key.ValueCount;
            if (count <= 0)
                return;

            items.Add(new CleanItem
            {
                ProviderId = Id,
                Category = Category,
                Name = name,
                Description = $"HKCU\\{keyPath} ({count} value(s))",
                Path = keyPath,
                SizeBytes = 0,
                Kind = CleanItemKind.Registry,
                IsSelected = true,
                Metadata = { ["key"] = keyPath, ["exists"] = "1" }
            });
        }
        catch
        {
            // ignore
        }
    }

    private static void DeleteRegistryValues(string keyPath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
        if (key is null)
            return;

        foreach (var name in key.GetValueNames())
        {
            try { key.DeleteValue(name, throwOnMissingValue: false); }
            catch { /* skip */ }
        }
    }
}
