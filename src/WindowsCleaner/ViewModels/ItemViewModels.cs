using CommunityToolkit.Mvvm.ComponentModel;
using WindowsCleaner.Models;

namespace WindowsCleaner.ViewModels;

public partial class NavItemViewModel : ObservableObject
{
    public AppModule Module { get; }
    public string Title { get; }
    public string Glyph { get; }

    [ObservableProperty] private bool _isSelected;

    public NavItemViewModel(AppModule module, string title, string glyph)
    {
        Module = module;
        Title = title;
        Glyph = glyph;
    }
}

public partial class CleanItemViewModel : ObservableObject
{
    public CleanItem Model { get; }

    public CleanItemViewModel(CleanItem model)
    {
        Model = model;
        _isSelected = model.IsSelected;
    }

    public string Name => Model.Name;
    public string Category => Model.Category;
    public string Description => Model.Description;
    public string Path => Model.Path;
    public long SizeBytes => Model.SizeBytes;

    [ObservableProperty] private bool _isSelected;

    partial void OnIsSelectedChanged(bool value) => Model.IsSelected = value;
}

public partial class RegistryIssueViewModel : ObservableObject
{
    public RegistryIssue Model { get; }

    public RegistryIssueViewModel(RegistryIssue model)
    {
        Model = model;
        _isSelected = model.IsSelected;
    }

    public string Category => Model.Category;
    public string Description => Model.Description;
    public string Location => string.IsNullOrEmpty(Model.ValueName)
        ? $"{Model.Hive}\\{Model.KeyPath}"
        : $"{Model.Hive}\\{Model.KeyPath} [{Model.ValueName}]";

    [ObservableProperty] private bool _isSelected;

    partial void OnIsSelectedChanged(bool value) => Model.IsSelected = value;
}

public partial class HealthItemViewModel : ObservableObject
{
    public HealthCheckItem Model { get; }

    public HealthItemViewModel(HealthCheckItem model)
    {
        Model = model;
        _isSelected = model.IsSelected;
    }

    public string Title => Model.Title;
    public string Detail => Model.Detail;
    public long SizeBytes => Model.SizeBytes;
    public string Severity => Model.Severity.ToString();

    [ObservableProperty] private bool _isSelected;

    partial void OnIsSelectedChanged(bool value) => Model.IsSelected = value;
}
