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

public partial class ToolsHubViewModel : ObservableObject
{
    private readonly StartupService _startup;
    private readonly UninstallService _uninstall;
    private readonly BrowserPluginService _browserPlugins;
    private readonly RestorePointService _restorePoints;
    private readonly DiskScannerService _diskScanner;
    private readonly DuplicateFinderService _duplicates;
    private readonly WipeService _wipe;
    private readonly CloudCleanerService _cloud;
    private readonly PerformanceService _performance;
    private readonly ElevationService _elevation;
    private readonly MainViewModel _main;
    private IReadOnlyList<InstalledProgram> _allPrograms = [];
    private bool _suppressToolRefresh;

    public ObservableCollection<ToolNavItem> ToolNav { get; } = [];
    public ObservableCollection<DriveOption> WipeDrives { get; } = [];

    [ObservableProperty] private ToolNavItem? _selectedTool;
    [ObservableProperty] private string _statusMessage = "Choose a tool from the list.";
    [ObservableProperty] private DriveOption? _selectedWipeDrive;

    public ObservableCollection<StartupEntry> StartupItems { get; } = [];
    public ObservableCollection<InstalledProgram> Programs { get; } = [];
    public ObservableCollection<BrowserExtension> Extensions { get; } = [];
    public ObservableCollection<RestorePointInfo> RestorePoints { get; } = [];
    public ObservableCollection<DiskNode> DiskItems { get; } = [];
    public ObservableCollection<DuplicateGroupViewModel> DuplicateGroups { get; } = [];
    public ObservableCollection<CloudCacheItem> CloudItems { get; } = [];
    public ObservableCollection<ProcessInfoItem> Processes { get; } = [];

    [ObservableProperty] private string _diskPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    [ObservableProperty] private string _duplicatePath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    [ObservableProperty] private string _wipeDrive = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
    [ObservableProperty] private InstalledProgram? _selectedProgram;
    [ObservableProperty] private StartupEntry? _selectedStartup;
    [ObservableProperty] private BrowserExtension? _selectedExtension;
    [ObservableProperty] private RestorePointInfo? _selectedRestorePoint;
    [ObservableProperty] private DiskNode? _selectedDiskItem;
    [ObservableProperty] private ProcessInfoItem? _selectedProcess;
    [ObservableProperty] private string _searchText = "";

    public ToolsHubViewModel(
        StartupService startup,
        UninstallService uninstall,
        BrowserPluginService browserPlugins,
        RestorePointService restorePoints,
        DiskScannerService diskScanner,
        DuplicateFinderService duplicates,
        WipeService wipe,
        CloudCleanerService cloud,
        PerformanceService performance,
        ElevationService elevation,
        MainViewModel main)
    {
        _startup = startup;
        _uninstall = uninstall;
        _browserPlugins = browserPlugins;
        _restorePoints = restorePoints;
        _diskScanner = diskScanner;
        _duplicates = duplicates;
        _wipe = wipe;
        _cloud = cloud;
        _performance = performance;
        _elevation = elevation;
        _main = main;

        ToolNav.Add(new ToolNavItem(ToolKind.Startup, "Startup"));
        ToolNav.Add(new ToolNavItem(ToolKind.Uninstaller, "Uninstall"));
        ToolNav.Add(new ToolNavItem(ToolKind.BrowserPlugins, "Browser Plugins"));
        ToolNav.Add(new ToolNavItem(ToolKind.SystemRestore, "System Restore"));
        ToolNav.Add(new ToolNavItem(ToolKind.DiskAnalyzer, "Disk Analyzer"));
        ToolNav.Add(new ToolNavItem(ToolKind.DuplicateFinder, "Duplicate Finder"));
        ToolNav.Add(new ToolNavItem(ToolKind.DriveWiper, "Drive Wiper"));
        ToolNav.Add(new ToolNavItem(ToolKind.CloudCleaner, "Cloud Cleaner"));
        ToolNav.Add(new ToolNavItem(ToolKind.Performance, "Performance"));

        ReloadDrives();

        _suppressToolRefresh = true;
        SelectedTool = ToolNav[0];
        _suppressToolRefresh = false;
    }

    partial void OnSelectedToolChanged(ToolNavItem? value)
    {
        if (_suppressToolRefresh || value is null || _main.IsBusy)
            return;

        if (value.Kind is ToolKind.DiskAnalyzer or ToolKind.DuplicateFinder)
        {
            StatusMessage = value.Kind == ToolKind.DiskAnalyzer
                ? "Choose a path and click Analyze."
                : "Choose a path and click Find.";
            return;
        }

        _ = RefreshAsync();
    }

    partial void OnSearchTextChanged(string value) => ApplyProgramFilter();

