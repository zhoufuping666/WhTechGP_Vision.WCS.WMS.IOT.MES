using System.Globalization;
using System.Windows.Data;
using MaterialDesignThemes.Wpf;

namespace WhTechGP.Presentation.Converters;

/// <summary>
/// 将字符串转换为 MaterialDesign PackIconKind。
/// </summary>
public class StringToPackIconKindConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string s && !string.IsNullOrWhiteSpace(s))
        {
            if (Enum.TryParse<PackIconKind>(s, ignoreCase: true, out var kind))
                return kind;
        }
        return PackIconKind.CircleOutline;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value?.ToString() ?? string.Empty;
    }
}
