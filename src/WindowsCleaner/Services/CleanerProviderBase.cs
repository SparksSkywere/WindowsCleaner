using System.IO;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services;

public abstract class CleanerProviderBase : ICleanerProvider
{
    public abstract string Id { get; }
    public abstract string Category { get; }
    public abstract string DisplayName { get; }

    public abstract bool IsEnabledByDefault(AppConfig config);

    public abstract Task<IReadOnlyList<CleanItem>> AnalyzeAsync(CleanContext ctx, CancellationToken ct);

    public virtual async Task<CleanResult> CleanAsync(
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
                    var freed = DeleteItem(item, ct);
                    result.ItemsProcessed++;
                    result.ItemsSucceeded++;
                    result.BytesFreed += freed;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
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

    protected static long DeleteItem(CleanItem item, CancellationToken ct)
    {
        if (item.Kind == CleanItemKind.RecycleBin)
        {
            RecycleBinHelper.Empty();
            return item.SizeBytes;
        }

        if (item.Metadata.TryGetValue("action", out var action) && !string.IsNullOrEmpty(action))
            return RunSpecialAction(action);

        if (item.Metadata.TryGetValue("pattern", out var pattern) && Directory.Exists(item.Path))
            return DeletePattern(item.Path, pattern, ct);

        if (string.IsNullOrWhiteSpace(item.Path))
            return 0;

        if (PathHelper.IsExcluded(item.Path, item.Metadata.TryGetValue("exclusions", out var ex)
                ? ex.Split('|', StringSplitOptions.RemoveEmptyEntries)
                : Array.Empty<string>()))
            return 0;

        long freed = 0;
        if (Directory.Exists(item.Path))
        {
            freed = PathHelper.TryGetDirectorySize(item.Path, ct);
            try
            {
                Directory.Delete(item.Path, recursive: true);
            }
            catch
            {
                // Try deleting contents individually
                freed = DeleteContents(item.Path, ct);
            }
        }
        else if (File.Exists(item.Path))
        {
            var fi = new FileInfo(item.Path);
            freed = fi.Length;
            fi.IsReadOnly = false;
            fi.Delete();
        }

        return freed;
    }

    private static long RunSpecialAction(string action)
    {
        switch (action)
        {
            case "flushdns":
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "ipconfig.exe",
                        Arguments = "/flushdns",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    using var p = System.Diagnostics.Process.Start(psi);
                    p?.WaitForExit(5000);
                }
                catch { /* ignore */ }
                return 0;

            case "clipboard":
                try
                {
                    NativeClipboard.Empty();
                }
                catch { /* ignore */ }
                return 0;

            default:
                return 0;
        }
    }

    protected static long DeletePattern(string directory, string pattern, CancellationToken ct)
    {
        long freed = 0;
        foreach (var f in PathHelper.EnumerateFilesSafe(directory, pattern, SearchOption.TopDirectoryOnly))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var fi = new FileInfo(f);
                var len = fi.Length;
                fi.IsReadOnly = false;
                fi.Delete();
                freed += len;
            }
            catch
            {
                // locked
            }
        }

        return freed;
    }

    protected static long DeleteContents(string path, CancellationToken ct)
    {
        long freed = 0;
        foreach (var file in PathHelper.EnumerateFilesSafe(path))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var fi = new FileInfo(file);
                var len = fi.Length;
                fi.IsReadOnly = false;
                fi.Delete();
                freed += len;
            }
            catch
            {
                // skip locked
            }
        }

        return freed;
    }

    protected CleanItem MakeDirItem(
        string name,
        string description,
        string path,
        bool requiresElevation = false,
        CancellationToken ct = default,
        bool shallow = false,
        IProgress<CleanProgress>? progress = null)
    {
        long size = 0;
        var exists = Directory.Exists(path);
        if (exists)
        {
            progress?.Report(new CleanProgress
            {
                Message = $"Measuring {name}...",
                IsIndeterminate = true
            });

            size = shallow
                ? PathHelper.TryGetDirectorySizeShallow(path, ct)
                : PathHelper.TryGetDirectorySize(
                    path,
                    ct,
                    TimeSpan.FromSeconds(3),
                    msg => progress?.Report(new CleanProgress { Message = msg, IsIndeterminate = true }));
        }

        return new CleanItem
        {
            ProviderId = Id,
            Category = Category,
            Name = name,
            Description = description,
            Path = path,
            SizeBytes = size,
            Kind = CleanItemKind.Directory,
            RequiresElevation = requiresElevation,
            IsSelected = size > 0,
            Metadata = exists ? new Dictionary<string, string> { ["exists"] = "1" } : new()
        };
    }

    protected CleanItem MakeFileItem(string name, string description, string path)
    {
        long size = 0;
        try
        {
            if (File.Exists(path))
                size = new FileInfo(path).Length;
        }
        catch { /* ignore */ }

        return new CleanItem
        {
            ProviderId = Id,
            Category = Category,
            Name = name,
            Description = description,
            Path = path,
            SizeBytes = size,
            Kind = CleanItemKind.File,
            IsSelected = size > 0
        };
    }

    protected CleanItem MakePatternItem(
        string name,
        string description,
        string directory,
        string pattern,
        bool requiresElevation = false)
    {
        long size = 0;
        var exists = Directory.Exists(directory);
        if (exists)
        {
            foreach (var f in PathHelper.EnumerateFilesSafe(directory, pattern, SearchOption.TopDirectoryOnly))
            {
                try { size += new FileInfo(f).Length; }
                catch { /* skip */ }
            }
        }

        return new CleanItem
        {
            ProviderId = Id,
            Category = Category,
            Name = name,
            Description = description,
            Path = directory,
            SizeBytes = size,
            Kind = CleanItemKind.File,
            RequiresElevation = requiresElevation,
            IsSelected = size > 0,
            Metadata = exists
                ? new Dictionary<string, string> { ["pattern"] = pattern, ["exists"] = "1" }
                : new Dictionary<string, string> { ["pattern"] = pattern }
        };
    }

    protected CleanItem MakeActionItem(string name, string description, string action)
    {
        return new CleanItem
        {
            ProviderId = Id,
            Category = Category,
            Name = name,
            Description = description,
            Path = "",
            SizeBytes = 0,
            Kind = CleanItemKind.Other,
            IsSelected = true,
            Metadata = { ["action"] = action, ["exists"] = "1" }
        };
    }
}
