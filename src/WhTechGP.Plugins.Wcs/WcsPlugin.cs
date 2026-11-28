using WhTechGP.Application.Plugins;
using WhTechGP.Plugins.Wcs.Common;
using WhTechGP.Plugins.Wcs.ViewModels;
using WhTechGP.Plugins.Wcs.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Plugins.Wcs;

/// <summary>
/// WCS 智能仓储管控插件（唯一插件入口）。
/// <para>
/// 本类由原 8 个 WCS 插件合并而来（<c>WcsDashboardPlugin</c> / <c>WcsWarehousePlugin</c> /
/// <c>WcsBasicPlugin</c> / <c>WcsTaskTemplatePlugin</c> / <c>WcsTaskMonitorPlugin</c> /
/// <c>WcsCarAgvPlugin</c> / <c>WcsDevicePlugin</c> / <c>WcsSystemAdminPlugin</c>）。
/// </para>
/// <para>
/// 为什么必须合成一个类：<c>PluginManager.ProbePlugin</c> 对每个程序集只取
/// <c>pluginTypes[0]</c>（一个 dll 只对应一个插件），若把 8 个 IPlugin 实现原样留在
/// 同一个程序集里，其余 7 个的 <c>ConfigureServices</c> 永远不会被调用——页面能显示、
/// 点开就报「无法解析 XxxViewModel」。因此这里把 8 份注册表汇总到一处。
/// </para>
/// <para>
/// 菜单与权限一律未动：菜单仍由 <c>DbInitializer</c> 的 WCS 种子落库，
/// 本类只负责 DI 注册与生命周期日志。
/// </para>
/// </summary>
[Plugin(
    Id = "WhTechGP.Plugins.Wcs",
    Name = "WCS 智能仓储管控",
    Version = "1.0.0",
    Description = "提供仓库/库区/巷道/库位/站台基础设置、基础主数据、任务模板与监控、四向车AGV、设备通讯与系统管理。",
    Author = "WhTech",
    Icon = "Warehouse",
    LoadOrder = 100)]
public class WcsPlugin : IPlugin, IMenuContributor
{
    public string Id => "WhTechGP.Plugins.Wcs";
    public string Name => "WCS 智能仓储管控";
    public string Version => "1.0.0";
    public string Description => "提供仓库/库区/巷道/库位/站台基础设置、基础主数据、任务模板与监控、四向车AGV、设备通讯与系统管理。";
    public string Author => "WhTech";
    public string? Icon => "Warehouse";
    public int LoadOrder => 100;

