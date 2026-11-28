using WhTechGP.Application.Plugins;
using WhTechGP.Plugins.Wcs.Common;
using WhTechGP.Plugins.Mes.ViewModels;
using WhTechGP.Plugins.Mes.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Plugins.Mes;

/// <summary>MES 生产制造插件：首页、基础数据、仓库管理、设备/工具、生产/质量/排班管理。</summary>
[Plugin(
    Id = "WhTechGP.Plugins.Mes",
    Name = "MES 生产制造",
    Version = "1.0.0",
    Description = "提供 MES 生产制造的基础数据、仓库、设备、生产、质量与排班管理。",
    Author = "WhTech",
    Icon = "Factory",
    LoadOrder = 300)]
public class MesPlugin : IPlugin, IMenuContributor
{
    public string Id => "WhTechGP.Plugins.Mes";
    public string Name => "MES 生产制造";
    public string Version => "1.0.0";
    public string Description => "提供 MES 生产制造的基础数据、仓库、设备、生产、质量与排班管理。";
    public string Author => "WhTech";
    public string? Icon => "Factory";
    public int LoadOrder => 300;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddWcsCommon();

        services.AddTransient<MesHomeViewModel>();
        services.AddTransient<MesHomeView>();
        services.AddTransient<MesAndonViewModel>();
        services.AddTransient<MesAndonView>();
        services.AddTransient<MesAreaViewModel>();
        services.AddTransient<MesAreaView>();
        services.AddTransient<MesArrivalNoticeViewModel>();
        services.AddTransient<MesArrivalNoticeView>();
        services.AddTransient<MesAutoCodeViewModel>();
        services.AddTransient<MesAutoCodeView>();
        services.AddTransient<MesBarcodeConfigViewModel>();
        services.AddTransient<MesBarcodeConfigView>();
        services.AddTransient<MesBarcodeViewModel>();
        services.AddTransient<MesBarcodeView>();
        services.AddTransient<MesBatchTraceViewModel>();
        services.AddTransient<MesBatchTraceView>();
        services.AddTransient<MesCalPlanViewModel>();
        services.AddTransient<MesCalPlanView>();
        services.AddTransient<MesCardViewModel>();
        services.AddTransient<MesCardView>();
        services.AddTransient<MesCheckPlanViewModel>();
        services.AddTransient<MesCheckPlanView>();
        services.AddTransient<MesCheckRecordViewModel>();
        services.AddTransient<MesCheckRecordView>();
        services.AddTransient<MesClientViewModel>();
        services.AddTransient<MesClientView>();
        services.AddTransient<MesDefectViewModel>();
        services.AddTransient<MesDefectView>();
        services.AddTransient<MesFeedbackViewModel>();
        services.AddTransient<MesFeedbackView>();
        services.AddTransient<MesHolidayViewModel>();
        services.AddTransient<MesHolidayView>();
        services.AddTransient<MesIndicatorViewModel>();
        services.AddTransient<MesIndicatorView>();
        services.AddTransient<MesIpqcViewModel>();
        services.AddTransient<MesIpqcView>();
        services.AddTransient<MesIqcViewModel>();
        services.AddTransient<MesIqcView>();
        services.AddTransient<MesItemReceiptViewModel>();
        services.AddTransient<MesItemReceiptView>();
        services.AddTransient<MesItemTypeViewModel>();
        services.AddTransient<MesItemTypeView>();
        services.AddTransient<MesItemViewModel>();
        services.AddTransient<MesItemView>();
        services.AddTransient<MesLocationViewModel>();
        services.AddTransient<MesLocationView>();
        services.AddTransient<MesMachineryTypeViewModel>();
        services.AddTransient<MesMachineryTypeView>();
        services.AddTransient<MesMachineryViewModel>();
        services.AddTransient<MesMachineryView>();
        services.AddTransient<MesMaintenRecordViewModel>();
        services.AddTransient<MesMaintenRecordView>();
        services.AddTransient<MesMaterialStockViewModel>();
        services.AddTransient<MesMaterialStockView>();
        services.AddTransient<MesMiscIssueViewModel>();
        services.AddTransient<MesMiscIssueView>();
        services.AddTransient<MesMiscReceiptViewModel>();
        services.AddTransient<MesMiscReceiptView>();
        services.AddTransient<MesOqcViewModel>();
        services.AddTransient<MesOqcView>();
        services.AddTransient<MesOutsourceIssueViewModel>();
        services.AddTransient<MesOutsourceIssueView>();
        services.AddTransient<MesOutsourceReceiptViewModel>();
        services.AddTransient<MesOutsourceReceiptView>();
        services.AddTransient<MesPackagesViewModel>();
        services.AddTransient<MesPackagesView>();
        services.AddTransient<MesPendingInspectViewModel>();
        services.AddTransient<MesPendingInspectView>();
        services.AddTransient<MesProcessViewModel>();
        services.AddTransient<MesProcessView>();
        services.AddTransient<MesProductIssueViewModel>();
        services.AddTransient<MesProductIssueView>();
        services.AddTransient<MesProductReceiptViewModel>();
        services.AddTransient<MesProductReceiptView>();
        services.AddTransient<MesProductSalesViewModel>();
        services.AddTransient<MesProductSalesView>();
        services.AddTransient<MesProductionTaskViewModel>();
        services.AddTransient<MesProductionTaskView>();
        services.AddTransient<MesQcTemplateViewModel>();
        services.AddTransient<MesQcTemplateView>();
        services.AddTransient<MesRepairViewModel>();
        services.AddTransient<MesRepairView>();
        services.AddTransient<MesReturnIssueViewModel>();
        services.AddTransient<MesReturnIssueView>();
        services.AddTransient<MesReturnSalesViewModel>();
        services.AddTransient<MesReturnSalesView>();
        services.AddTransient<MesReturnVendorViewModel>();
        services.AddTransient<MesReturnVendorView>();
        services.AddTransient<MesRouteViewModel>();
        services.AddTransient<MesRouteView>();
        services.AddTransient<MesRqcViewModel>();
        services.AddTransient<MesRqcView>();
        services.AddTransient<MesSalesNoticeViewModel>();
        services.AddTransient<MesSalesNoticeView>();
        services.AddTransient<MesSnViewModel>();
        services.AddTransient<MesSnView>();
        services.AddTransient<MesStockTakingPlanViewModel>();
        services.AddTransient<MesStockTakingPlanView>();
        services.AddTransient<MesStockTakingTaskViewModel>();
        services.AddTransient<MesStockTakingTaskView>();
        services.AddTransient<MesSubjectViewModel>();
        services.AddTransient<MesSubjectView>();
        services.AddTransient<MesTeamViewModel>();
        services.AddTransient<MesTeamView>();
        services.AddTransient<MesToolTypeViewModel>();
        services.AddTransient<MesToolTypeView>();
        services.AddTransient<MesToolViewModel>();
        services.AddTransient<MesToolView>();
        services.AddTransient<MesTransferViewModel>();
        services.AddTransient<MesTransferView>();
        services.AddTransient<MesUnitMeasureViewModel>();
        services.AddTransient<MesUnitMeasureView>();
        services.AddTransient<MesVendorViewModel>();
        services.AddTransient<MesVendorView>();
        services.AddTransient<MesWarehouseViewModel>();
        services.AddTransient<MesWarehouseView>();
        services.AddTransient<MesWorkOrderViewModel>();
        services.AddTransient<MesWorkOrderView>();
        services.AddTransient<MesWorkRecordViewModel>();
        services.AddTransient<MesWorkRecordView>();
        services.AddTransient<MesWorkshopViewModel>();
        services.AddTransient<MesWorkshopView>();
        services.AddTransient<MesWorkstationViewModel>();
        services.AddTransient<MesWorkstationView>();

        services.AddSingleton<IMenuContributor>(this);
    }

    public IEnumerable<MenuDefinition> GetMenus()
    {
        // 菜单由 DbInitializer 的 MES 种子统一建立
        yield break;
    }

    public Task InitializeAsync(IPluginContext context)
    {
        context.Logger.LogInformation("MES 生产制造插件已初始化。");
        return Task.CompletedTask;
    }

    public Task ShutdownAsync() => Task.CompletedTask;
}