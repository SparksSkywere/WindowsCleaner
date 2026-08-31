using System.IO;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Cleaners;

/// <summary>
/// Application caches (Teams, Discord, Steam, Office, and others).
/// Only well-known cache/temp folders — never user documents or game libraries.
/// </summary>
public sealed class ApplicationCleaner : CleanerProviderBase
{
    public override string Id => "applications";
    public override string Category => "Applications";
    public override string DisplayName => "Application Caches";

    public override bool IsEnabledByDefault(AppConfig config) => config.Clean.CleanAppCaches;

    public override Task<IReadOnlyList<CleanItem>> AnalyzeAsync(CleanContext ctx, CancellationToken ct) =>
        Task.Run(() => AnalyzeCore(ctx, ct), ct);

    private IReadOnlyList<CleanItem> AnalyzeCore(CleanContext ctx, CancellationToken ct)
    {
        var items = new List<CleanItem>();
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var temp = Path.GetTempPath();
        var x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var progress = ctx.Progress;

        var targets = new (string Name, string Path)[]
        {
            ("Microsoft Teams Cache", Path.Combine(roaming, "Microsoft", "Teams", "Cache")),
            ("Microsoft Teams Blob Storage", Path.Combine(roaming, "Microsoft", "Teams", "blob_storage")),
            ("Microsoft Teams GPUCache", Path.Combine(roaming, "Microsoft", "Teams", "GPUCache")),
            ("New Teams Cache", Path.Combine(local, "Packages", "MSTeams_8wekyb3d8bbwe", "LocalCache")),
            ("Discord Cache", Path.Combine(roaming, "discord", "Cache")),
            ("Discord Code Cache", Path.Combine(roaming, "discord", "Code Cache")),
            ("Discord GPUCache", Path.Combine(roaming, "discord", "GPUCache")),
            ("Slack Cache", Path.Combine(roaming, "Slack", "Cache")),
            ("Slack Code Cache", Path.Combine(roaming, "Slack", "Code Cache")),
            ("Spotify Data Cache", Path.Combine(local, "Spotify", "Storage")),
            ("Spotify Browser Cache", Path.Combine(local, "Spotify", "Data", "Cache")),
            ("Zoom Logs", Path.Combine(roaming, "Zoom", "logs")),
            ("Telegram tdata user_data", Path.Combine(roaming, "Telegram Desktop", "tdata", "user_data")),
            ("WhatsApp Cache", Path.Combine(roaming, "WhatsApp", "Cache")),
            ("Steam HTML Cache", Path.Combine(local, "Steam", "htmlcache")),
            ("Steam Logs", Path.Combine(local, "Steam", "logs")),
            ("Steam Download Cache", Path.Combine(x86, "Steam", "steamapps", "downloading")),
            ("Epic Games Launcher Cache", Path.Combine(local, "EpicGamesLauncher", "Saved", "webcache_4147")),
            ("EA App Cache", Path.Combine(local, "Electronic Arts", "EA Desktop", "CEF", "Cache")),
            ("Ubisoft Connect Cache", Path.Combine(local, "Ubisoft Game Launcher", "cache")),
            ("Adobe Acrobat Cache", Path.Combine(local, "Adobe", "Acrobat", "DC", "Cache")),
            ("Adobe Common Cache", Path.Combine(local, "Adobe", "Common")),
            ("Office Temp", Path.Combine(temp, "Office")),
            ("Office INetCache", Path.Combine(local, "Microsoft", "Windows", "INetCache", "Content.Outlook")),
            ("VS Code Cache", Path.Combine(roaming, "Code", "Cache")),
            ("VS Code CachedData", Path.Combine(roaming, "Code", "CachedData")),
            ("VS Code GPUCache", Path.Combine(roaming, "Code", "GPUCache")),
            ("Visual Studio Component Cache", Path.Combine(local, "Microsoft", "VisualStudio", "ComponentModelCache")),
            ("NuGet HTTP Cache", Path.Combine(local, "NuGet", "v3-cache")),
            ("NuGet HTTP Cache v4", Path.Combine(local, "NuGet", "http-cache")),
            ("npm Cache", Path.Combine(roaming, "npm-cache")),
            ("pip Cache", Path.Combine(local, "pip", "Cache")),
            ("Java Deployment Cache", Path.Combine(local, "Sun", "Java", "Deployment", "cache")),
            ("Dropbox Cache", Path.Combine(roaming, "Dropbox", "cache")),
            ("OneDrive Logs", Path.Combine(local, "Microsoft", "OneDrive", "logs")),
            ("Notepad++ Backup", Path.Combine(roaming, "Notepad++", "backup")),
        };

        foreach (var (name, path) in targets)
        {
            ct.ThrowIfCancellationRequested();
            if (!Directory.Exists(path) || PathHelper.IsExcluded(path, ctx.ExcludedPaths))
                continue;

            progress?.Report(new CleanProgress { Message = $"Scanning {name}...", IsIndeterminate = true });
            var size = PathHelper.TryGetDirectorySize(path, ct, TimeSpan.FromSeconds(2));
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

        try
        {
            foreach (var dir in Directory.EnumerateDirectories(temp, "Rar$*"))
            {
                if (PathHelper.IsExcluded(dir, ctx.ExcludedPaths))
                    continue;
                var size = PathHelper.TryGetDirectorySizeShallow(dir, ct);
                if (size <= 0) continue;
                items.Add(new CleanItem
                {
                    ProviderId = Id,
                    Category = Category,
                    Name = "WinRAR Temp",
                    Description = dir,
                    Path = dir,
                    SizeBytes = size,
                    Kind = CleanItemKind.Directory,
                    IsSelected = true
                });
            }
        }
        catch { /* skip */ }

        var tbProfiles = Path.Combine(roaming, "Thunderbird", "Profiles");
        if (Directory.Exists(tbProfiles) && !PathHelper.IsExcluded(tbProfiles, ctx.ExcludedPaths))
        {
            try
            {
                foreach (var profile in Directory.EnumerateDirectories(tbProfiles))
                {
                    foreach (var cacheName in new[] { "cache2", "startupCache", "OfflineCache" })
                    {
                        var cache = Path.Combine(profile, cacheName);
                        if (!Directory.Exists(cache)) continue;
                        var size = PathHelper.TryGetDirectorySize(cache, ct, TimeSpan.FromSeconds(2));
                        if (size <= 0) continue;
                        items.Add(new CleanItem
                        {
                            ProviderId = Id,
                            Category = Category,
                            Name = $"Thunderbird {cacheName}",
                            Description = cache,
                            Path = cache,
                            SizeBytes = size,
                            Kind = CleanItemKind.Directory,
                            IsSelected = true
                        });
                    }
                }
            }
            catch { /* skip */ }
        }

        // Store packages: capped + shallow — full walk is extremely slow
        var packages = Path.Combine(local, "Packages");
        if (Directory.Exists(packages) && !PathHelper.IsExcluded(packages, ctx.ExcludedPaths))
        {
            progress?.Report(new CleanProgress { Message = "Scanning Store app caches (limited)...", IsIndeterminate = true });
            long total = 0;
            var paths = new List<string>();
            var pkgCount = 0;
            try
            {
                foreach (var pkg in Directory.EnumerateDirectories(packages))
                {
                    ct.ThrowIfCancellationRequested();
                    if (++pkgCount > 40)
                        break;

                    foreach (var sub in new[] { "TempState", @"AC\INetCache", "LocalCache", "Cache" })
                    {
                        var p = Path.Combine(pkg, sub);
                        if (!Directory.Exists(p)) continue;
                        var s = PathHelper.TryGetDirectorySizeShallow(p, ct);
                        if (s <= 0) continue;
                        total += s;
                        paths.Add(p);
                    }
                }
            }
            catch { /* skip */ }

            if (total > 0)
            {
                items.Add(new CleanItem
                {
                    ProviderId = Id,
                    Category = Category,
                    Name = "Windows Store Cache",
                    Description = $"{paths.Count} cache folder(s) (sample)",
                    Path = packages,
                    SizeBytes = total,
                    Kind = CleanItemKind.Directory,
                    IsSelected = true,
                    Metadata = { ["multi"] = string.Join("|", paths) }
                });
            }
        }

        return items;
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
                    long freed = 0;
                    if (item.Metadata.TryGetValue("multi", out var multi) && !string.IsNullOrEmpty(multi))
                    {
                        foreach (var p in multi.Split('|', StringSplitOptions.RemoveEmptyEntries))
                            freed += DeleteContents(p, ct);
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
}
