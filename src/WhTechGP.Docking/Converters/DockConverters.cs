using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using MaterialDesignThemes.Wpf;

namespace WhTechGP.Docking.Converters;

/// <summary>
/// 图标名称（MaterialDesign PackIconKind 字符串）→ 枚举转换器。
/// </summary>
public class StringToPackIconKindConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is PackIconKind kind) return kind;
        if (value is string text && !string.IsNullOrWhiteSpace(text))
        {
            if (Enum.TryParse(text, true, out PackIconKind parsed))
                return parsed;
        }

        return null;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value?.ToString();
}

/// <summary>
/// 活动文档转换器：AvalonDock 的 ActiveContent 只接受面板类型，其它值原样忽略。
/// </summary>
public class ActiveDocumentConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is ViewModels.PaneViewModel ? value : Binding.DoNothing;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is ViewModels.PaneViewModel ? value : Binding.DoNothing;
}

/// <summary>
/// 对象为 null 时隐藏。
/// </summary>
public class NullToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value is not null;
        if (Invert) visible = !visible;
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}

/// <summary>
/// 布尔值 → 可见性（支持 Invert）。
/// </summary>
public class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value is true;
        if (Invert) visible = !visible;
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Visibility.Visible;
}
