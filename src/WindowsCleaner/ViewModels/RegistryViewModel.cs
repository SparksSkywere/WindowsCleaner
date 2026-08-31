using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using WindowsCleaner.Helpers;
using WindowsCleaner.Services;

namespace WindowsCleaner.ViewModels;

public partial class RegistryViewModel : ObservableObject
{
    private readonly RegistryCleanerService _registry;
    private readonly ConfigService _config;
    private readonly ElevationService _elevation;
    private readonly MainViewModel _main;

    public ObservableCollection<RegistryIssueViewModel> Issues { get; } = [];

    [ObservableProperty] private string _headerText = "Scan for broken or orphaned registry entries.";
    [ObservableProperty] private string? _lastBackupPath;

    public RegistryViewModel(
        RegistryCleanerService registry,
        ConfigService config,
        ElevationService elevation,
        MainViewModel main)
    {
        _registry = registry;
        _config = config;
        _elevation = elevation;
        _main = main;
    }

    public async Task ScanAsync()
    {
        await _main.RunBusyAsync("Scanning registry...", async (ct, progress) =>
        {
            var results = await _registry.ScanAsync(progress, ct).ConfigureAwait(false);
            UiThread.Send(() =>
            {
                Issues.Clear();
                foreach (var r in results)
                    Issues.Add(new RegistryIssueViewModel(r));
                HeaderText = $"{results.Count} issue(s) found";
                _main.SetSummary(HeaderText);
            });
        }).ConfigureAwait(true);
    }

    public async Task FixAsync()
    {
        var selected = Issues.Where(i => i.IsSelected).Select(i => i.Model).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("Select one or more issues to fix.", AppInfo.ProductName,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!_elevation.IsElevated && selected.Any(s =>
                s.Hive.Contains("HKLM", StringComparison.OrdinalIgnoreCase) ||
                s.Hive.Contains("LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase) ||
                s.Hive.Contains("HKCR", StringComparison.OrdinalIgnoreCase)))
        {
            var elevate = MessageBox.Show(
                "Some fixes require administrator rights. Relaunch elevated?",
                AppInfo.ProductName,
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (elevate == MessageBoxResult.Yes)
            {
                _main.RelaunchElevatedCommand.Execute(null);
                return;
            }
        }

        if (_config.Config.General.ConfirmBeforeRegistryFix)
        {
            var msg = _config.Config.Advanced.CreateRegistryBackup
                ? $"Fix {selected.Count} issue(s)? A .reg backup will be created first."
                : $"Fix {selected.Count} issue(s)? Backup is disabled in Options.";
            if (MessageBox.Show(msg, AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Warning) !=
                MessageBoxResult.Yes)
                return;
        }

        await _main.RunBusyAsync("Fixing registry...", async (ct, progress) =>
        {
            var (fixedCount, backup) = await _registry.FixAsync(
                selected,
                _config.Config.Advanced.CreateRegistryBackup,
                ct).ConfigureAwait(false);

            var results = await _registry.ScanAsync(progress, ct).ConfigureAwait(false);
            UiThread.Send(() =>
            {
                LastBackupPath = backup;
                Issues.Clear();
                foreach (var r in results)
                    Issues.Add(new RegistryIssueViewModel(r));
                HeaderText = $"Fixed {fixedCount} issue(s)";
                if (!string.IsNullOrEmpty(backup))
                    HeaderText += $" · backup: {System.IO.Path.GetFileName(backup)}";
                _main.SetSummary(HeaderText);
            });
        }).ConfigureAwait(true);
    }
}
