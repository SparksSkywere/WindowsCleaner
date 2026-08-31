using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;
using WindowsCleaner.Services;

namespace WindowsCleaner.ViewModels;

public partial class CustomCleanViewModel : ObservableObject
{
    private readonly CleanerService _cleaner;
    private readonly ConfigService _config;
    private readonly MainViewModel _main;

    public ObservableCollection<CleanItemViewModel> Items { get; } = [];
    public ObservableCollection<CleanCategoryOption> Categories { get; } = [];

    [ObservableProperty] private string _headerText = "Use Scan on a category (or Scan checked) — avoid scanning everything at once.";

    public CustomCleanViewModel(CleanerService cleaner, ConfigService config, MainViewModel main)
    {
        _cleaner = cleaner;
        _config = config;
        _main = main;

        foreach (var p in cleaner.Providers)
        {
            Categories.Add(new CleanCategoryOption
            {
                Id = p.Id,
                Name = p.DisplayName,
                Category = p.Category,
                // Default: only Windows junk checked so first Analyze isn't a full-system crawl
                IsEnabled = p.Id == "windows-junk"
            });
        }
    }

    public async Task AnalyzeAsync()
    {
        var ids = Categories.Where(c => c.IsEnabled).Select(c => c.Id).ToList();
        if (ids.Count == 0)
        {
            MessageBox.Show("Check at least one category, or use a category Scan button.", AppInfo.ProductName,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await RunAnalyzeAsync(ids, replaceAll: true).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task AnalyzeCategoryAsync(CleanCategoryOption? category)
    {
        if (category is null || _main.IsBusy)
            return;

        await RunAnalyzeAsync([category.Id], replaceAll: false).ConfigureAwait(true);
    }

    private async Task RunAnalyzeAsync(IReadOnlyList<string> providerIds, bool replaceAll)
    {
        var label = providerIds.Count == 1
            ? $"Scanning {Categories.FirstOrDefault(c => c.Id == providerIds[0])?.Name ?? providerIds[0]}..."
            : $"Scanning {providerIds.Count} categor(y/ies)...";

        await _main.RunBusyAsync(label, async (ct, progress) =>
        {
            var results = await _cleaner.AnalyzeAsync(providerIds, progress, ct).ConfigureAwait(false);
            UiThread.Send(() =>
            {
                if (replaceAll)
                {
                    Items.Clear();
                }
                else
                {
                    var removeIds = providerIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
                    for (var i = Items.Count - 1; i >= 0; i--)
                    {
                        if (removeIds.Contains(Items[i].Model.ProviderId))
                            Items.RemoveAt(i);
                    }
                }

                foreach (var r in results)
                    Items.Add(new CleanItemViewModel(r));

                var total = Items.Sum(i => i.SizeBytes);
                HeaderText = $"{Items.Count} item(s) · {FileSizeFormatter.Format(total)}";
                _main.SetSummary(HeaderText);
            });
        }).ConfigureAwait(true);
    }

    public async Task CleanAsync()
    {
        var selected = Items.Where(i => i.IsSelected).Select(i => i.Model).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("Select one or more items to clean.", AppInfo.ProductName,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (_config.Config.General.ConfirmBeforeClean)
        {
            var size = selected.Sum(s => s.SizeBytes);
            if (MessageBox.Show(
                    $"Clean {selected.Count} item(s) ({FileSizeFormatter.Format(size)})?",
                    AppInfo.ProductName,
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
        }

        await _main.RunBusyAsync("Cleaning...", async (ct, progress) =>
        {
            var result = await _cleaner.CleanAsync(selected, progress, ct).ConfigureAwait(false);
            UiThread.Send(() =>
            {
                _main.SetSummary($"Freed {FileSizeFormatter.Format(result.BytesFreed)} · {result.ItemsFailed} failed");
                Items.Clear();
                HeaderText = $"Cleaned — freed {FileSizeFormatter.Format(result.BytesFreed)}";
            });
        }).ConfigureAwait(true);
    }
}

public partial class CleanCategoryOption : ObservableObject
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";

    [ObservableProperty] private bool _isEnabled = true;
}
