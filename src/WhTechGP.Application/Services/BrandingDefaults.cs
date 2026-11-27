using System;
using Microsoft.Extensions.Configuration;

namespace WhTechGP.Application.Services;

/// <summary>
/// 无 DI 场景下（静态单例、插件持久化模型、构造函数早于服务容器）的品牌默认值。
/// <para>
/// 有服务容器时优先注入 <see cref="IBrandingService"/>；这里只提供「新建对象时的初始值」，
/// 保证换品牌只改 appsettings.json 的 Branding 节，不再出现旧公司名写死在代码里。
/// </para>
/// </summary>
public static class BrandingDefaults
{
    public const string FallbackCompanyName = "WhTech";

    private static string _companyName = FallbackCompanyName;
    private static string _productName = "WhTechGP上位机开发平台";

    public static string CompanyName => _companyName;
    public static string ProductName => _productName;

    public static void Configure(IConfiguration? configuration)
    {
        if (configuration is null) return;
        _companyName = Read(configuration["Branding:CompanyName"], FallbackCompanyName);
        _productName = Read(configuration["Branding:ProductName"], _productName);
    }

    private static string Read(string? value, string fallback)
        => string.IsNullOrWhiteSpace(value) ? fallback : value!;

    public static void Reset()
    {
        _companyName = FallbackCompanyName;
        _productName = "WhTechGP上位机开发平台";
    }
}
