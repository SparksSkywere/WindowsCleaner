using WindowsCleaner.Models;

namespace WindowsCleaner.Services;

public interface ICleanerProvider
{
    string Id { get; }
    string Category { get; }
    string DisplayName { get; }
    bool IsEnabledByDefault(AppConfig config);
    Task<IReadOnlyList<CleanItem>> AnalyzeAsync(CleanContext ctx, CancellationToken ct);
    Task<CleanResult> CleanAsync(
        IEnumerable<CleanItem> items,
        CleanContext ctx,
        IProgress<CleanProgress>? progress,
        CancellationToken ct);
}
