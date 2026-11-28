using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;
using WhTechGP.Plugins.Wcs.Common.Views;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// 站台监控：2D 画布（站台按 CanvasX/CanvasY 定位）+ 设备信息 / 站台信息 / 站台日志。
/// <para>
/// 原型上这一页有「修改模型」按钮——现场含义是「进入画布编辑模式，拖动站台重新摆放坐标」。
/// 这里实现为：进入编辑模式后可在画布上拖动站台，保存时把新坐标写回 wcs_station。
/// </para>
/// </summary>
public partial class StationMonitorViewModel : WcsPageViewModel
{
    public StationMonitorViewModel(
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        IWcsLookupService? lookups = null)
        : base(serviceProvider, unitOfWork, languageService, lookups)
    {
    }

    public override string PageTitle => L("Wcs.P.StationMonitor");

    /// <summary>画布上的站台图元。</summary>
    public ObservableCollection<StationShape> Stations { get; } = new();

    /// <summary>画布上的设备图元（提升机 / 四向车）。</summary>
    public ObservableCollection<DeviceShape> Devices { get; } = new();

    /// <summary>仓库下拉候选（原型上页内表单字段「仓库名称」）。</summary>
    public ObservableCollection<WcsOption> WarehouseOptions { get; } = new();

    [ObservableProperty] private WcsOption? _selectedWarehouse;

    /// <summary>选中的站台（右侧「站台信息」面板数据源）。</summary>
    [ObservableProperty] private StationShape? _selectedStation;

    /// <summary>站台日志（选中站台的最近记录）。</summary>
    public ObservableCollection<StationLogRow> StationLogs { get; } = new();

    /// <summary>是否处于「修改模型」编辑模式。</summary>
    [ObservableProperty] private bool _isEditModel;

    [ObservableProperty] private string _stationInfoEmptyText = string.Empty;

    [ObservableProperty] private string _deviceInfoEmptyText = string.Empty;

    [ObservableProperty] private string _logEmptyText = string.Empty;

    /// <summary>画布尺寸（布局时按站台坐标自适应扩展）。</summary>
    [ObservableProperty] private double _canvasWidth = 1200;

    [ObservableProperty] private double _canvasHeight = 620;

    // ---------------------------------------------------------------- 加载

