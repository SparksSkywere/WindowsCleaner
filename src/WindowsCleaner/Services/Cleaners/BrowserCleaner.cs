using System.IO;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Cleaners;

/// <summary>
/// Browser caches and optional cookies / history / sessions (Chrome, Edge, Firefox, and others).
/// Cookies, history, and sessions are off by default; cache is on.
/// </summary>
public sealed class BrowserCleaner : CleanerProviderBase
{
    public override string Id => "browsers";
    public override string Category => "Browsers";
    public override string DisplayName => "Web Browsers";

    public override bool IsEnabledByDefault(AppConfig config) =>
        config.Clean.CleanBrowserCache || config.Clean.CleanBrowserCookies ||
        config.Clean.CleanBrowserHistory || config.Clean.CleanBrowserFormData ||
        config.Clean.CleanBrowserDownloads || config.Clean.CleanBrowserSessions;

    public override Task<IReadOnlyList<CleanItem>> AnalyzeAsync(CleanContext ctx, CancellationToken ct) =>
        Task.Run(() =>
        {
            var items = new List<CleanItem>();
            var c = ctx.Config.Clean;
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            foreach (var browser in GetBrowsers(local, roaming))
            {
                ct.ThrowIfCancellationRequested();
                if (!Directory.Exists(browser.Root))
                    continue;

                ctx.Progress?.Report(new CleanProgress
                {
                    Message = $"Scanning {browser.Name}...",
                    IsIndeterminate = true
                });

                foreach (var profile in EnumerateProfiles(browser))
                {
                    if (c.CleanBrowserCache)
                        AddCacheItems(items, browser, profile, ct);

                    if (c.CleanBrowserCookies && ctx.CookieKeepDomains.Count == 0)
                        AddFileIfExists(items, browser, profile, "Cookies",
                            Path.Combine(profile.Path, "Network", "Cookies"),
                            Path.Combine(profile.Path, "Cookies"),
                            Path.Combine(profile.Path, "cookies.sqlite"));

                    if (c.CleanBrowserHistory)
                        AddFileIfExists(items, browser, profile, "History",
                            Path.Combine(profile.Path, "History"),
                            Path.Combine(profile.Path, "places.sqlite"));

                    if (c.CleanBrowserFormData)
                        AddFileIfExists(items, browser, profile, "Form Data",
                            Path.Combine(profile.Path, "Web Data"),
                            Path.Combine(profile.Path, "formhistory.sqlite"));

                    if (c.CleanBrowserDownloads)
                    {
                        AddFileIfExists(items, browser, profile, "Download History",
                            Path.Combine(profile.Path, "History"));
                        var geckoDl = Path.Combine(profile.Path, "downloads.sqlite");
                        AddFileIfExists(items, browser, profile, "Download History", geckoDl);
                    }

                    if (c.CleanBrowserSessions)
                    {
                        AddDirIfExists(items, browser, profile, "Session",
                            Path.Combine(profile.Path, "Sessions"),
                            Path.Combine(profile.Path, "Session Storage"),
                            Path.Combine(profile.Path, "sessionstore-backups"),
                            ct);
                        AddFileIfExists(items, browser, profile, "Current Session",
                            Path.Combine(profile.Path, "sessionstore.jsonlz4"),
                            Path.Combine(profile.Path, "Current Session"),
                            Path.Combine(profile.Path, "Last Session"));
                    }
                }
            }

            // Internet Explorer leftovers
            if (c.CleanBrowserCache)
            {
                AddStandaloneDir(items, "Internet Explorer Cache",
                    Path.Combine(local, "Microsoft", "Windows", "INetCache", "IE"), ct);
            }

            if (c.CleanBrowserHistory)
            {
                AddStandaloneDir(items, "Internet Explorer History",
                    Path.Combine(local, "Microsoft", "Windows", "History"), ct);
            }

            return (IReadOnlyList<CleanItem>)items
                .Where(i => i.SizeBytes > 0 || i.Kind == CleanItemKind.Other)
                .Where(i => !PathHelper.IsExcluded(i.Path, ctx.ExcludedPaths))
                .ToList();
        }, ct);

