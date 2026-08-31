using System.Diagnostics;
using System.IO;
using System.Text.Json;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Tools;

public sealed class BrowserPluginService
{
    private readonly LogService _log;

    public BrowserPluginService(LogService log) => _log = log;

    public Task<IReadOnlyList<BrowserExtension>> GetExtensionsAsync(CancellationToken ct = default) =>
        Task.Run(() =>
        {
            var list = new List<BrowserExtension>();
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            AddChromium(list, "Microsoft Edge", Path.Combine(local, "Microsoft", "Edge", "User Data"), ct);
            AddChromium(list, "Google Chrome", Path.Combine(local, "Google", "Chrome", "User Data"), ct);
            AddChromium(list, "Brave", Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data"), ct);
            AddFirefox(list, Path.Combine(roaming, "Mozilla", "Firefox", "Profiles"), ct);

            return (IReadOnlyList<BrowserExtension>)list.OrderBy(e => e.Browser).ThenBy(e => e.Name).ToList();
        }, ct);

    public bool Delete(BrowserExtension extension)
    {
        try
        {
            var path = extension.Path;
            if (string.IsNullOrWhiteSpace(path))
                return false;

            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
                _log.Info($"Removed extension folder: {extension.Name}");
                return true;
            }

            if (File.Exists(path))
            {
                File.Delete(path);
                _log.Info($"Removed extension file: {extension.Name}");
                return true;
            }

            _log.Warn($"Extension path not found: {path}");
            return false;
        }
        catch (Exception ex)
        {
            _log.Error($"Could not delete {extension.Name}: {ex.Message}");
            return false;
        }
    }

    public void OpenFolder(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path))
        {
            _log.Warn($"Path not found: {path}");
            return;
        }

        var target = Directory.Exists(path) ? path : Path.GetDirectoryName(path) ?? path;
        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{target}\"",
            UseShellExecute = true
        });
    }

    private static void AddChromium(List<BrowserExtension> list, string browser, string userData, CancellationToken ct)
    {
        if (!Directory.Exists(userData)) return;

        foreach (var profileDir in EnumerateChromiumProfiles(userData))
        {
            var extRoot = Path.Combine(profileDir, "Extensions");
            if (!Directory.Exists(extRoot)) continue;

            foreach (var extIdDir in Directory.EnumerateDirectories(extRoot))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var versions = Directory.GetDirectories(extIdDir);
                    if (versions.Length == 0) continue;
                    var latest = versions.OrderByDescending(v => v).First();
                    var manifestPath = Path.Combine(latest, "manifest.json");
                    if (!File.Exists(manifestPath)) continue;

                    using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                    var root = doc.RootElement;
                    var name = root.TryGetProperty("name", out var n) ? n.GetString() ?? Path.GetFileName(extIdDir) : Path.GetFileName(extIdDir);
                    if (name.StartsWith("__MSG_"))
                        name = Path.GetFileName(extIdDir);
                    var version = root.TryGetProperty("version", out var v) ? v.GetString() ?? "" : "";

                    list.Add(new BrowserExtension
                    {
                        Name = name,
                        Browser = browser,
                        Version = version,
                        Profile = Path.GetFileName(profileDir),
                        Path = latest
                    });
                }
                catch
                {
                    // skip bad manifests
                }
            }
        }
    }

    private static IEnumerable<string> EnumerateChromiumProfiles(string userData)
    {
        var def = Path.Combine(userData, "Default");
        if (Directory.Exists(def)) yield return def;
        foreach (var d in Directory.EnumerateDirectories(userData, "Profile *"))
            yield return d;
    }

    private static void AddFirefox(List<BrowserExtension> list, string profilesRoot, CancellationToken ct)
    {
        if (!Directory.Exists(profilesRoot)) return;

        foreach (var profile in Directory.EnumerateDirectories(profilesRoot))
        {
            var extJson = Path.Combine(profile, "extensions.json");
            if (!File.Exists(extJson)) continue;

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(extJson));
                if (!doc.RootElement.TryGetProperty("addons", out var addons))
                    continue;

                foreach (var addon in addons.EnumerateArray())
                {
                    ct.ThrowIfCancellationRequested();
                    var type = addon.TryGetProperty("type", out var t) ? t.GetString() : "";
                    if (!string.Equals(type, "extension", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var name = addon.TryGetProperty("defaultLocale", out var loc) &&
                               loc.TryGetProperty("name", out var n)
                        ? n.GetString() ?? "Extension"
                        : addon.TryGetProperty("id", out var id) ? id.GetString() ?? "Extension" : "Extension";

                    var version = addon.TryGetProperty("version", out var ver) ? ver.GetString() ?? "" : "";
                    var path = addon.TryGetProperty("path", out var p) ? p.GetString() ?? profile : profile;

                    list.Add(new BrowserExtension
                    {
                        Name = name,
                        Browser = "Firefox",
                        Version = version,
                        Profile = Path.GetFileName(profile),
                        Path = path
                    });
                }
            }
            catch
            {
                // skip
            }
        }
    }
}
