using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace WhTechGP.Plugins.Wcs.Common.Views;

/// <summary>
/// 长文本 ⇄ 等宽字体。
/// <para>
/// 详情弹窗里的「请求参数 / 返回值 / 备注数据」是 JSON 报文，用等宽字体才看得清嵌套结构；
/// 普通字段（编码、名称）用界面默认字体即可。
/// </para>
/// </summary>
public sealed class LongTextFontConverter : IValueConverter
{
    private static readonly FontFamily Monospace = new("Consolas, Cascadia Mono, Courier New");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? Monospace : DependencyProperty.UnsetValue;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>长文本的显示高度（0 = 不限制）。</summary>
public sealed class LongTextHeightConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? 220d : double.PositiveInfinity;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
