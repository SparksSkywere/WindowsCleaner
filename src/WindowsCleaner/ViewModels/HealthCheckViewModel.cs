using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using WindowsCleaner.Helpers;
using WindowsCleaner.Services;

namespace WindowsCleaner.ViewModels;

public partial class HealthCheckViewModel : ObservableObject
{
    private readonly HealthCheckService _health;
    private readonly MainViewModel _main;

    public ObservableCollection<HealthItemViewModel> Items { get; } = [];

    [ObservableProperty] private string _headerText = "Scan your PC for cleanup opportunities.";

    public HealthCheckViewModel(HealthCheckService health, MainViewModel main)
    {
        _health = health;
        _main = main;
    }

    public async Task ScanAsync()
    {
        await _main.RunBusyAsync("Running health check...", async (ct, progress) =>
        {
            var results = await _health.ScanAsync(progress, ct).ConfigureAwait(false);
            UiThread.Send(() =>
            {
                Items.Clear();
                foreach (var r in results)
                    Items.Add(new HealthItemViewModel(r));
                var total = results.Sum(r => r.SizeBytes);
                HeaderText = results.Count == 0
                    ? "Looking good — no major cleanup recommendations."
                    : $"{results.Count} recommendation(s) · {FileSizeFormatter.Format(total)} reclaimable";
                _main.SetSummary(HeaderText);
            });
        }).ConfigureAwait(true);
    }

    public async Task FixAsync()
    {
        var selected = Items.Where(i => i.IsSelected).Select(i => i.Model).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("Select one or more recommendations to fix.", AppInfo.ProductName,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(
                $"Fix {selected.Count} selected item(s)?",
                AppInfo.ProductName,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        await _main.RunBusyAsync("Applying fixes...", async (ct, progress) =>
        {
            var result = await _health.FixAsync(selected, progress, ct).ConfigureAwait(false);
            var refreshed = await _health.ScanAsync(progress, ct).ConfigureAwait(false);
            UiThread.Send(() =>
            {
                Items.Clear();
                foreach (var r in refreshed)
                    Items.Add(new HealthItemViewModel(r));
                HeaderText = $"Fixed — freed {FileSizeFormatter.Format(result.BytesFreed)}";
                _main.SetSummary(HeaderText);
            });
        }).ConfigureAwait(true);
    }
}
