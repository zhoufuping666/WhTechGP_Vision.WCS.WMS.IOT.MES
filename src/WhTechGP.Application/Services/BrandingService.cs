using System.Globalization;
using System.Windows.Media;
using Microsoft.Extensions.Configuration;

namespace WhTechGP.Application.Services;

/// <summary>
/// 品牌服务：把 Logo 图标、产品名、品牌渐变色从 XAML 硬编码抽到配置。
/// <para>
/// 作为开源底座，二次开发者交付客户时第一件事就是换 Logo 与产品名。
/// 有了这层抽象，"换皮"从「改 XAML 重新编译」变成「改 appsettings.json 的 Branding 节」。
/// </para>
/// <para>
/// <see cref="ProductName"/> 留空时回退到多语言资源键 AppTitle，保留平台自带的中英双语；
/// 一旦填入固定值，则所有语言统一显示该名称（适合交付给具体客户）。
/// </para>
/// </summary>
public interface IBrandingService
{
    /// <summary>产品名。null / 空白表示使用本地化的 AppTitle。</summary>
    string? ProductName { get; }

    /// <summary>公司名称（授权、关于、视觉持久化模型共用）。</summary>
    string CompanyName { get; }

    /// <summary>Logo 图标的 PackIconKind 名称（大小写不敏感）。</summary>
    string LogoIconKind { get; }

    /// <summary>Logo 渐变起始色。</summary>
    Color LogoStartColor { get; }

    /// <summary>Logo 渐变结束色。</summary>
    Color LogoEndColor { get; }

    /// <summary>构造一枚品牌渐变画刷。每次返回新实例，避免跨窗口共享被冻结的 Brush。</summary>
    Brush CreateLogoBrush();
}

public sealed class BrandingService : IBrandingService
{
    private const string DefaultIcon = "ViewDashboard";
    private static readonly Color DefaultStart = Color.FromRgb(0xFF, 0xB0, 0x3A);
    private static readonly Color DefaultEnd = Color.FromRgb(0xF9, 0x73, 0x16);

    private readonly IConfiguration _configuration;

    public BrandingService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>公司名称（可由客户在 appsettings.json 的 Branding:CompanyName 定制）。</summary>
    public string CompanyName
    {
        get
        {
            var value = _configuration["Branding:CompanyName"];
            return string.IsNullOrWhiteSpace(value) ? BrandingDefaults.FallbackCompanyName : value!;
        }
    }

    public string? ProductName
    {
        get
        {
            var value = _configuration["Branding:ProductName"];
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
    }

    public string LogoIconKind
    {
        get
        {
            var value = _configuration["Branding:LogoIconKind"];
            return string.IsNullOrWhiteSpace(value) ? DefaultIcon : value!;
        }
    }

    public Color LogoStartColor => ParseColor(_configuration["Branding:LogoStartColor"]) ?? DefaultStart;

    public Color LogoEndColor => ParseColor(_configuration["Branding:LogoEndColor"]) ?? DefaultEnd;

    public Brush CreateLogoBrush() => new LinearGradientBrush(
        LogoStartColor, LogoEndColor,
        new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));

    private static Color? ParseColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        try
        {
            return (Color)ColorConverter.ConvertFromString(hex!);
        }
        catch
        {
            return null;
        }
    }
}
