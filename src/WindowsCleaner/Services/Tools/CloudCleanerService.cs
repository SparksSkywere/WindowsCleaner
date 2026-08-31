using System.IO;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Tools;

public sealed class CloudCleanerService
{
    private readonly LogService _log;

    public CloudCleanerService(LogService log) => _log = log;

    public Task<IReadOnlyList<CloudCacheItem>> AnalyzeAsync(CancellationToken ct = default) =>
        Task.Run(() =>
        {
            var items = new List<CloudCacheItem>();
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            AddIfExists(items, "OneDrive", "Logs",
                Path.Combine(local, "Microsoft", "OneDrive", "logs"), ct);
            AddIfExists(items, "OneDrive", "Setup temp",
                Path.Combine(local, "Microsoft", "OneDrive", "setup", "logs"), ct);

            var oneDrive = Path.Combine(userProfile, "OneDrive");
            if (Directory.Exists(oneDrive))
            {
                // Only look for obvious cache/temp under OneDrive — do not delete user files
                AddIfExists(items, "OneDrive", ".tmp leftovers",
                    Path.Combine(oneDrive, ".tmp"), ct);
            }

            AddIfExists(items, "Google Drive", "Crashpad / logs",
                Path.Combine(local, "Google", "DriveFS", "Crashpad"), ct);
            AddIfExists(items, "Google Drive", "Logs",
                Path.Combine(local, "Google", "DriveFS", "Logs"), ct);

            AddIfExists(items, "Dropbox", "Cache",
                Path.Combine(local, "Dropbox", "instance1", ".dropbox.cache"), ct);
            AddIfExists(items, "Dropbox", "Logs",
                Path.Combine(local, "Dropbox", "logs"), ct);

            _log.Info($"Cloud cleaner: {items.Count} cache location(s).");
            return (IReadOnlyList<CloudCacheItem>)items;
        }, ct);

    public Task<CleanResult> CleanAsync(IEnumerable<CloudCacheItem> items, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            var result = new CleanResult();
            foreach (var item in items.Where(i => i.IsSelected))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    long freed = 0;
                    if (Directory.Exists(item.Path))
                    {
                        freed = PathHelper.TryGetDirectorySize(item.Path, ct);
                        try { Directory.Delete(item.Path, true); }
                        catch
                        {
                            freed = 0;
                            foreach (var file in PathHelper.EnumerateFilesSafe(item.Path))
                            {
                                try
                                {
                                    var fi = new FileInfo(file);
                                    var len = fi.Length;
                                    fi.IsReadOnly = false;
                                    fi.Delete();
                                    freed += len;
                                }
                                catch { /* skip */ }
                            }
                        }
                    }

                    result.ItemsProcessed++;
                    result.ItemsSucceeded++;
                    result.BytesFreed += freed;
                }
                catch (Exception ex)
                {
                    result.ItemsProcessed++;
                    result.ItemsFailed++;
                    result.Errors.Add($"{item.Name}: {ex.Message}");
                }
            }

            _log.Success($"Cloud clean freed {FileSizeFormatter.Format(result.BytesFreed)}");
            return result;
        }, ct);

    private static void AddIfExists(List<CloudCacheItem> items, string provider, string name, string path, CancellationToken ct)
    {
        if (!Directory.Exists(path)) return;
        var size = PathHelper.TryGetDirectorySize(path, ct);
        if (size <= 0) return;

        items.Add(new CloudCacheItem
        {
            Provider = provider,
            Name = name,
            Path = path,
            SizeBytes = size,
            IsSelected = true
        });
    }
}
