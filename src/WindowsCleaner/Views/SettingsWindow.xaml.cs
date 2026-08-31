using System.Windows;
using WindowsCleaner.Helpers;
using WindowsCleaner.ViewModels;

namespace WindowsCleaner.Views;

public partial class SettingsWindow : Window
{
    private readonly OptionsViewModel _viewModel;

    public SettingsWindow(OptionsViewModel viewModel)
    {
        InitializeComponent();
        AppIcon.ApplyTo(this);
        _viewModel = viewModel;
        DataContext = viewModel;
        SourceInitialized += (_, _) =>
            WindowChromeHelper.ApplyTheme(this, ThemeManager.IsDarkEffective);
        ThemeManager.RefreshWindow(this);
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Save();
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RevertThemePreview();
        DialogResult = false;
        Close();
    }
}
