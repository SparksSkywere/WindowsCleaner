using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using WindowsCleaner.Cli;
using WindowsCleaner.Helpers;
using WindowsCleaner.Services;
using WindowsCleaner.Services.Tools;
using WindowsCleaner.ViewModels;

namespace WindowsCleaner;

public partial class App : Application
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AllocConsole();

    private const int AttachParentProcess = -1;
    private static int _uiErrorCount;
    private LogService? _log;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                _log?.Error("Fatal: " + ex.Message);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _log?.Error("Background task: " + args.Exception.GetBaseException().Message);
            args.SetObserved();
        };

        var config = new ConfigService();
        ThemeManager.Apply(config.Config.General.Theme);
        _log = new LogService();
        var elevation = new ElevationService(_log);
        var backup = new BackupService(config, _log);
        var cleaner = new CleanerService(config, _log);
        var health = new HealthCheckService(cleaner, _log);
        var registry = new RegistryCleanerService(_log, backup, elevation);
        var scheduler = new SchedulerService(_log);
        var startup = new StartupService(_log);
        var uninstall = new UninstallService(_log);
        var browserPlugins = new BrowserPluginService(_log);
        var restorePoints = new RestorePointService(_log, elevation);
        var diskScanner = new DiskScannerService(_log);
        var duplicates = new DuplicateFinderService(_log);
        var wipe = new WipeService(_log);
        var cloud = new CloudCleanerService(_log);
        var performance = new PerformanceService(_log);

        if (CliHost.ShouldRunCli(e.Args))
        {
            EnsureConsole();
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var code = await CliHost.RunAsync(e.Args, cleaner, scheduler, _log).ConfigureAwait(true);
            Shutdown(code);
            return;
        }

        var mainVm = new MainViewModel(
            cleaner, health, registry, scheduler, config, _log, elevation,
            startup, uninstall, browserPlugins, restorePoints, diskScanner,
            duplicates, wipe, cloud, performance);

        var window = new MainWindow(mainVm);
        MainWindow = window;
        window.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs args)
    {
        var message = args.Exception.GetBaseException().Message;
        _log?.Error("UI: " + message);

        if (Interlocked.Increment(ref _uiErrorCount) <= 1)
        {
            MessageBox.Show(
                message + "\n\nFurther errors will be written to the activity log only.",
                AppInfo.ProductName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        args.Handled = true;
    }

    private static void EnsureConsole()
    {
        if (!AttachConsole(AttachParentProcess))
            AllocConsole();

        Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
        Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
        Console.SetIn(new StreamReader(Console.OpenStandardInput()));
    }
}
