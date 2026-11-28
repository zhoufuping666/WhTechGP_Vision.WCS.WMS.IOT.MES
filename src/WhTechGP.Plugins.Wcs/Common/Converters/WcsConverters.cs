using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WhTechGP.Plugins.Wcs.Common.Converters;

/// <summary>
/// 百分比（0~100）→ 像素宽度。
/// <para>
/// 用于首页「7 日内任务类型统计」的横向柱状条：柱子容器宽度固定，
/// 柱长按该类型占最大值的百分比换算。
/// </para>
/// </summary>
public sealed class PercentWidthConverter : IValueConverter
{
    /// <summary>柱状条所在区域的最大宽度（与 XAML 里列的星号宽度搭配使用）。</summary>
    public double MaxWidth { get; set; } = 420;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var ratio = value switch
        {
            double d => d,
            decimal m => (double)m,
            int i => i,
            long l => l,
            string s when double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => 0d,
        };

        if (parameter is string text && double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var max))
            return Math.Max(2, Math.Min(max, ratio / 100.0 * max));

        return Math.Max(2, Math.Min(MaxWidth, ratio / 100.0 * MaxWidth));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// 计数为 0 → Visible（用于「暂无数据」占位文案）。
/// <para>
/// 为什么不用 BoolToVisibility：集合的 Count 是整数，直接比 0 更直观，
/// 省掉在 ViewModel 里再维护一个 IsEmpty 布尔属性的样板代码。
/// </para>
/// </summary>
public sealed class ZeroToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var count = value switch
        {
            int i => i,
            long l => l,
            _ => -1,
        };

        return count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// 布尔 → 颜色画刷（在线绿 / 离线红）。
/// 相比在 XAML 里写 DataTrigger 设置 Fill，这种方式可以直接用于绑定 Style。
/// </summary>
public sealed class OnlineBrushConverter : IValueConverter
{
    private static readonly System.Windows.Media.Brush Online = new System.Windows.Media.SolidColorBrush(
        System.Windows.Media.Color.FromRgb(0x43, 0xA0, 0x47));

    private static readonly System.Windows.Media.Brush Offline = new System.Windows.Media.SolidColorBrush(
        System.Windows.Media.Color.FromRgb(0xE5, 0x39, 0x35));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? Online : Offline;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>数值 &gt; 0 → Visible（例如「有任务时显示取消按钮」）。</summary>
public sealed class PositiveToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var number = value switch
        {
            int i => i,
            long l => l,
            double d => d,
            decimal m => (double)m,
            _ => 0d,
        };

        return number > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>bool → Visibility（true 可见）。</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>bool 取反后 → Visibility（true 隐藏）。用于「同一格里二选一」的控件切换。</summary>
public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>null → Visible。用于下拉框的占位提示（未选中时显示「请选择」）。</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is null ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// 分页器的页码项：-1 是省略号占位，要隐藏按钮、显示「···」；
/// 其余是真实页码，要显示按钮、隐藏省略号。
/// <para>
/// 用 <c>ConverterParameter="ellipsis"</c> 复用同一个转换器，少写一个类。
/// </para>
/// </summary>
public sealed class PageNumberVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isEllipsis = value is int number && number < 0;
        var wantEllipsis = string.Equals(parameter as string, "ellipsis", StringComparison.OrdinalIgnoreCase);

        return isEllipsis == wantEllipsis ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// 两值相等 → true。多值绑定用：<c>[页码, 当前页]</c>，相等即当前页，
/// 由 DataTrigger 换成主色实心的页码样式。
/// </summary>
public sealed class EqualityConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
        => values.Length == 2 && Equals(values[0], values[1]);

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