    public override async Task RefreshAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        try
        {
            await LoadWarehousesAsync();
            await LoadStationsAsync();
            await LoadDevicesAsync();

            StatusMessage = string.Format(L("Wcs.M.CountFormat"), Stations.Count);
        }
        catch (Exception ex)
        {
            StatusMessage = L("Wcs.M.LoadFailed") + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
            LocalizeStrings();
        }
    }

    protected override void LocalizeStrings()
    {
        StationInfoEmptyText = L("Wcs.M.SelectFirst");
        DeviceInfoEmptyText = L("Wcs.M.NoData");
        LogEmptyText = L("Wcs.M.NoData");

        foreach (var station in Stations) station.RefreshStatusText(L);
        foreach (var device in Devices) device.RefreshStatusText(L);
        foreach (var log in StationLogs) log.RefreshStatusText(L);

        StatusMessage = string.Format(L("Wcs.M.CountFormat"), Stations.Count);
    }

    private async Task LoadWarehousesAsync()
    {
        if (Lookups is null) return;

        var options = await Lookups.GetOptionsAsync(WcsLookupKind.Warehouse);

        var keep = SelectedWarehouse?.Value;
        WarehouseOptions.Clear();
        WarehouseOptions.Add(new WcsOption(string.Empty, L("Common.All")));
        foreach (var option in options) WarehouseOptions.Add(option);

        SelectedWarehouse = WarehouseOptions.FirstOrDefault(o => o.Value == keep) ?? WarehouseOptions[0];
    }

    private async Task LoadStationsAsync()
    {
        Stations.Clear();
        SelectedStation = null;

        var table = Table("wcs_station");
        var where = new List<string> { $"{Q("IsDeleted")} = 0" };
        object? parameters = null;

        var warehouse = SelectedWarehouse?.Value;
        if (!string.IsNullOrEmpty(warehouse))
        {
            where.Add($"{Q("WarehouseCode")} = @Warehouse");
            parameters = new { Warehouse = warehouse };
        }

        var rows = await QueryAsync<StationShape>(
            $@"SELECT {Q("Id")} AS Id, {Q("Code")} AS Code, {Q("Name")} AS Name,
                      {Q("StationType")} AS StationType, {Q("WarehouseCode")} AS WarehouseCode,
                      {Q("WarehouseName")} AS WarehouseName, {Q("LowerCode")} AS LowerCode,
                      {Q("GroupCode")} AS GroupCode, {Q("StockStatus")} AS StockStatus,
                      {Q("TaskStatus")} AS TaskStatus, {Q("IsDisabled")} AS IsDisabled,
                      {Q("PlcIp")} AS PlcIp, {Q("CanvasX")} AS CanvasX, {Q("CanvasY")} AS CanvasY
               FROM {table} WHERE {string.Join(" AND ", where)}
               ORDER BY {Q("Code")}",
            parameters);

        foreach (var row in rows)
        {
            row.RefreshStatusText(L);
            row.StationTypeText = LocalizeStationType(row.StationType);
            Stations.Add(row);
        }

        // 画布自适应：所有站台都摆好后，把画布撑到能放下最右下角那个图元
        if (Stations.Count > 0)
        {
            CanvasWidth = Math.Max(1200, Stations.Max(s => s.CanvasX) + 160);
            CanvasHeight = Math.Max(620, Stations.Max(s => s.CanvasY) + 140);
        }

        if (Stations.Count > 0) SelectedStation = Stations[0];
    }

    private async Task LoadDevicesAsync()
    {
        Devices.Clear();

        var hoistTable = Table("wcs_hoist");
        // 注意：提升机表没有 CurrentPosition，位置字段是 DevicePosition。
        // 早先这里误用了 CurrentPosition，导致整条设备查询报
        //「Unknown column 'CurrentPosition' in 'field list'」，
        // 被 QueryAsync 吞掉后画布上的设备区就是空的。
        var hoists = await QueryAsync<DeviceShape>(
            $@"SELECT {Q("Name")} AS Name, {Q("CurrentStatus")} AS Status,
                      {Q("CurrentFloor")} AS CurrentFloor, {Q("TargetFloor")} AS TargetFloor,
                      {Q("DevicePosition")} AS Position, 'hoist' AS Kind
               FROM {hoistTable} WHERE {Q("IsDeleted")} = 0 ORDER BY {Q("Code")}");

        var index = 0;
        foreach (var hoist in hoists)
        {
            // 提升机没有画布坐标字段，按顺序沿画布左侧竖向排布
            hoist.CanvasX = 60;
            hoist.CanvasY = 60 + index * 90;
            hoist.RefreshStatusText(L);
            Devices.Add(hoist);
            index++;
        }

        var carTable = Table("wcs_car");
        var cars = await QueryAsync<DeviceShape>(
            $@"SELECT {Q("Name")} AS Name, {Q("TaskStatus")} AS Status,
                      0 AS CurrentFloor, 0 AS TargetFloor, {Q("CurrentPosition")} AS Position, 'car' AS Kind
               FROM {carTable} WHERE {Q("IsDeleted")} = 0 ORDER BY {Q("Code")}");

        index = 0;
        foreach (var car in cars)
        {
            car.CanvasX = 60;
            car.CanvasY = 60 + (hoists.Count + index) * 90;
            car.RefreshStatusText(L);
            Devices.Add(car);
            index++;
        }
    }

    private async Task LoadStationLogsAsync(long stationId)
    {
        StationLogs.Clear();

        var table = Table("wcs_station_log");
        var rows = await QueryAsync<StationLogRow>(
            $@"SELECT {Q("StationCode")} AS StationCode, {Q("Content")} AS Content,
                      {Q("CreatedAt")} AS CreatedAt
               FROM {table}
               WHERE {Q("IsDeleted")} = 0 AND {Q("StationCode")} = @Code
               ORDER BY {Q("Id")} DESC",
            new { Code = SelectedStation?.Code ?? string.Empty });

        foreach (var row in rows.Take(50))
        {
            row.RefreshStatusText(L);
            StationLogs.Add(row);
        }
    }

    partial void OnSelectedStationChanged(StationShape? value)
    {
        if (value is null) return;

        _ = LoadStationLogsAsync(value.Id);
    }

    /// <summary>用「站台类型」的中文值反查资源键（库里存的是中文，便于现场直接看库）。</summary>
    private string LocalizeStationType(string? type) => type switch
    {
        "入库站台" or "IN" => "Wcs.V.StationIn",
        "出库站台" or "OUT" => "Wcs.V.StationOut",
        "输送站台" => "Wcs.V.StationConvey",
        _ => "Wcs.V.None",
    };

    // ---------------------------------------------------------------- 命令

    [RelayCommand]
    private async Task RefreshStationsAsync() => await LoadStationsAsync();

    /// <summary>「修改模型」：进入/退出画布编辑模式。</summary>
    [RelayCommand]
    private void ToggleEditModel()
    {
        IsEditModel = !IsEditModel;

        StatusMessage = IsEditModel
            ? L("Wcs.M.ModelEditOn")
            : L("Wcs.M.ModelEditOff");
    }

    /// <summary>把编辑后的站台坐标写回库。</summary>
    [RelayCommand]
    private async Task SaveModelAsync()
    {
        if (!IsEditModel) return;

        try
        {
            IsLoading = true;

            var table = Table("wcs_station");
            var sql = $"UPDATE {table} SET {Q("CanvasX")} = @X, {Q("CanvasY")} = @Y WHERE {Q("Id")} = @Id";

            // 批量写坐标必须放在一个事务里：站台布局是一组一致的数据，
            // 中途失败若只写了一半，画布上的位置与实际入库值就会对不上。
            // 事务同时保证这些写操作用的是同一条连接，不会与其他读操作抢连接。
            await UnitOfWork.ExecuteAsync(async ct =>
            {
                foreach (var station in Stations)
                {
                    await Dapper.SqlMapper.ExecuteAsync(
                        UnitOfWork.Connection,
                        new Dapper.CommandDefinition(sql,
                            new { X = station.CanvasX, Y = station.CanvasY, Id = station.Id },
                            UnitOfWork.Transaction,
                            cancellationToken: ct));
                }
            });

            IsEditModel = false;
            StatusMessage = L("Wcs.M.ModelSaved");
        }
        catch (Exception ex)
        {
            StatusMessage = L("Wcs.M.SaveFailed") + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>画布上拖动站台后由 View 回写坐标。</summary>
    public void MoveStation(StationShape station, double x, double y)
    {
        station.CanvasX = Math.Max(0, x);
        station.CanvasY = Math.Max(0, y);
    }

    private string Q(string identifier) => UnitOfWork.Dialect.Quote(identifier);
}

/// <summary>画布上的站台图元。</summary>
public partial class StationShape : ObservableObject
{
    public long Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? StationType { get; set; }
    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }
    public string? LowerCode { get; set; }
    public string? GroupCode { get; set; }
    public int StockStatus { get; set; }
    public int TaskStatus { get; set; }
    public bool IsDisabled { get; set; }
    public string? PlcIp { get; set; }

    [ObservableProperty] private double _canvasX;

    [ObservableProperty] private double _canvasY;

    [ObservableProperty] private string _statusText = string.Empty;

    [ObservableProperty] private string _stationTypeText = string.Empty;

    [ObservableProperty] private string _stockText = string.Empty;

    [ObservableProperty] private string _taskText = string.Empty;

    public void RefreshStatusText(Func<string, string> localize)
    {
        StockText = localize(WcsStatus.StockStatusKey(StockStatus));
        TaskText = localize(WcsStatus.TaskStatusKeyOfLocation(TaskStatus));
        StatusText = IsDisabled ? localize(WcsKeys.Value.Disabled) : localize(WcsKeys.Value.Enabled);
    }
}

/// <summary>画布上的设备图元。</summary>
public partial class DeviceShape : ObservableObject
{
    public string Name { get; set; } = string.Empty;
    public string? Status { get; set; }
    public int CurrentFloor { get; set; }
    public int TargetFloor { get; set; }
    public string? Position { get; set; }

    /// <summary>hoist / car。</summary>
    public string Kind { get; set; } = string.Empty;

    [ObservableProperty] private double _canvasX;

    [ObservableProperty] private double _canvasY;

    [ObservableProperty] private string _statusText = string.Empty;

    public void RefreshStatusText(Func<string, string> localize)
        => StatusText = string.IsNullOrWhiteSpace(Status) ? localize(WcsKeys.Value.Idle) : Status;
}

/// <summary>站台日志行。</summary>
public partial class StationLogRow : ObservableObject
{
    public string? StationCode { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    [ObservableProperty] private string _contentText = string.Empty;

    public void RefreshStatusText(Func<string, string> localize) => ContentText = Content;
}
