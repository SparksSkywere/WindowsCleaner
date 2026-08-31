using System.Windows;
using WindowsCleaner.Helpers;
using WindowsCleaner.Models;
using WindowsCleaner.ViewModels;
using WindowsCleaner.Views;

namespace WindowsCleaner;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        Title = AppInfo.ProductName;
        AppIcon.ApplyTo(this);
        DataContext = viewModel;
        _viewModel = viewModel;

        SourceInitialized += (_, _) =>
            WindowChromeHelper.ApplyTheme(this, ThemeManager.IsDarkEffective);

        Loaded += (_, _) =>
        {
            ThemeManager.RefreshWindow(this);
            if (viewModel.LoadedCommand.CanExecute(null))
                viewModel.LoadedCommand.Execute(null);
        };
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void About_Click(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow { Owner = this };
        about.ShowDialog();
    }

    private void NavHealth_Click(object sender, RoutedEventArgs e) =>
        SelectModule(AppModule.HealthCheck);

    private void NavCustom_Click(object sender, RoutedEventArgs e) =>
        SelectModule(AppModule.CustomClean);

    private void NavRegistry_Click(object sender, RoutedEventArgs e) =>
        SelectModule(AppModule.Registry);

    private void NavTools_Click(object sender, RoutedEventArgs e) =>
        SelectModule(AppModule.Tools);

    private void Options_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Options.LoadFromConfig();
        var window = new SettingsWindow(_viewModel.Options) { Owner = this };
        window.ShowDialog();
    }

    private void SelectModule(AppModule module)
    {
        var nav = _viewModel.NavItems.FirstOrDefault(n => n.Module == module);
        if (nav is not null)
            _viewModel.SelectedNav = nav;
    }
}
