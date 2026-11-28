using WhTechGP.Plugins.Wcs.Common.Views;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// WCS 插件的通用 DI 注册。
/// <para>
/// 每个 WCS 插件在自己的 <c>ConfigureServices</c> 里调用 <see cref="AddWcsCommon"/>，
/// 保证「共享服务 + 通用弹窗」的注册方式完全一致，不会因为某个插件漏注册
/// 而在运行时报「无法解析 IWcsLookupService」这类只在打开某个弹窗时才暴露的错误。
/// </para>
/// <para>
/// 注意：<c>IWcsLookupService</c> 用 Transient 而不是 Singleton——它内部持有仓储，
/// 而仓储持有 <see cref="WhTechGP.Infrastructure.Data.IUnitOfWork"/>（按请求/操作释放），
/// 注册成单例会让工作单元的生命周期被无限拉长。
/// </para>
/// </summary>
public static class WcsServiceCollectionExtensions
{
    public static IServiceCollection AddWcsCommon(this IServiceCollection services)
    {
        services.AddTransient<IWcsLookupService, WcsLookupService>();

        services.AddTransient<WcsEditWindow>();
        services.AddTransient<WcsDetailWindow>();

        return services;
    }
}
