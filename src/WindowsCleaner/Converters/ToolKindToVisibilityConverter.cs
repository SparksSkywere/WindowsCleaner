using System.Globalization;
using System.Windows;
using System.Windows.Data;
using WindowsCleaner.Models;

namespace WindowsCleaner.Converters;

public sealed class ToolKindToVisibilityConverter : IValueConverter
{
    public ToolKind Kind { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is ToolKind kind)
            return kind == Kind ? Visibility.Visible : Visibility.Collapsed;

        // Also accept ToolNavItem via SelectedTool.Kind path — value should already be ToolKind
        return Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
