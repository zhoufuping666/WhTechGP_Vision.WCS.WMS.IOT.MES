using WhTechGP.Application.Plugins;
using WhTechGP.Plugins.Wcs.Common;
using WhTechGP.Plugins.Wms.ViewModels;
using WhTechGP.Plugins.Wms.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Plugins.Wms;

/// <summary>
/// WMS 仓储插件：首页、入库/出库/移库/盘库、库存统计/流水、仓库/商品/往来企业/分类/品牌基础数据。
/// </summary>
[Plugin(
    Id = "WhTechGP.Plugins.Wms",
    Name = "WMS 仓储管理",
    Version = "1.0.0",
    Description = "提供 WMS 仓储的入库、出库、移库、盘库、库存与基础数据管理。",
    Author = "WhTech",
    Icon = "Warehouse",
    LoadOrder = 200)]
public class WmsPlugin : IPlugin, IMenuContributor
{
    public string Id => "WhTechGP.Plugins.Wms";
    public string Name => "WMS 仓储管理";
    public string Version => "1.0.0";
    public string Description => "提供 WMS 仓储的入库、出库、移库、盘库、库存与基础数据管理。";
    public string Author => "WhTech";
    public string? Icon => "Warehouse";
    public int LoadOrder => 200;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddWcsCommon();

        services.AddTransient<WmsHomeViewModel>();
        services.AddTransient<WmsHomeView>();
        services.AddTransient<WmsReceiptViewModel>();
        services.AddTransient<WmsReceiptView>();
        services.AddTransient<WmsShipmentViewModel>();
        services.AddTransient<WmsShipmentView>();
        services.AddTransient<WmsMovementViewModel>();
        services.AddTransient<WmsMovementView>();
        services.AddTransient<WmsCheckViewModel>();
        services.AddTransient<WmsCheckView>();
        services.AddTransient<WmsInventoryViewModel>();
        services.AddTransient<WmsInventoryView>();
        services.AddTransient<WmsInventoryHistoryViewModel>();
        services.AddTransient<WmsInventoryHistoryView>();
        services.AddTransient<WmsWarehouseViewModel>();
        services.AddTransient<WmsWarehouseView>();
        services.AddTransient<WmsItemViewModel>();
        services.AddTransient<WmsItemView>();
        services.AddTransient<WmsMerchantViewModel>();
        services.AddTransient<WmsMerchantView>();
        services.AddTransient<WmsItemCategoryViewModel>();
        services.AddTransient<WmsItemCategoryView>();
        services.AddTransient<WmsItemBrandViewModel>();
        services.AddTransient<WmsItemBrandView>();

        services.AddSingleton<IMenuContributor>(this);
    }

    public IEnumerable<MenuDefinition> GetMenus()
    {
        // 菜单由 DbInitializer 的 WMS 种子统一建立
        yield break;
    }

    public Task InitializeAsync(IPluginContext context)
    {
        context.Logger.LogInformation("WMS 仓储插件已初始化。");
        return Task.CompletedTask;
    }

    public Task ShutdownAsync() => Task.CompletedTask;
}
