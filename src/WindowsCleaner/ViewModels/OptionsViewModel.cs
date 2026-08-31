using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;
using WindowsCleaner.Services;
using WindowsCleaner.Themes;

namespace WindowsCleaner.ViewModels;

public partial class OptionsViewModel : ObservableObject
{
    private readonly ConfigService _config;
    private readonly SchedulerService _scheduler;
    private readonly MainViewModel _main;

    [ObservableProperty] private bool _confirmBeforeClean;
    [ObservableProperty] private bool _confirmBeforeRegistryFix;
    [ObservableProperty] private bool _createRegistryBackup;
    [ObservableProperty] private bool _cleanTemp;
    [ObservableProperty] private bool _cleanRecycleBin;
    [ObservableProperty] private bool _cleanThumbnails;
    [ObservableProperty] private bool _cleanBrowserCache;
    [ObservableProperty] private bool _cleanBrowserCookies;
    [ObservableProperty] private bool _cleanBrowserHistory;
    [ObservableProperty] private bool _cleanBrowserFormData;
    [ObservableProperty] private bool _cleanErrorReports;
    [ObservableProperty] private bool _cleanMemoryDumps;
    [ObservableProperty] private bool _cleanRecentDocs;
    [ObservableProperty] private bool _cleanPrefetch;
    [ObservableProperty] private bool _cleanAppCaches;
    [ObservableProperty] private bool _cleanWindowsUpdate;
    [ObservableProperty] private bool _cleanDeliveryOptimization;
    [ObservableProperty] private bool _cleanJumpLists;
    [ObservableProperty] private bool _cleanLogFiles;
    [ObservableProperty] private bool _cleanFontCache;
    [ObservableProperty] private bool _cleanShaderCache;
    [ObservableProperty] private bool _cleanIconCache;
    [ObservableProperty] private bool _cleanInternetCache;
    [ObservableProperty] private bool _cleanOldWindows;
    [ObservableProperty] private bool _cleanDnsCache;
    [ObservableProperty] private bool _cleanClipboard;
    [ObservableProperty] private bool _cleanBrowserDownloads;
    [ObservableProperty] private bool _cleanBrowserSessions;
    [ObservableProperty] private ThemeOption? _selectedTheme;
    [ObservableProperty] private int _scheduleHour;
    [ObservableProperty] private int _scheduleMinute;
    [ObservableProperty] private bool _scheduleExists;
    [ObservableProperty] private string _excludePathsText = "";
    [ObservableProperty] private string _cookieKeepText = "";
    [ObservableProperty] private int _logRetentionDays;

    public ObservableCollection<ThemeOption> ThemeOptions { get; } = new(ThemeCatalog.PickerOptions);

    private bool _loading;

    public OptionsViewModel(ConfigService config, SchedulerService scheduler, MainViewModel main)
    {
        _config = config;
        _scheduler = scheduler;
        _main = main;
        LoadFromConfig();
    }

    partial void OnSelectedThemeChanged(ThemeOption? value)
    {
        if (_loading || value is null) return;
        ThemeManager.Apply(value.Id);
    }

    public void RevertThemePreview() =>
        ThemeManager.Apply(_config.Config.General.Theme);

    public void LoadFromConfig()
    {
        _loading = true;
        var c = _config.Config;
        ConfirmBeforeClean = c.General.ConfirmBeforeClean;
        ConfirmBeforeRegistryFix = c.General.ConfirmBeforeRegistryFix;
        CreateRegistryBackup = c.Advanced.CreateRegistryBackup;
        CleanTemp = c.Clean.CleanTemp;
        CleanRecycleBin = c.Clean.CleanRecycleBin;
        CleanThumbnails = c.Clean.CleanThumbnails;
        CleanBrowserCache = c.Clean.CleanBrowserCache;
        CleanBrowserCookies = c.Clean.CleanBrowserCookies;
        CleanBrowserHistory = c.Clean.CleanBrowserHistory;
        CleanBrowserFormData = c.Clean.CleanBrowserFormData;
        CleanErrorReports = c.Clean.CleanErrorReports;
        CleanMemoryDumps = c.Clean.CleanMemoryDumps;
        CleanRecentDocs = c.Clean.CleanRecentDocs;
        CleanPrefetch = c.Clean.CleanPrefetch;
        CleanAppCaches = c.Clean.CleanAppCaches;
        CleanWindowsUpdate = c.Clean.CleanWindowsUpdate;
        CleanDeliveryOptimization = c.Clean.CleanDeliveryOptimization;
        CleanJumpLists = c.Clean.CleanJumpLists;
        CleanLogFiles = c.Clean.CleanLogFiles;
        CleanFontCache = c.Clean.CleanFontCache;
        CleanShaderCache = c.Clean.CleanShaderCache;
        CleanIconCache = c.Clean.CleanIconCache;
        CleanInternetCache = c.Clean.CleanInternetCache;
        CleanOldWindows = c.Clean.CleanOldWindows;
        CleanDnsCache = c.Clean.CleanDnsCache;
        CleanClipboard = c.Clean.CleanClipboard;
        CleanBrowserDownloads = c.Clean.CleanBrowserDownloads;
        CleanBrowserSessions = c.Clean.CleanBrowserSessions;
        var themeId = ThemeCatalog.NormalizeId(c.General.Theme);
        SelectedTheme = ThemeOptions.FirstOrDefault(t => t.Id == themeId) ?? ThemeOptions[0];
        ScheduleHour = c.Schedule.Hour;
        ScheduleMinute = c.Schedule.Minute;
        LogRetentionDays = c.Advanced.LogRetentionDays;
        ExcludePathsText = string.Join(Environment.NewLine, c.Exclusions.Paths);
        CookieKeepText = string.Join(Environment.NewLine, c.Cookies.KeepDomains);
        ScheduleExists = _scheduler.TaskExists();
        _loading = false;
    }

