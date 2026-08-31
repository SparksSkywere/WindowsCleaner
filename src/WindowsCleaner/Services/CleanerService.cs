using WindowsCleaner.Helpers;
using WindowsCleaner.Models;
using WindowsCleaner.Services.Cleaners;

namespace WindowsCleaner.Services;

public sealed class CleanerService
{
    private readonly ConfigService _config;
    private readonly LogService _log;
    private readonly List<ICleanerProvider> _providers;

    public CleanerService(ConfigService config, LogService log)
    {
        _config = config;
        _log = log;
        _providers =
        [
            new WindowsJunkCleaner(),
            new BrowserCleaner(),
            new ApplicationCleaner(),
            new PrivacyCleaner()
        ];
    }

    public IReadOnlyList<ICleanerProvider> Providers => _providers;

    public async Task<IReadOnlyList<CleanItem>> AnalyzeAsync(
        IEnumerable<string>? providerIds,
        IProgress<CleanProgress>? progress,
        CancellationToken ct)
    {
        var ids = providerIds?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<ICleanerProvider> providers;

        if (ids is { Count: > 0 })
        {
            providers = _providers.Where(p => ids.Contains(p.Id)).ToList();
        }
        else
        {
            providers = _providers.Where(p => p.IsEnabledByDefault(_config.Config)).ToList();
        }

        var ctx = _config.CreateCleanContext(providers.Select(p => p.Id), progress);
        var all = new List<CleanItem>();
        var index = 0;

        foreach (var provider in providers)
        {
            ct.ThrowIfCancellationRequested();
            index++;
            progress?.Report(new CleanProgress
            {
                Message = $"Analyzing {provider.DisplayName}...",
                Percent = providers.Count == 0 ? 100 : (index - 1) * 100.0 / providers.Count,
                IsIndeterminate = true
            });

            try
            {
                var items = await provider.AnalyzeAsync(ctx, ct).ConfigureAwait(false);
                all.AddRange(items);
                _log.Info($"{provider.DisplayName}: {items.Count} item(s), {FileSizeFormatter.Format(items.Sum(i => i.SizeBytes))}");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _log.Error($"{provider.DisplayName} analyze failed: {ex.Message}");
            }
        }

        progress?.Report(new CleanProgress
        {
            Message = $"Found {all.Count} item(s)",
            Percent = 100,
            IsIndeterminate = false
        });

        return all;
    }

    public async Task<CleanResult> CleanAsync(
        IEnumerable<CleanItem> items,
        IProgress<CleanProgress>? progress,
        CancellationToken ct)
    {
        var selected = items.Where(i => i.IsSelected).ToList();
        var result = new CleanResult();
        var byProvider = selected.GroupBy(i => i.ProviderId);
        var ctx = _config.CreateCleanContext(byProvider.Select(g => g.Key));

        foreach (var group in byProvider)
        {
            ct.ThrowIfCancellationRequested();
            var provider = _providers.FirstOrDefault(p => p.Id == group.Key);
            if (provider is null)
                continue;

            _log.Info($"Cleaning {provider.DisplayName}...");
            try
            {
                var partial = await provider.CleanAsync(group, ctx, progress, ct).ConfigureAwait(false);
                result.ItemsProcessed += partial.ItemsProcessed;
                result.ItemsSucceeded += partial.ItemsSucceeded;
                result.ItemsFailed += partial.ItemsFailed;
                result.ItemsSkipped += partial.ItemsSkipped;
                result.BytesFreed += partial.BytesFreed;
                result.Errors.AddRange(partial.Errors);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _log.Error($"Clean failed ({provider.DisplayName}): {ex.Message}");
                result.Errors.Add(ex.Message);
            }
        }

        _log.Success($"Clean complete: freed {FileSizeFormatter.Format(result.BytesFreed)} " +
                     $"({result.ItemsSucceeded} ok, {result.ItemsFailed} failed)");
        return result;
    }
}