    public void ConfigureServices(IServiceCollection services)
    {
        // 框架基类注册（原 8 个插件各自调用一次，合并后调用一次即可）
        services.AddWcsCommon();

        // ---------- 首页与监控（原 WhTechGP.Plugins.Wcs.Dashboard）----------
        services.AddTransient<WcsHomeViewModel>();
        services.AddTransient<WcsHomeView>();
        services.AddTransient<StationMonitorViewModel>();
        services.AddTransient<StationMonitorView>();
        services.AddTransient<LocationMapViewModel>();
        services.AddTransient<LocationMapView>();

        // ---------- 仓库设置（原 WhTechGP.Plugins.Wcs.Warehouse）----------
        services.AddTransient<WarehouseInfoViewModel>();
        services.AddTransient<WarehouseInfoView>();
        services.AddTransient<FloorViewModel>();
        services.AddTransient<FloorView>();
        services.AddTransient<ZoneViewModel>();
        services.AddTransient<ZoneView>();
        services.AddTransient<AisleViewModel>();
        services.AddTransient<AisleView>();
        services.AddTransient<LocationViewModel>();
        services.AddTransient<LocationView>();
        services.AddTransient<StationViewModel>();
        services.AddTransient<StationView>();

        // 弹窗：库位日志、批量新增库位
        services.AddTransient<LocationLogDialogViewModel>();
        services.AddTransient<LocationLogDialog>();
        services.AddTransient<BatchLocationViewModel>();
        services.AddTransient<BatchLocationDialog>();

        // ---------- 基础信息（原 WhTechGP.Plugins.Wcs.Basic）----------
        services.AddTransient<PalletViewModel>();
        services.AddTransient<PalletView>();
        services.AddTransient<PalletTypeViewModel>();
        services.AddTransient<PalletTypeView>();
        services.AddTransient<ScannerViewModel>();
        services.AddTransient<ScannerView>();
        services.AddTransient<CallBoxViewModel>();
        services.AddTransient<CallBoxView>();
        services.AddTransient<MaterialViewModel>();
        services.AddTransient<MaterialView>();
        services.AddTransient<MaterialTypeViewModel>();
        services.AddTransient<MaterialTypeView>();
        services.AddTransient<StrategyViewModel>();
        services.AddTransient<StrategyView>();
        services.AddTransient<AlarmCodeViewModel>();
        services.AddTransient<AlarmCodeView>();

        // ---------- 任务模板（原 WhTechGP.Plugins.Wcs.TaskTemplate）----------
        services.AddTransient<TaskTypeViewModel>();
        services.AddTransient<TaskTypeView>();
        services.AddTransient<ExecutorViewModel>();
        services.AddTransient<ExecutorView>();

        // ---------- 任务监控（原 WhTechGP.Plugins.Wcs.TaskMonitor）----------
        services.AddTransient<LocationLogViewModel>();
        services.AddTransient<LocationLogView>();
        services.AddTransient<StationLogViewModel>();
        services.AddTransient<StationLogView>();
        services.AddTransient<PalletRecordViewModel>();
        services.AddTransient<PalletRecordView>();
        services.AddTransient<WcsTaskViewModel>();
        services.AddTransient<WcsTaskView>();
        services.AddTransient<DeviceReturnViewModel>();
        services.AddTransient<DeviceReturnView>();
        services.AddTransient<HistoryTaskViewModel>();
        services.AddTransient<HistoryTaskView>();
        services.AddTransient<InterfaceRecordViewModel>();
        services.AddTransient<InterfaceRecordView>();

        // ---------- 四向车 / AGV（原 WhTechGP.Plugins.Wcs.CarAgv）----------
        services.AddTransient<CarModelViewModel>();
        services.AddTransient<CarModelView>();
        services.AddTransient<HoistViewModel>();
        services.AddTransient<HoistView>();
        services.AddTransient<RcsCarHandleViewModel>();
        services.AddTransient<RcsCarHandleView>();
        services.AddTransient<CarViewModel>();
        services.AddTransient<CarView>();
        services.AddTransient<ChargerViewModel>();
        services.AddTransient<ChargerView>();

        // 「修改位置」弹窗
        services.AddTransient<CarPositionViewModel>();
        services.AddTransient<CarPositionDialog>();

        // ---------- 设备管理（原 WhTechGP.Plugins.Wcs.Device）----------
        services.AddTransient<DeviceSettingViewModel>();
        services.AddTransient<DeviceSettingView>();
        services.AddTransient<DevicePropertyViewModel>();
        services.AddTransient<DevicePropertyView>();

        // ---------- 系统管理（原 WhTechGP.Plugins.Wcs.SystemAdmin）----------
        // 用户 / 角色 / 菜单三页仍由宿主既有模块提供，此处不重复实现
        services.AddTransient<DepartmentViewModel>();
        services.AddTransient<DepartmentView>();
        services.AddTransient<PostViewModel>();
        services.AddTransient<PostView>();
        services.AddTransient<DictViewModel>();
        services.AddTransient<DictView>();
        services.AddTransient<ParamViewModel>();
        services.AddTransient<ParamView>();
        services.AddTransient<NoticeViewModel>();
        services.AddTransient<NoticeView>();
        services.AddTransient<OperLogViewModel>();
        services.AddTransient<OperLogView>();
        services.AddTransient<LoginLogViewModel>();
        services.AddTransient<LoginLogView>();

        services.AddSingleton<IMenuContributor>(this);
    }

    public IEnumerable<MenuDefinition> GetMenus()
    {
        // 菜单由 DbInitializer 的 WCS 种子统一建立（保证菜单 Id 与 admin 角色授权一起落库），
        // 这里不再重复贡献，避免出现两套并列的入口。
        yield break;
    }

    public Task InitializeAsync(IPluginContext context)
    {
        context.Logger.LogInformation("WCS 智能仓储管控插件已初始化。");
        return Task.CompletedTask;
    }

    public Task ShutdownAsync() => Task.CompletedTask;
}
