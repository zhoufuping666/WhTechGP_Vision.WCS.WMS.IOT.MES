using WhTechGP.Application.Plugins;
using WhTechGP.Application.Services;
using WhTechGP.Application.ViewModels;
using WhTechGP.Core;
using WhTechGP.Core.Id;
using WhTechGP.Core.Identity;
using WhTechGP.Core.Messaging;
using WhTechGP.Core.Resilience;
using WhTechGP.Core.Simulation;
using WhTechGP.Core.Timing;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application;

public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// 注册应用服务层：内核服务、平台服务、业务服务与 ViewModel。
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // ---- 平台内核（WhTechGP.Core） ----
        services.AddSingleton<IEventBus>(sp =>
        {
            var bus = new EventBus();
            var logger = sp.GetService<ILoggerFactory>()?.CreateLogger("EventBus");

            // 订阅者异常统一记录，避免静默失败
            bus.OnError((ex, message) => logger?.LogError(ex, "事件总线处理异常：{MessageType}", message?.GetType().Name));
            return bus;
        });
        services.AddSingleton<IMemoryCacheService, MemoryCacheService>();
        services.AddSingleton<IClock>(SystemClock.Instance);
        services.AddSingleton(new SnowflakeIdGenerator(1));
        services.AddSingleton(RetryPolicy.ForNetwork);

        // ---- 本地偏好（主题/语言/字号，登录前即可用） ----
        services.AddSingleton<IPreferenceService>(sp =>
            sp.GetRequiredService<ILoggerFactory>() is { } lf
                ? new PreferenceService(lf.CreateLogger<PreferenceService>())
                : new PreferenceService());

        // ---- 业务服务（单例：跨窗口共享状态） ----
        services.AddSingleton<IAuthService, AuthService>();
        // 品牌配置：Logo / 产品名 / 品牌渐变色走 appsettings.json 的 Branding 节，
        // 二次开发者换皮不必改 XAML 重新编译。
        services.AddSingleton<IBrandingService, BrandingService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<ILanguageService, LanguageService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IMenuService, MenuService>();
        // 插件菜单动作注册表：插件菜单项可以是「执行动作」而非「打开页面」（action: 前缀约定）
        services.AddSingleton<IMenuActionRegistry, MenuActionRegistry>();
        services.AddSingleton<ILogService, LogService>();
        services.AddSingleton<IUserManagementService, UserManagementService>();
        services.AddSingleton<IRoleService, RoleService>();
        services.AddSingleton<IBackupService, BackupService>();

        // ---- 平台服务 ----
        services.AddSingleton<IPermissionService, PermissionService>();
        services.AddSingleton<IPermissionCatalog, PermissionCatalog>();
        services.AddSingleton<ICurrentUserContext, CurrentUserContext>();
        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<IAlarmService, AlarmService>();
        services.AddSingleton<ISettingService, SettingService>();
        services.AddSingleton<IAuditService, AuditService>();
        // 全局仿真：平台唯一状态源；真实设备在连接入口主动拒绝，切换写审计
        services.AddSingleton<ISimulationService, SimulationService>();
        services.AddSingleton<ISequenceService, SequenceService>();
        services.AddScoped<ISequenceStore, SequenceStore>();
        services.AddSingleton<IHealthCheckService, HealthCheckService>();
        services.AddSingleton<IJobScheduler, BackgroundJobScheduler>();

        // ---- 会话上下文 ----
        // 独立单例：登录态是全局共享状态，AuthService / CurrentUserContext 都注入它，
        // 避免 Session 挂在 AuthService 上导致 DI 循环。
        services.AddSingleton<Models.SessionContext>();

        // ---- 数据初始化 ----
        services.AddScoped<IDbInitializer, DbInitializer>();

        // ---- 工作区（AvalonDock 停靠框架） ----
        services.AddSingleton<IWorkspaceService, WorkspaceService>();

        // ---- 宿主生命周期（后台任务/插件/看门狗的统一编排入口） ----
        services.AddSingleton<IAppHost, AppHost>();

        // ---- ViewModel ----
        services.AddTransient<LoginViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddTransient<HomeViewModel>();
        services.AddTransient<AboutViewModel>();
        services.AddTransient<LogViewerViewModel>();
        services.AddTransient<BackupViewModel>();
        services.AddTransient<RoleManagementViewModel>();
        services.AddTransient<PluginManagerViewModel>();
        services.AddTransient<SystemMonitorViewModel>();

        return services;
    }

    /// <summary>
    /// 注册插件管理器并加载插件。需在 BuildServiceProvider 前调用；
    /// 容器构建完成后调用 <see cref="IPluginManager.InitializeAsync"/> 驱动插件生命周期。
    /// </summary>
    public static IServiceCollection AddPlugins(
        this IServiceCollection services,
        string pluginDirectory,
        ILoggerFactory? loggerFactory = null)
    {
        var manager = new PluginManager(services, pluginDirectory, loggerFactory);
        manager.LoadPlugins();

        services.AddSingleton<IPluginManager>(manager);
        services.AddSingleton(manager);
        services.AddSingleton<IEnumerable<PluginDescriptor>>(sp => manager.Plugins);

        return services;
    }
}
