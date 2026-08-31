using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;
using WindowsCleaner.Services;
using WindowsCleaner.Services.Tools;

namespace WindowsCleaner.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ConfigService _config;
    private readonly LogService _log;
    private readonly ElevationService _elevation;
    private CancellationTokenSource? _cts;

    public ObservableCollection<NavItemViewModel> NavItems { get; } = [];
    public ObservableCollection<string> LogEntries { get; } = [];

    public HealthCheckViewModel HealthCheck { get; }
    public CustomCleanViewModel CustomClean { get; }
    public RegistryViewModel Registry { get; }
    public ToolsHubViewModel Tools { get; }
    public OptionsViewModel Options { get; }

    [ObservableProperty] private NavItemViewModel? _selectedNav;
    [ObservableProperty] private object? _currentModule;
    [ObservableProperty] private string _statusText = "Ready";
    [ObservableProperty] private string _summaryText = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private double _progressValue;
    [ObservableProperty] private bool _isProgressIndeterminate;
    [ObservableProperty] private string _primaryActionLabel = "Analyze";
    [ObservableProperty] private string _secondaryActionLabel = "Clean selected";
    [ObservableProperty] private string _toolbarHint = "";

    public MainViewModel(
        CleanerService cleaner,
        HealthCheckService health,
        RegistryCleanerService registry,
        SchedulerService scheduler,
        ConfigService config,
        LogService log,
        ElevationService elevation,
        StartupService startup,
        UninstallService uninstall,
        BrowserPluginService browserPlugins,
        RestorePointService restorePoints,
        DiskScannerService diskScanner,
        DuplicateFinderService duplicates,
        WipeService wipe,
        CloudCleanerService cloud,
        PerformanceService performance)
    {
        _config = config;
        _log = log;
        _elevation = elevation;

        HealthCheck = new HealthCheckViewModel(health, this);
        CustomClean = new CustomCleanViewModel(cleaner, config, this);
        Registry = new RegistryViewModel(registry, config, elevation, this);
        Tools = new ToolsHubViewModel(startup, uninstall, browserPlugins, restorePoints, diskScanner, duplicates, wipe, cloud, performance, elevation, this);
        Options = new OptionsViewModel(config, scheduler, this);

        NavItems.Add(new NavItemViewModel(AppModule.HealthCheck, "Health Check", "✓"));
        NavItems.Add(new NavItemViewModel(AppModule.CustomClean, "Custom Clean", "⌫"));
        NavItems.Add(new NavItemViewModel(AppModule.Registry, "Registry", "▤"));
        NavItems.Add(new NavItemViewModel(AppModule.Tools, "Tools", "⚙"));

        _log.MessageLogged += (_, line) => UiThread.Post(() =>
        {
            LogEntries.Add(line);
            while (LogEntries.Count > 1000)
                LogEntries.RemoveAt(0);
        });
    }

    [RelayCommand]
    private void Loaded()
    {
        _log.Info($"{AppInfo.ProductName} {AppInfo.Version} started.");
        if (!_elevation.IsElevated)
            _log.Info("Running as standard user. Some system cleans may require elevation.");

        var last = _config.Config.General.LastModule;
        var nav = NavItems.FirstOrDefault(n => n.Module.ToString() == last)
                  ?? NavItems[0];
        SelectedNav = nav;
    }

    partial void OnSelectedNavChanged(NavItemViewModel? value)
    {
        if (value is null) return;

        foreach (var n in NavItems)
            n.IsSelected = n == value;

        CurrentModule = value.Module switch
        {
            AppModule.HealthCheck => HealthCheck,
            AppModule.CustomClean => CustomClean,
            AppModule.Registry => Registry,
            AppModule.Tools => Tools,
            _ => HealthCheck
        };

        _config.Config.General.LastModule = value.Module.ToString();
        _config.Save();
        UpdateActionLabels();
        SummaryText = "";

        if (value.Module == AppModule.Tools &&
            Tools.SelectedTool?.Kind is not (ToolKind.DiskAnalyzer or ToolKind.DuplicateFinder))
            _ = Tools.RefreshAsync();
    }

    private void UpdateActionLabels()
    {
        PrimaryActionLabel = SelectedNav?.Module switch
        {
            AppModule.HealthCheck => "Scan",
            AppModule.CustomClean => "Scan checked",
            AppModule.Registry => "Scan issues",
            AppModule.Tools => "Refresh",
            _ => "Analyze"
        };

        SecondaryActionLabel = SelectedNav?.Module switch
        {
            AppModule.HealthCheck => "Fix selected",
            AppModule.CustomClean => "Clean selected",
            AppModule.Registry => "Fix selected",
            AppModule.Tools => "Run action",
            _ => "Clean selected"
        };

        ToolbarHint = SelectedNav?.Module == AppModule.CustomClean
            ? "Tip: use each category’s Scan button for faster checks"
            : "";
    }

    private bool CanRun() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task PrimaryActionAsync()
    {
        switch (SelectedNav?.Module)
        {
            case AppModule.HealthCheck:
                await HealthCheck.ScanAsync().ConfigureAwait(true);
                break;
            case AppModule.CustomClean:
                await CustomClean.AnalyzeAsync().ConfigureAwait(true);
                break;
            case AppModule.Registry:
                await Registry.ScanAsync().ConfigureAwait(true);
                break;
            case AppModule.Tools:
                await Tools.RefreshAsync().ConfigureAwait(true);
                break;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task SecondaryActionAsync()
    {
        switch (SelectedNav?.Module)
        {
            case AppModule.HealthCheck:
                await HealthCheck.FixAsync().ConfigureAwait(true);
                break;
            case AppModule.CustomClean:
                await CustomClean.CleanAsync().ConfigureAwait(true);
                break;
            case AppModule.Registry:
                await Registry.FixAsync().ConfigureAwait(true);
                break;
            case AppModule.Tools:
                await Tools.RunActionAsync().ConfigureAwait(true);
                break;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        _cts?.Cancel();
        StatusText = "Cancelling...";
    }

    [RelayCommand]
    private void ClearLog() => LogEntries.Clear();

    [RelayCommand]
    private void OpenConfigFolder()
    {
        Directory.CreateDirectory(_config.AppDataDirectory);
        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{_config.AppDataDirectory}\"",
            UseShellExecute = true
        });
    }

    [RelayCommand]
    private void SelectAll()
    {
        switch (CurrentModule)
        {
            case HealthCheckViewModel h:
                foreach (var i in h.Items) i.IsSelected = true;
                break;
            case CustomCleanViewModel c:
                foreach (var i in c.Items) i.IsSelected = true;
                break;
            case RegistryViewModel r:
                foreach (var i in r.Issues) i.IsSelected = true;
                break;
        }
    }

    [RelayCommand]
    private void SelectNone()
    {
        switch (CurrentModule)
        {
            case HealthCheckViewModel h:
                foreach (var i in h.Items) i.IsSelected = false;
                break;
            case CustomCleanViewModel c:
                foreach (var i in c.Items) i.IsSelected = false;
                break;
            case RegistryViewModel r:
                foreach (var i in r.Issues) i.IsSelected = false;
                break;
        }
    }

    [RelayCommand]
    private void RelaunchElevated()
    {
        if (_elevation.IsElevated)
        {
            MessageBox.Show("Already running as administrator.", AppInfo.ProductName,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (_elevation.TryRelaunchElevated())
            Application.Current.Shutdown();
    }

    internal async Task RunBusyAsync(string status, Func<CancellationToken, IProgress<CleanProgress>, Task> work)
    {
        if (IsBusy) return;

        _cts = new CancellationTokenSource();
        IsBusy = true;
        StatusText = status;
        IsProgressIndeterminate = true;
        ProgressValue = 0;
        PrimaryActionCommand.NotifyCanExecuteChanged();
        SecondaryActionCommand.NotifyCanExecuteChanged();

        var progress = new Progress<CleanProgress>(p =>
        {
            UiThread.Post(() =>
            {
                if (!string.IsNullOrEmpty(p.Message))
                    StatusText = p.Message;
                IsProgressIndeterminate = p.IsIndeterminate;
                if (!p.IsIndeterminate)
                    ProgressValue = p.Percent;
            });
        });

        try
        {
            await work(_cts.Token, progress).ConfigureAwait(true);
            StatusText = "Ready";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Cancelled";
            _log.Warn("Operation cancelled.");
        }
        catch (Exception ex)
        {
            StatusText = "Error";
            _log.Error(ex.Message);
            MessageBox.Show(ex.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
            IsProgressIndeterminate = false;
            ProgressValue = 0;
            _cts.Dispose();
            _cts = null;
            PrimaryActionCommand.NotifyCanExecuteChanged();
            SecondaryActionCommand.NotifyCanExecuteChanged();
        }
    }

    internal void SetSummary(string text) => SummaryText = text;
}