    partial void OnSelectedWipeDriveChanged(DriveOption? value)
    {
        if (value is not null)
            WipeDrive = value.Root;
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (SelectedTool is null) return;

        await _main.RunBusyAsync($"Loading {SelectedTool.Title}...", async (ct, progress) =>
        {
            switch (SelectedTool.Kind)
            {
                case ToolKind.Startup:
                    var startups = await _startup.GetEntriesAsync(ct).ConfigureAwait(false);
                    UiThread.Send(() =>
                    {
                        StartupItems.Clear();
                        foreach (var s in startups) StartupItems.Add(s);
                        StatusMessage = $"{startups.Count} startup item(s)";
                    });
                    break;

                case ToolKind.Uninstaller:
                    var programs = await _uninstall.GetProgramsAsync(ct).ConfigureAwait(false);
                    UiThread.Send(() =>
                    {
                        _allPrograms = programs;
                        ApplyProgramFilter();
                        StatusMessage = $"{Programs.Count} program(s)";
                    });
                    break;

                case ToolKind.BrowserPlugins:
                    var ext = await _browserPlugins.GetExtensionsAsync(ct).ConfigureAwait(false);
                    UiThread.Send(() =>
                    {
                        Extensions.Clear();
                        foreach (var e in ext) Extensions.Add(e);
                        StatusMessage = $"{ext.Count} extension(s)";
                    });
                    break;

                case ToolKind.SystemRestore:
                    var points = await _restorePoints.GetRestorePointsAsync(ct).ConfigureAwait(false);
                    UiThread.Send(() =>
                    {
                        RestorePoints.Clear();
                        foreach (var r in points) RestorePoints.Add(r);
                        StatusMessage = points.Count == 0
                            ? "No restore points found. Creating one requires administrator rights."
                            : $"{points.Count} restore point(s)";
                    });
                    break;

                case ToolKind.DiskAnalyzer:
                    var largest = await _diskScanner.GetLargestAsync(DiskPath, 2, 80, progress, ct).ConfigureAwait(false);
                    UiThread.Send(() =>
                    {
                        DiskItems.Clear();
                        foreach (var d in largest) DiskItems.Add(d);
                        StatusMessage = $"Largest items under {DiskPath}";
                    });
                    break;

                case ToolKind.DuplicateFinder:
                    var groups = await _duplicates.FindAsync([DuplicatePath], progress, ct).ConfigureAwait(false);
                    UiThread.Send(() =>
                    {
                        DuplicateGroups.Clear();
                        foreach (var g in groups)
                            DuplicateGroups.Add(new DuplicateGroupViewModel(g));
                        StatusMessage = $"{groups.Count} duplicate group(s)";
                    });
                    break;

                case ToolKind.CloudCleaner:
                    var cloud = await _cloud.AnalyzeAsync(ct).ConfigureAwait(false);
                    UiThread.Send(() =>
                    {
                        CloudItems.Clear();
                        foreach (var c in cloud) CloudItems.Add(c);
                        StatusMessage = $"{cloud.Count} cache location(s) · {FileSizeFormatter.Format(cloud.Sum(x => x.SizeBytes))}";
                    });
                    break;

                case ToolKind.Performance:
                    var procs = await _performance.GetProcessesAsync(ct).ConfigureAwait(false);
                    UiThread.Send(() =>
                    {
                        Processes.Clear();
                        foreach (var p in procs) Processes.Add(p);
                        StatusMessage = $"{procs.Count} process(es)";
                    });
                    break;

                case ToolKind.DriveWiper:
                    UiThread.Send(() =>
                    {
                        ReloadDrives();
                        StatusMessage = "Select a drive, then Wipe free space. Existing files are not deleted.";
                    });
                    break;
            }

            _main.SetSummary(StatusMessage);
        }).ConfigureAwait(true);
    }

    public async Task RunActionAsync()
    {
        if (SelectedTool is null) return;

        switch (SelectedTool.Kind)
        {
            case ToolKind.Startup:
                await ToggleStartupAsync(SelectedStartup is { Enabled: true } ? false : true).ConfigureAwait(true);
                break;
            case ToolKind.Uninstaller:
                await UninstallProgramAsync().ConfigureAwait(true);
                break;
            case ToolKind.BrowserPlugins:
                OpenExtensionFolder();
                break;
            case ToolKind.SystemRestore:
                await CreateRestorePointAsync().ConfigureAwait(true);
                break;
            case ToolKind.DuplicateFinder:
                await DeleteDuplicatesAsync().ConfigureAwait(true);
                break;
            case ToolKind.DriveWiper:
                await WipeFreeSpaceAsync().ConfigureAwait(true);
                break;
            case ToolKind.CloudCleaner:
                await CleanCloudAsync().ConfigureAwait(true);
                break;
            case ToolKind.Performance:
                SuspendProcess();
                break;
            default:
                await RefreshAsync().ConfigureAwait(true);
                break;
        }
    }

