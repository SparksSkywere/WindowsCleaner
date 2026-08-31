using System.Diagnostics;
using System.IO;

namespace WindowsCleaner.Helpers;

public static class PathHelper
{
    public static string Expand(string path) =>
        Environment.ExpandEnvironmentVariables(path);

    public static bool IsExcluded(string path, IEnumerable<string> exclusions)
    {
        if (string.IsNullOrWhiteSpace(path))
            return true;

        foreach (var ex in exclusions)
        {
            if (string.IsNullOrWhiteSpace(ex))
                continue;

            var expanded = Expand(ex).TrimEnd('\\', '/');
            if (path.StartsWith(expanded, StringComparison.OrdinalIgnoreCase) ||
                path.Equals(expanded, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Fast directory size. Skips inaccessible/reparse entries and can stop early on a time budget.
    /// </summary>
    public static long TryGetDirectorySize(
        string path,
        CancellationToken ct = default,
        TimeSpan? timeBudget = null,
        Action<string>? onProgress = null)
    {
        long total = 0;
        try
        {
            if (!Directory.Exists(path))
                return 0;

            var budget = timeBudget ?? TimeSpan.FromSeconds(4);
            var sw = Stopwatch.StartNew();
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                ReturnSpecialDirectories = false,
                MaxRecursionDepth = 8
            };

            var counted = 0;
            foreach (var file in Directory.EnumerateFiles(path, "*", options))
            {
                ct.ThrowIfCancellationRequested();
                if (sw.Elapsed > budget)
                    break;

                try
                {
                    total += new FileInfo(file).Length;
                    counted++;
                    if (counted % 400 == 0)
                        onProgress?.Invoke($"Sized {counted:N0} files under {Path.GetFileName(path)}...");
                }
                catch
                {
                    // locked/disappeared
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // inaccessible root
        }

        return total;
    }

    /// <summary>Shallow size: files in folder + immediate subfolders only (very fast for Temp).</summary>
    public static long TryGetDirectorySizeShallow(string path, CancellationToken ct = default, int maxChildDirs = 200)
    {
        long total = 0;
        try
        {
            if (!Directory.Exists(path))
                return 0;

            var options = new EnumerationOptions
            {
                RecurseSubdirectories = false,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                ReturnSpecialDirectories = false
            };

            foreach (var file in Directory.EnumerateFiles(path, "*", options))
            {
                ct.ThrowIfCancellationRequested();
                try { total += new FileInfo(file).Length; }
                catch { /* skip */ }
            }

            var childCount = 0;
            foreach (var dir in Directory.EnumerateDirectories(path, "*", options))
            {
                ct.ThrowIfCancellationRequested();
                if (++childCount > maxChildDirs)
                    break;

                try
                {
                    foreach (var file in Directory.EnumerateFiles(dir, "*", options))
                    {
                        ct.ThrowIfCancellationRequested();
                        try { total += new FileInfo(file).Length; }
                        catch { /* skip */ }
                    }
                }
                catch
                {
                    // skip inaccessible child
                }
            }
        }
        catch
        {
            // ignore
        }

        return total;
    }

    public static IEnumerable<string> EnumerateFilesSafe(string path, string searchPattern = "*", SearchOption option = SearchOption.AllDirectories)
    {
        if (!Directory.Exists(path))
            yield break;

        EnumerationOptions options;
        if (option == SearchOption.AllDirectories)
        {
            options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                ReturnSpecialDirectories = false
            };
        }
        else
        {
            options = new EnumerationOptions
            {
                RecurseSubdirectories = false,
                IgnoreInaccessible = true,
                ReturnSpecialDirectories = false
            };
        }

        IEnumerable<string> files = [];
        try { files = Directory.EnumerateFiles(path, searchPattern, options); }
        catch { yield break; }

        foreach (var f in files)
            yield return f;
    }
}
