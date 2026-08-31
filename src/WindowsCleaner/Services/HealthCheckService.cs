using System.IO;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;

namespace WindowsCleaner.Services;

public sealed class HealthCheckService
{
    private readonly CleanerService _cleaner;
    private readonly LogService _log;

    public HealthCheckService(CleanerService cleaner, LogService log)
    {
        _cleaner = cleaner;
        _log = log;
    }

    public async Task<IReadOnlyList<HealthCheckItem>> ScanAsync(
        IProgress<CleanProgress>? progress,
        CancellationToken ct)
    {
        var items = new List<HealthCheckItem>();

        progress?.Report(new CleanProgress { Message = "Scanning Windows junk...", IsIndeterminate = true });
        // Light providers only — Application caches (Store packages) are slow; use Custom Clean for those
        var cleanItems = await _cleaner.AnalyzeAsync(
            ["windows-junk", "browsers", "privacy"],
            progress,
            ct).ConfigureAwait(false);
        var byCategory = cleanItems.GroupBy(i => i.Category);

        foreach (var group in byCategory)
        {
            var size = group.Sum(i => i.SizeBytes);
            if (size <= 0) continue;

            items.Add(new HealthCheckItem
            {
                Id = $"clean:{group.Key}",
                Title = $"{group.Key} junk",
                Detail = $"{group.Count()} item(s) · {FileSizeFormatter.Format(size)}",
                SizeBytes = size,
                Severity = size > 500L * 1024 * 1024 ? HealthSeverity.Warning : HealthSeverity.Info,
                IsSelected = true,
                ActionId = $"clean:{string.Join(",", group.Select(g => g.ProviderId).Distinct())}"
            });
        }

        progress?.Report(new CleanProgress { Message = "Checking disk space...", IsIndeterminate = true });
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed))
        {
            ct.ThrowIfCancellationRequested();
            var freePct = drive.TotalSize > 0 ? (double)drive.AvailableFreeSpace / drive.TotalSize : 1;
            if (freePct < 0.15)
            {
                items.Add(new HealthCheckItem
                {
                    Id = $"disk:{drive.Name}",
                    Title = $"Low disk space on {drive.Name}",
                    Detail = $"{FileSizeFormatter.Format(drive.AvailableFreeSpace)} free of {FileSizeFormatter.Format(drive.TotalSize)}",
                    SizeBytes = drive.TotalSize - drive.AvailableFreeSpace,
                    Severity = freePct < 0.08 ? HealthSeverity.Critical : HealthSeverity.Warning,
                    IsSelected = false,
                    ActionId = "disk-analyzer"
                });
            }
        }

        progress?.Report(new CleanProgress { Message = "Checking temp folders...", IsIndeterminate = true });
        var tempSize = PathHelper.TryGetDirectorySize(Path.GetTempPath(), ct, TimeSpan.FromSeconds(2));
        if (tempSize > 100L * 1024 * 1024 && items.All(i => i.Id != "clean:Windows"))
        {
            items.Add(new HealthCheckItem
            {
                Id = "temp",
                Title = "Large temporary folder",
                Detail = FileSizeFormatter.Format(tempSize),
                SizeBytes = tempSize,
                Severity = HealthSeverity.Warning,
                IsSelected = true,
                ActionId = "clean:windows-junk"
            });
        }

        _log.Info($"Health check: {items.Count} recommendation(s).");
        return items;
    }

    public async Task<CleanResult> FixAsync(
        IEnumerable<HealthCheckItem> selected,
        IProgress<CleanProgress>? progress,
        CancellationToken ct)
    {
        var providerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in selected.Where(i => i.IsSelected))
        {
            if (!item.ActionId.StartsWith("clean:", StringComparison.OrdinalIgnoreCase))
                continue;

            var rest = item.ActionId["clean:".Length..];
            foreach (var id in rest.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                providerIds.Add(id);
        }

        // If category-based ids like "Windows", map via analyze of all and filter
        var analyzed = await _cleaner.AnalyzeAsync(
            providerIds.Count > 0 ? providerIds : null,
            progress,
            ct).ConfigureAwait(false);

        foreach (var item in analyzed)
            item.IsSelected = true;

        return await _cleaner.CleanAsync(analyzed, progress, ct).ConfigureAwait(false);
    }
}