    [RelayCommand]
    private async Task EnableStartupAsync() => await ToggleStartupAsync(true).ConfigureAwait(true);

    [RelayCommand]
    private async Task DisableStartupAsync() => await ToggleStartupAsync(false).ConfigureAwait(true);

    private async Task ToggleStartupAsync(bool enabled)
    {
        if (SelectedStartup is null)
        {
            MessageBox.Show("Select a startup item first.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await _startup.SetEnabledAsync(SelectedStartup, enabled).ConfigureAwait(true);
        await RefreshAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task DeleteStartupAsync()
    {
        if (SelectedStartup is null)
        {
            MessageBox.Show("Select a startup item to delete.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show($"Permanently remove “{SelectedStartup.Name}” from startup?",
                AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        await _startup.DeleteAsync(SelectedStartup).ConfigureAwait(true);
        await RefreshAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task UninstallProgramAsync()
    {
        if (SelectedProgram is null)
        {
            MessageBox.Show("Select a program to uninstall.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show($"Uninstall {SelectedProgram.Name}?", AppInfo.ProductName,
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        await _uninstall.UninstallAsync(SelectedProgram).ConfigureAwait(true);
        await RefreshAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void OpenProgramLocation()
    {
        if (SelectedProgram is null) return;
        _uninstall.OpenLocation(SelectedProgram);
    }

    [RelayCommand]
    private void OpenExtensionFolder()
    {
        if (SelectedExtension is null) return;
        _browserPlugins.OpenFolder(SelectedExtension.Path);
    }

    [RelayCommand]
    private async Task DeleteExtensionAsync()
    {
        if (SelectedExtension is null)
        {
            MessageBox.Show("Select an extension to delete.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(
                $"Delete {SelectedExtension.Name} from {SelectedExtension.Browser}?\n\nClose the browser first if the folder is in use.",
                AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        _browserPlugins.Delete(SelectedExtension);
        await RefreshAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task CreateRestorePointAsync()
    {
        if (!_elevation.IsElevated)
        {
            MessageBox.Show("Creating restore points requires administrator rights. Use File → Relaunch as administrator.",
                AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        await _main.RunBusyAsync("Creating restore point...", async (ct, _) =>
        {
            await _restorePoints.CreateAsync($"{AppInfo.ProductName} checkpoint", ct).ConfigureAwait(false);
        }).ConfigureAwait(true);
        await RefreshAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void BrowseDiskPath()
    {
        var path = BrowseFolder(DiskPath);
        if (path is not null)
            DiskPath = path;
    }

    [RelayCommand]
    private void OpenDiskItem()
    {
        var path = SelectedDiskItem?.Path;
        if (string.IsNullOrWhiteSpace(path))
            return;

        var target = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(target) || !Directory.Exists(target))
            return;

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{target}\"",
            UseShellExecute = true
        });
    }

    [RelayCommand]
    private void BrowseDuplicatePath()
    {
        var path = BrowseFolder(DuplicatePath);
        if (path is not null)
            DuplicatePath = path;
    }

    [RelayCommand]
    private async Task DeleteDuplicatesAsync()
    {
        var toDelete = DuplicateGroups.SelectMany(g => g.GetDeletablePaths()).ToList();
        if (toDelete.Count == 0)
        {
            MessageBox.Show("Select duplicate files to delete (the first copy in each group is kept by default).",
                AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show($"Delete {toDelete.Count} duplicate file(s)?", AppInfo.ProductName,
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        await _main.RunBusyAsync("Deleting duplicates...", async (ct, progress) =>
        {
            var freed = await _duplicates.DeleteSelectedAsync(toDelete, ct).ConfigureAwait(false);
            var groups = await _duplicates.FindAsync([DuplicatePath], progress, ct).ConfigureAwait(false);
            UiThread.Send(() =>
            {
                DuplicateGroups.Clear();
                foreach (var g in groups)
                    DuplicateGroups.Add(new DuplicateGroupViewModel(g));
                StatusMessage = $"Freed {FileSizeFormatter.Format(freed)} · {groups.Count} group(s) left";
                _main.SetSummary(StatusMessage);
            });
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task WipeFreeSpaceAsync()
    {
        var drive = SelectedWipeDrive?.Root ?? WipeDrive;
        if (string.IsNullOrWhiteSpace(drive))
        {
            MessageBox.Show("Select a drive.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(
                $"Wipe FREE SPACE on {drive}?\n\nThis overwrites unused disk space. It does not delete your files, but may take a long time.",
                AppInfo.ProductName,
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        if (MessageBox.Show("Confirm again: proceed with free-space wipe?", AppInfo.ProductName,
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        await _main.RunBusyAsync("Wiping free space...", async (ct, progress) =>
        {
            var written = await _wipe.WipeFreeSpaceAsync(drive, progress, ct).ConfigureAwait(false);
            UiThread.Send(() =>
            {
                StatusMessage = $"Wrote {FileSizeFormatter.Format(written)} of wipe data";
                _main.SetSummary(StatusMessage);
            });
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task CleanCloudAsync()
    {
        var selected = CloudItems.Count(c => c.IsSelected);
        if (selected == 0)
        {
            MessageBox.Show("Select one or more cloud cache locations.", AppInfo.ProductName,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await _main.RunBusyAsync("Cleaning cloud caches...", async (ct, _) =>
        {
            var result = await _cloud.CleanAsync(CloudItems, ct).ConfigureAwait(false);
            var cloud = await _cloud.AnalyzeAsync(ct).ConfigureAwait(false);
            UiThread.Send(() =>
            {
                CloudItems.Clear();
                foreach (var c in cloud) CloudItems.Add(c);
                StatusMessage = $"Freed {FileSizeFormatter.Format(result.BytesFreed)}";
                _main.SetSummary(StatusMessage);
            });
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private void SuspendProcess()
    {
        if (SelectedProcess is null)
        {
            MessageBox.Show("Select a process to suspend.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _performance.SuspendProcess(SelectedProcess.ProcessId);
    }

    [RelayCommand]
    private void ResumeSelectedProcess()
    {
        if (SelectedProcess is null) return;
        _performance.ResumeProcess(SelectedProcess.ProcessId);
    }

    private void ApplyProgramFilter()
    {
        Programs.Clear();
        foreach (var p in FilterPrograms(_allPrograms))
            Programs.Add(p);
        StatusMessage = $"{Programs.Count} program(s)";
    }

    private IEnumerable<InstalledProgram> FilterPrograms(IReadOnlyList<InstalledProgram> programs)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
            return programs;
        var q = SearchText.Trim();
        return programs.Where(p =>
            p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            p.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase));
    }

    private void ReloadDrives()
    {
        WipeDrives.Clear();
        foreach (var d in DriveInfo.GetDrives().Where(x => x.IsReady && x.DriveType is DriveType.Fixed or DriveType.Removable))
        {
            var label = string.IsNullOrWhiteSpace(d.VolumeLabel)
                ? $"{d.Name}  ({FileSizeFormatter.Format(d.TotalSize)})"
                : $"{d.Name}  {d.VolumeLabel}  ({FileSizeFormatter.Format(d.TotalSize)})";
            WipeDrives.Add(new DriveOption { Root = d.RootDirectory.FullName, Label = label });
        }

        SelectedWipeDrive = WipeDrives.FirstOrDefault(d =>
                               string.Equals(d.Root, WipeDrive, StringComparison.OrdinalIgnoreCase))
                           ?? WipeDrives.FirstOrDefault();
    }

    private static string? BrowseFolder(string initial)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Select folder",
            InitialDirectory = Directory.Exists(initial) ? initial : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };
        return dlg.ShowDialog() == true ? dlg.FolderName : null;
    }
}

public sealed class DriveOption
{
    public string Root { get; init; } = "";
    public string Label { get; init; } = "";
}

public sealed class ToolNavItem
{
    public ToolKind Kind { get; }
    public string Title { get; }
    public ToolNavItem(ToolKind kind, string title) { Kind = kind; Title = title; }
}

public partial class DuplicateGroupViewModel : ObservableObject
{
    public DuplicateGroup Model { get; }
    public ObservableCollection<DuplicateFileItem> Files { get; } = [];

    public string Hash => Model.Hash;
    public long SizeBytes => Model.SizeBytes;
    public string Header => $"{Files.Count} files · {FileSizeFormatter.Format(SizeBytes)} each";

    public DuplicateGroupViewModel(DuplicateGroup model)
    {
        Model = model;
        var first = true;
        foreach (var path in model.Paths)
        {
            Files.Add(new DuplicateFileItem { Path = path, IsSelected = !first });
            first = false;
        }
    }

    public IEnumerable<string> GetDeletablePaths() =>
        Files.Where(f => f.IsSelected).Select(f => f.Path);
}

public partial class DuplicateFileItem : ObservableObject
{
    public string Path { get; set; } = "";
    [ObservableProperty] private bool _isSelected;
}
