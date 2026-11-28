using CommunityToolkit.Mvvm.ComponentModel;
using WhTechGP.Application.Services;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wms.ViewModels;

/// <summary>
/// WMS 首页看板：统计卡片（入库单 / 出库单 / 移库单 / 盘库单数量 + 商品数 + 库存流水数）。
/// </summary>
public partial class WmsHomeViewModel : WcsPageViewModel
{
    public WmsHomeViewModel(
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        IWcsLookupService? lookups = null)
        : base(serviceProvider, unitOfWork, languageService, lookups)
    {
    }

    public override string PageTitle => L(WmsKeys.Page.Home);

    [ObservableProperty] private long _receiptCount;
    [ObservableProperty] private long _shipmentCount;
    [ObservableProperty] private long _movementCount;
    [ObservableProperty] private long _checkCount;
    [ObservableProperty] private long _itemCount;
    [ObservableProperty] private long _warehouseCount;

    public override async Task RefreshAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        try
        {
            var receipt = Table("wms_receipt");
            var shipment = Table("wms_shipment");
            var movement = Table("wms_movement");
            var check = Table("wms_check");
            var item = Table("wms_item");
            var warehouse = Table("wms_warehouse");

            ReceiptCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {receipt} WHERE {Q("IsDeleted")} = 0");
            ShipmentCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {shipment} WHERE {Q("IsDeleted")} = 0");
            MovementCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {movement} WHERE {Q("IsDeleted")} = 0");
            CheckCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {check} WHERE {Q("IsDeleted")} = 0");
            ItemCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {item} WHERE {Q("IsDeleted")} = 0");
            WarehouseCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {warehouse} WHERE {Q("IsDeleted")} = 0");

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