    private void AddCacheItems(List<CleanItem> items, BrowserDef browser, ProfileDef profile, CancellationToken ct)
    {
        string[] cacheDirs = browser.Engine == "chromium"
            ?
            [
                Path.Combine(profile.Path, "Cache"),
                Path.Combine(profile.Path, "Cache", "Cache_Data"),
                Path.Combine(profile.Path, "Code Cache"),
                Path.Combine(profile.Path, "GPUCache"),
                Path.Combine(profile.Path, "ShaderCache"),
                Path.Combine(profile.Path, "GrShaderCache"),
                Path.Combine(profile.Path, "DawnCache"),
                Path.Combine(profile.Path, "Service Worker", "CacheStorage"),
                Path.Combine(profile.Path, "Service Worker", "ScriptCache")
            ]
            :
            [
                Path.Combine(profile.Path, "cache2"),
                Path.Combine(profile.Path, "startupCache"),
                Path.Combine(profile.Path, "shader-cache"),
                Path.Combine(profile.Path, "thumbnails")
            ];

        foreach (var dir in cacheDirs)
        {
            if (!Directory.Exists(dir))
                continue;

            var size = PathHelper.TryGetDirectorySize(dir, ct, TimeSpan.FromSeconds(2));
            if (size <= 0) continue;

            items.Add(new CleanItem
            {
                ProviderId = Id,
                Category = Category,
                Name = $"{browser.Name} Cache ({profile.Name})",
                Description = dir,
                Path = dir,
                SizeBytes = size,
                Kind = CleanItemKind.Directory,
                IsSelected = true
            });
        }
    }

    private void AddFileIfExists(List<CleanItem> items, BrowserDef browser, ProfileDef profile, string label, params string[] candidates)
    {
        foreach (var path in candidates)
        {
            if (!File.Exists(path))
                continue;

            try
            {
                var size = new FileInfo(path).Length;
                if (size <= 0) continue;
                items.Add(new CleanItem
                {
                    ProviderId = Id,
                    Category = Category,
                    Name = $"{browser.Name} {label} ({profile.Name})",
                    Description = path,
                    Path = path,
                    SizeBytes = size,
                    Kind = CleanItemKind.File,
                    IsSelected = true
                });
                return;
            }
            catch { /* skip */ }
        }
    }

    private void AddDirIfExists(
        List<CleanItem> items,
        BrowserDef browser,
        ProfileDef profile,
        string label,
        string path1,
        string path2,
        string path3,
        CancellationToken ct)
    {
        foreach (var dir in new[] { path1, path2, path3 })
        {
            if (!Directory.Exists(dir))
                continue;

            var size = PathHelper.TryGetDirectorySize(dir, ct, TimeSpan.FromSeconds(2));
            if (size <= 0) continue;

            items.Add(new CleanItem
            {
                ProviderId = Id,
                Category = Category,
                Name = $"{browser.Name} {label} ({profile.Name})",
                Description = dir,
                Path = dir,
                SizeBytes = size,
                Kind = CleanItemKind.Directory,
                IsSelected = true
            });
        }
    }

    private void AddStandaloneDir(List<CleanItem> items, string name, string path, CancellationToken ct)
    {
        if (!Directory.Exists(path))
            return;

        var size = PathHelper.TryGetDirectorySize(path, ct, TimeSpan.FromSeconds(2));
        if (size <= 0) return;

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

    private static IEnumerable<BrowserDef> GetBrowsers(string local, string roaming) =>
    [
        new("Microsoft Edge", "chromium", Path.Combine(local, "Microsoft", "Edge", "User Data")),
        new("Google Chrome", "chromium", Path.Combine(local, "Google", "Chrome", "User Data")),
        new("Chrome Beta", "chromium", Path.Combine(local, "Google", "Chrome Beta", "User Data")),
        new("Brave", "chromium", Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data")),
        new("Vivaldi", "chromium", Path.Combine(local, "Vivaldi", "User Data")),
        new("Opera", "chromium", Path.Combine(roaming, "Opera Software", "Opera Stable")),
        new("Opera GX", "chromium", Path.Combine(roaming, "Opera Software", "Opera GX Stable")),
        new("Chromium", "chromium", Path.Combine(local, "Chromium", "User Data")),
        new("Firefox", "gecko", Path.Combine(roaming, "Mozilla", "Firefox", "Profiles")),
        new("LibreWolf", "gecko", Path.Combine(roaming, "librewolf", "Profiles")),
        new("Waterfox", "gecko", Path.Combine(roaming, "Waterfox", "Profiles")),
        new("Pale Moon", "gecko", Path.Combine(roaming, "Moonchild Productions", "Pale Moon", "Profiles"))
    ];

    private static IEnumerable<ProfileDef> EnumerateProfiles(BrowserDef browser)
    {
        if (!Directory.Exists(browser.Root))
            yield break;

        if (browser.Engine == "gecko")
        {
            foreach (var dir in Directory.EnumerateDirectories(browser.Root))
                yield return new ProfileDef(Path.GetFileName(dir), dir);
            yield break;
        }

        if (browser.Name is "Opera" or "Opera GX")
        {
            yield return new ProfileDef("Default", browser.Root);
            yield break;
        }

        var defaultProfile = Path.Combine(browser.Root, "Default");
        if (Directory.Exists(defaultProfile))
            yield return new ProfileDef("Default", defaultProfile);

        foreach (var dir in Directory.EnumerateDirectories(browser.Root, "Profile *"))
            yield return new ProfileDef(Path.GetFileName(dir), dir);
    }

    private sealed record BrowserDef(string Name, string Engine, string Root);
    private sealed record ProfileDef(string Name, string Path);
}
