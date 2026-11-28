using CommunityToolkit.Mvvm.ComponentModel;
using WhTechGP.Application.Services;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Iot.ViewModels;

/// <summary>
/// IoT 首页看板：统计卡片（产品 / 设备 / 设备分组 / 场景数量）。
/// </summary>
public partial class IotHomeViewModel : WcsPageViewModel
{
    public IotHomeViewModel(
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        IWcsLookupService? lookups = null)
        : base(serviceProvider, unitOfWork, languageService, lookups)
    {
    }

    public override string PageTitle => L(IotKeys.Page.Home);

    [ObservableProperty] private long _productCount;
    [ObservableProperty] private long _deviceCount;
    [ObservableProperty] private long _deviceGroupCount;
    [ObservableProperty] private long _sceneCount;

    public override async Task RefreshAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        try
        {
            ProductCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {Table("iot_product")} WHERE {Q("IsDeleted")} = 0");
            DeviceCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {Table("iot_device")} WHERE {Q("IsDeleted")} = 0");
            DeviceGroupCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {Table("iot_device_group")} WHERE {Q("IsDeleted")} = 0");
            SceneCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {Table("iot_scene")} WHERE {Q("IsDeleted")} = 0");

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
