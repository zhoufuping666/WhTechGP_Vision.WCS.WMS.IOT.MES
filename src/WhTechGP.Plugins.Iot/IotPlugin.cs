using WhTechGP.Application.Plugins;
using WhTechGP.Plugins.Wcs.Common;
using WhTechGP.Plugins.Iot.ViewModels;
using WhTechGP.Plugins.Iot.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Plugins.Iot;

/// <summary>IoT 物联网插件：首页、设备接入、规则引擎、运维管理。</summary>
[Plugin(
    Id = "WhTechGP.Plugins.Iot",
    Name = "IoT 物联网",
    Version = "1.0.0",
    Description = "提供 IoT 物联网的设备接入、规则引擎与运维管理。",
    Author = "WhTech",
    Icon = "AccessPointNetwork",
    LoadOrder = 400)]
public class IotPlugin : IPlugin, IMenuContributor
{
    public string Id => "WhTechGP.Plugins.Iot";
    public string Name => "IoT 物联网";
    public string Version => "1.0.0";
    public string Description => "提供 IoT 物联网的设备接入、规则引擎与运维管理。";
    public string Author => "WhTech";
    public string? Icon => "AccessPointNetwork";
    public int LoadOrder => 400;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddWcsCommon();

        services.AddTransient<IotHomeViewModel>();
        services.AddTransient<IotHomeView>();
        services.AddTransient<IotDataBridgeViewModel>();
        services.AddTransient<IotDataBridgeView>();
        services.AddTransient<IotDeviceGroupViewModel>();
        services.AddTransient<IotDeviceGroupView>();
        services.AddTransient<IotDeviceViewModel>();
        services.AddTransient<IotDeviceView>();
        services.AddTransient<IotPluginConfigViewModel>();
        services.AddTransient<IotPluginConfigView>();
        services.AddTransient<IotProductCategoryViewModel>();
        services.AddTransient<IotProductCategoryView>();
        services.AddTransient<IotProductViewModel>();
        services.AddTransient<IotProductView>();
        services.AddTransient<IotSceneViewModel>();
        services.AddTransient<IotSceneView>();
        services.AddTransient<IotThingModelViewModel>();
        services.AddTransient<IotThingModelView>();

        services.AddSingleton<IMenuContributor>(this);
    }

    public IEnumerable<MenuDefinition> GetMenus()
    {
        // 菜单由 DbInitializer 的 IoT 种子统一建立
        yield break;
    }

    public Task InitializeAsync(IPluginContext context)
    {
        context.Logger.LogInformation("IoT 物联网插件已初始化。");
        return Task.CompletedTask;
    }

    public Task ShutdownAsync() => Task.CompletedTask;
}