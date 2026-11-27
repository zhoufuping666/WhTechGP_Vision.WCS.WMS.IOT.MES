using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace WhTechGP.Application.Models;

/// <summary>
/// 界面主题定义（类似 Visual Studio 的多种配色风格）。
/// <para>
/// 实现 <see cref="ObservableObject"/>：主题名会随语言切换被 ThemeService 改写，
/// 需要通知界面刷新，否则下拉框里始终显示启动时的语言。
/// </para>
/// </summary>
public partial class ThemeDefinition : ObservableObject
{
    [ObservableProperty] private string _key = string.Empty;

    /// <summary>
    /// 显示名。设置了 <see cref="NameKey"/> 时由 ThemeService 按当前语言改写，
    /// 否则就是固定文本（插件自定义主题可以不提供资源键）。
    /// </summary>
    [ObservableProperty] private string _name = string.Empty;

    [ObservableProperty] private string _nameEn = string.Empty;

    /// <summary>显示名的本地化资源键（如 <c>Theme.Name.LightBlue</c>）。</summary>
    [ObservableProperty] private string? _nameKey;

    [ObservableProperty] private bool _isDark;

    /// <summary>主题基础色。</summary>
    [ObservableProperty] private Color _primaryColor;

    /// <summary>主题次要色。</summary>
    [ObservableProperty] private Color _secondaryColor;

    /// <summary>
    /// 自定义背景色。设置后由 ThemeService 覆写 MaterialDesign 的背景画刷资源键；
    /// 未设置（null）时沿用 BaseTheme 自带的默认背景。
    /// </summary>
    [ObservableProperty] private Color? _backgroundColor;

    /// <summary>
    /// 主题前景基色（正文文字色）。设置后 ThemeService 由它推导四级文字
    /// （主 / 常规 / 次要 / 占位）与导航文字，主题的「背景 + 前景 + 强调色」
    /// 三件套才对得上配色方案；未设置（null）时按深/浅盘取默认值。
    /// </summary>
    [ObservableProperty] private Color? _foregroundColor;

    /// <summary>
    /// 导航面是否用强调色铺满（「蓝栏 + 白底」这类经典后台外观）。
    /// <para>
    /// 配色方案文档的 10 套走的是「中性底 + 一点强调色」的导航面，所以默认 false；
    /// 打开后顶栏 / 左侧导轨直接用强调色做渐变、导航文字转白，
    /// 与「白底内容区」拼成现场最熟悉的蓝栏白底。
    /// </para>
    /// </summary>
    [ObservableProperty] private bool _accentNav;
}
