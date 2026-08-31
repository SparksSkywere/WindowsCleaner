using System.IO;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services.Tools;

public sealed class DiskScannerService
{
    private readonly LogService _log;

    public DiskScannerService(LogService log) => _log = log;

    public Task<DiskNode> ScanAsync(
        string root,
        int maxDepth,
        IProgress<CleanProgress>? progress,
        CancellationToken ct) =>
        Task.Run(() =>
        {
            root = Path.GetFullPath(root);
            progress?.Report(new CleanProgress { Message = $"Scanning {root}...", IsIndeterminate = true });
            var node = ScanDir(root, 0, maxDepth, progress, ct);
            _log.Info($"Disk scan complete: {FileSizeFormatter.Format(node.SizeBytes)} under {root}");
            return node;
        }, ct);

    public async Task<IReadOnlyList<DiskNode>> GetLargestAsync(
        string root,
        int maxDepth,
        int take,
        IProgress<CleanProgress>? progress,
        CancellationToken ct)
    {
        var tree = await ScanAsync(root, maxDepth, progress, ct).ConfigureAwait(false);
        var flat = new List<DiskNode>();
        Flatten(tree, flat);
        return flat
            .Where(n => !string.Equals(n.Path, root, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(n => n.SizeBytes)
            .Take(take)
            .ToList();
    }

    private static DiskNode ScanDir(string path, int depth, int maxDepth, IProgress<CleanProgress>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var node = new DiskNode
        {
            Path = path,
            Name = Path.GetFileName(path.TrimEnd('\\', '/')) is { Length: > 0 } n ? n : path,
            IsDirectory = true
        };

        long size = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(path))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var len = new FileInfo(file).Length;
                    size += len;
                    if (depth < maxDepth)
                    {
                        node.Children.Add(new DiskNode
                        {
                            Path = file,
                            Name = Path.GetFileName(file),
                            SizeBytes = len,
                            IsDirectory = false
                        });
                    }
                }
                catch { /* skip */ }
            }

            foreach (var dir in Directory.EnumerateDirectories(path))
            {
                ct.ThrowIfCancellationRequested();
                if (depth >= maxDepth)
                {
                    size += PathHelper.TryGetDirectorySize(dir, ct);
                    continue;
                }

                progress?.Report(new CleanProgress { Message = dir, IsIndeterminate = true });
                var child = ScanDir(dir, depth + 1, maxDepth, progress, ct);
                size += child.SizeBytes;
                node.Children.Add(child);
            }
        }
        catch
        {
            // inaccessible
        }

        node.SizeBytes = size;
        node.Children = node.Children.OrderByDescending(c => c.SizeBytes).ToList();
        return node;
    }

    private static void Flatten(DiskNode node, List<DiskNode> list)
    {
        list.Add(node);
        foreach (var child in node.Children)
            Flatten(child, list);
    }
}
