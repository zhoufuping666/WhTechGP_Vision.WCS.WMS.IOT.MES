using CommunityToolkit.Mvvm.ComponentModel;
using WhTechGP.Application.Services;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Mes.ViewModels;

/// <summary>
/// MES 首页看板：统计卡片（物料 / 客户 / 供应商 / 设备 / 工单 / 仓库数量）。
/// </summary>
public partial class MesHomeViewModel : WcsPageViewModel
{
    public MesHomeViewModel(
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        IWcsLookupService? lookups = null)
        : base(serviceProvider, unitOfWork, languageService, lookups)
    {
    }

    public override string PageTitle => L(MesKeys.Page.Home);

    [ObservableProperty] private long _itemCount;
    [ObservableProperty] private long _clientCount;
    [ObservableProperty] private long _vendorCount;
    [ObservableProperty] private long _deviceCount;
    [ObservableProperty] private long _workOrderCount;
    [ObservableProperty] private long _warehouseCount;

    public override async Task RefreshAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        try
        {
            ItemCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {Table("mes_item")} WHERE {Q("IsDeleted")} = 0");
            ClientCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {Table("mes_client")} WHERE {Q("IsDeleted")} = 0");
            VendorCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {Table("mes_vendor")} WHERE {Q("IsDeleted")} = 0");
            DeviceCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {Table("mes_dv_machinery")} WHERE {Q("IsDeleted")} = 0");
            WorkOrderCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {Table("mes_pro_work_order")} WHERE {Q("IsDeleted")} = 0");
            WarehouseCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {Table("mes_wm_warehouse")} WHERE {Q("IsDeleted")} = 0");

            StatusMessage = string.Format(L(WcsKeys.Message.DashboardRefreshed), DateTime.Now.ToString("HH:mm:ss"));
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.LoadFailed) + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private string Q(string identifier) => UnitOfWork.Dialect.Quote(identifier);
}
