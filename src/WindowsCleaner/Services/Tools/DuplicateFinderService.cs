using System.IO;
using System.Security.Cryptography;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Tools;

public sealed class DuplicateFinderService
{
    private readonly LogService _log;
    private const long MinSize = 1024;
    private const long MaxHashSize = 2L * 1024 * 1024 * 1024;

    public DuplicateFinderService(LogService log) => _log = log;

    public Task<IReadOnlyList<DuplicateGroup>> FindAsync(
        IEnumerable<string> roots,
        IProgress<CleanProgress>? progress,
        CancellationToken ct) =>
        Task.Run(() =>
        {
            var bySize = new Dictionary<long, List<string>>();
            var rootList = roots.Where(Directory.Exists).ToList();
            var scanned = 0;

            foreach (var root in rootList)
            {
                foreach (var file in PathHelper.EnumerateFilesSafe(root))
                {
                    ct.ThrowIfCancellationRequested();
                    scanned++;
                    if (scanned % 200 == 0)
                        progress?.Report(new CleanProgress
                        {
                            Message = $"Indexing files... ({scanned})",
                            IsIndeterminate = true
                        });

                    try
                    {
                        var fi = new FileInfo(file);
                        if (fi.Length < MinSize || fi.Length > MaxHashSize)
                            continue;

                        if (!bySize.TryGetValue(fi.Length, out var list))
                        {
                            list = [];
                            bySize[fi.Length] = list;
                        }

                        list.Add(file);
                    }
                    catch { /* skip */ }
                }
            }

            var candidates = bySize.Where(kv => kv.Value.Count > 1).ToList();
            var groups = new List<DuplicateGroup>();
            var index = 0;

            foreach (var (size, files) in candidates)
            {
                ct.ThrowIfCancellationRequested();
                index++;
                progress?.Report(new CleanProgress
                {
                    Message = $"Hashing group {index}/{candidates.Count}...",
                    Percent = candidates.Count == 0 ? 100 : index * 100.0 / candidates.Count,
                    IsIndeterminate = false
                });

                var byHash = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var file in files)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        var hash = HashFile(file);
                        if (!byHash.TryGetValue(hash, out var list))
                        {
                            list = [];
                            byHash[hash] = list;
                        }

                        list.Add(file);
                    }
                    catch { /* skip */ }
                }

                foreach (var (hash, paths) in byHash.Where(kv => kv.Value.Count > 1))
                {
                    groups.Add(new DuplicateGroup
                    {
                        Hash = hash,
                        SizeBytes = size,
                        Paths = paths
                    });
                }
            }

            _log.Info($"Duplicate finder: {groups.Count} group(s).");
            return (IReadOnlyList<DuplicateGroup>)groups.OrderByDescending(g => g.SizeBytes * (g.Paths.Count - 1)).ToList();
        }, ct);

    public Task<long> DeleteSelectedAsync(IEnumerable<string> paths, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            long freed = 0;
            foreach (var path in paths)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    if (!File.Exists(path)) continue;
                    var len = new FileInfo(path).Length;
                    File.SetAttributes(path, FileAttributes.Normal);
                    File.Delete(path);
                    freed += len;
                }
                catch (Exception ex)
                {
                    _log.Warn($"Could not delete {path}: {ex.Message}");
                }
            }

            _log.Success($"Deleted duplicates, freed {FileSizeFormatter.Format(freed)}");
            return freed;
        }, ct);

    private static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        var hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash);
    }
}
