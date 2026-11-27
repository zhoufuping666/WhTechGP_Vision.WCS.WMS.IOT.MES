using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WhTechGP.Presentation.Converters;

/// <summary>
/// 非空字符串转 Visible（空字符串 -> Collapsed）。
/// </summary>
public class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