    public void Save()
    {
        var c = _config.Config;
        c.General.ConfirmBeforeClean = ConfirmBeforeClean;
        c.General.ConfirmBeforeRegistryFix = ConfirmBeforeRegistryFix;
        c.Advanced.CreateRegistryBackup = CreateRegistryBackup;
        c.Advanced.LogRetentionDays = LogRetentionDays;
        c.Clean.CleanTemp = CleanTemp;
        c.Clean.CleanRecycleBin = CleanRecycleBin;
        c.Clean.CleanThumbnails = CleanThumbnails;
        c.Clean.CleanBrowserCache = CleanBrowserCache;
        c.Clean.CleanBrowserCookies = CleanBrowserCookies;
        c.Clean.CleanBrowserHistory = CleanBrowserHistory;
        c.Clean.CleanBrowserFormData = CleanBrowserFormData;
        c.Clean.CleanErrorReports = CleanErrorReports;
        c.Clean.CleanMemoryDumps = CleanMemoryDumps;
        c.Clean.CleanRecentDocs = CleanRecentDocs;
        c.Clean.CleanPrefetch = CleanPrefetch;
        c.Clean.CleanAppCaches = CleanAppCaches;
        c.Clean.CleanWindowsUpdate = CleanWindowsUpdate;
        c.Clean.CleanDeliveryOptimization = CleanDeliveryOptimization;
        c.Clean.CleanJumpLists = CleanJumpLists;
        c.Clean.CleanLogFiles = CleanLogFiles;
        c.Clean.CleanFontCache = CleanFontCache;
        c.Clean.CleanShaderCache = CleanShaderCache;
        c.Clean.CleanIconCache = CleanIconCache;
        c.Clean.CleanInternetCache = CleanInternetCache;
        c.Clean.CleanOldWindows = CleanOldWindows;
        c.Clean.CleanDnsCache = CleanDnsCache;
        c.Clean.CleanClipboard = CleanClipboard;
        c.Clean.CleanBrowserDownloads = CleanBrowserDownloads;
        c.Clean.CleanBrowserSessions = CleanBrowserSessions;
        var themeId = SelectedTheme?.Id ?? ThemeCatalog.SystemId;
        c.General.Theme = ThemeManager.ToConfigValue(themeId);
        ThemeManager.Apply(themeId);
        c.Schedule.Hour = ScheduleHour;
        c.Schedule.Minute = ScheduleMinute;
        c.Exclusions.Paths = ExcludePathsText
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        c.Cookies.KeepDomains = CookieKeepText
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        _config.Save();
        _main.SetSummary("Options saved");
    }

    [RelayCommand]
    private void CreateSchedule()
    {
        Save();
        var ok = _scheduler.CreateDailyTask(new TimeSpan(ScheduleHour, ScheduleMinute, 0));
        ScheduleExists = _scheduler.TaskExists();
        MessageBox.Show(
            ok ? "Daily cleanup schedule created." : "Failed to create schedule. Try running as administrator.",
            AppInfo.ProductName,
            MessageBoxButton.OK,
            ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    [RelayCommand]
    private void RemoveSchedule()
    {
        _scheduler.RemoveTask();
        ScheduleExists = _scheduler.TaskExists();
    }
}
