using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// WCS 首页看板。
/// <para>
/// 内容按原型：四张统计卡片（总任务数 / 设备总数 / 库位总数 / 库位利用率）、
/// 7 日内任务类型统计、库位利用率、当前任务列表、设备监控列表。
/// 各组数据都能单独刷新（原型上是「当前任务刷新 / 设备监控刷新」两个按钮）。
/// </para>
/// </summary>
public partial class WcsHomeViewModel : WcsPageViewModel
{
    public WcsHomeViewModel(
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        IWcsLookupService? lookups = null)
        : base(serviceProvider, unitOfWork, languageService, lookups)
    {
    }

    public override string PageTitle => L("Wcs.P.Home");

    // ---------------------------------------------------------------- 统计卡片

    [ObservableProperty] private long _totalTaskCount;

    [ObservableProperty] private long _activeTaskCount;

    [ObservableProperty] private long _deviceCount;

    [ObservableProperty] private long _onlineDeviceCount;

    [ObservableProperty] private long _locationCount;

    [ObservableProperty] private long _occupiedLocationCount;

    /// <summary>库位利用率（0~100，保留一位小数）。</summary>
    [ObservableProperty] private double _locationUsage;

    [ObservableProperty] private string _locationUsageText = "0.0%";

    [ObservableProperty] private long _carCount;

    [ObservableProperty] private long _onlineCarCount;

    // ---------------------------------------------------------------- 7 日任务类型统计

    /// <summary>7 日内任务类型统计（柱状条）。</summary>
    public ObservableCollection<TaskTypeStat> TaskTypeStats { get; } = new();

    /// <summary>统计图的空状态提示。</summary>
    [ObservableProperty] private string _taskStatsEmptyText = string.Empty;

    // ---------------------------------------------------------------- 当前任务

    /// <summary>当前任务（活动任务，最多取 20 条）。</summary>
    public ObservableCollection<WcsTaskRow> ActiveTasks { get; } = new();

    [ObservableProperty] private string _activeTasksEmptyText = string.Empty;

    // ---------------------------------------------------------------- 设备监控

    /// <summary>设备监控列表（车辆 + 提升机 + 充电桩）。</summary>
    public ObservableCollection<DeviceMonitorRow> Devices { get; } = new();

    [ObservableProperty] private string _devicesEmptyText = string.Empty;

    // ---------------------------------------------------------------- 加载

    public override async Task RefreshAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        try
        {
            await LoadStatisticsAsync();
            await LoadTaskTypeStatsAsync();
            await LoadActiveTasksAsync();
            await LoadDevicesAsync();

            StatusMessage = string.Format(
                L("Wcs.M.CountFormat"),
                TotalTaskCount);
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
        LocationUsageText = $"{LocationUsage:0.0}%";

        TaskStatsEmptyText = L("Wcs.M.NoData");
        ActiveTasksEmptyText = L("Wcs.M.NoData");
        DevicesEmptyText = L("Wcs.M.NoData");

        StatusMessage = string.Format(L("Wcs.M.CountFormat"), TotalTaskCount);
    }

    private async Task LoadStatisticsAsync()
    {
        var taskTable = Table("wcs_task");
        var deviceTable = Table("wcs_device");
        var locationTable = Table("wcs_location");
        var carTable = Table("wcs_car");

        TotalTaskCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {taskTable} WHERE {Q("IsDeleted")} = 0");

        ActiveTaskCount = await ScalarAsync<long>(
            $"SELECT COUNT(1) FROM {taskTable} WHERE {Q("IsDeleted")} = 0 AND {Q("IsHistory")} = 0");

        DeviceCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {deviceTable} WHERE {Q("IsDeleted")} = 0");
        OnlineDeviceCount = await ScalarAsync<long>(
            $"SELECT COUNT(1) FROM {deviceTable} WHERE {Q("IsDeleted")} = 0 AND {Q("IsOnline")} = 1");

        LocationCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {locationTable} WHERE {Q("IsDeleted")} = 0");
        OccupiedLocationCount = await ScalarAsync<long>(
            $"SELECT COUNT(1) FROM {locationTable} WHERE {Q("IsDeleted")} = 0 AND {Q("StockStatus")} = 1");

        LocationUsage = LocationCount <= 0
            ? 0
            : Math.Round(OccupiedLocationCount * 100.0 / LocationCount, 1);

        CarCount = await ScalarAsync<long>($"SELECT COUNT(1) FROM {carTable} WHERE {Q("IsDeleted")} = 0");
        OnlineCarCount = await ScalarAsync<long>(
            $"SELECT COUNT(1) FROM {carTable} WHERE {Q("IsDeleted")} = 0 AND {Q("IsOnline")} = 1");
    }

    /// <summary>近 7 日任务类型分布。</summary>
    private async Task LoadTaskTypeStatsAsync()
    {
        TaskTypeStats.Clear();

        var taskTable = Table("wcs_task");
        var from = DateTime.Today.AddDays(-6);

        var rows = await QueryAsync<TaskTypeStat>(
            $@"SELECT {Q("TaskTypeName")} AS Name, COUNT(1) AS Count
               FROM {taskTable}
               WHERE {Q("IsDeleted")} = 0 AND {Q("CreatedAt")} >= @From
               GROUP BY {Q("TaskTypeName")}
               ORDER BY COUNT(1) DESC",
            new { From = from });

        var max = rows.Count == 0 ? 1 : rows.Max(r => r.Count);
        foreach (var row in rows)
        {
            row.Name = string.IsNullOrWhiteSpace(row.Name) ? L("Wcs.V.None") : row.Name;
            // 百分比宽度预留给界面画柱状条，避免在 XAML 里做除法绑定
            row.Ratio = max == 0 ? 0 : Math.Round(row.Count * 100.0 / max, 1);
            TaskTypeStats.Add(row);
        }
    }

    private async Task LoadActiveTasksAsync()
    {
        ActiveTasks.Clear();

        var taskTable = Table("wcs_task");
        var rows = await QueryAsync<WcsTaskRow>(
            $@"SELECT {Q("TaskNo")} AS TaskNo, {Q("TaskStatus")} AS TaskStatus,
                      {Q("WarehouseName")} AS WarehouseName, {Q("TaskTypeName")} AS TaskTypeName,
                      {Q("PalletCode")} AS PalletCode, {Q("FromLocation")} AS FromLocation,
                      {Q("ToLocation")} AS ToLocation, {Q("VehicleName")} AS VehicleName,
                      {Q("CreatedAt")} AS CreatedAt
               FROM {taskTable}
               WHERE {Q("IsDeleted")} = 0 AND {Q("IsHistory")} = 0
               ORDER BY {Q("Id")} DESC");

        foreach (var row in rows.Take(20))
        {
            row.StatusText = L(WcsStatus.TaskStatusKey(row.TaskStatus));
            row.TransportText = $"{row.FromLocation} → {row.ToLocation}";
            ActiveTasks.Add(row);
        }
    }

    /// <summary>设备监控：四向车 + 提升机 + 充电桩 一览。</summary>
    private async Task LoadDevicesAsync()
    {
        Devices.Clear();

        var carTable = Table("wcs_car");
        var hoistTable = Table("wcs_hoist");
        var chargerTable = Table("wcs_charger");

        var cars = await QueryAsync<DeviceMonitorRow>(
            $@"SELECT {Q("Name")} AS Name, {Q("IsOnline")} AS IsOnline, {Q("CurrentPosition")} AS Position,
                      {Q("Battery")} AS Battery, {Q("LoadStatus")} AS LoadStatus, {Q("TaskStatus")} AS TaskStatus,
                      '四向车' AS Category
               FROM {carTable} WHERE {Q("IsDeleted")} = 0 ORDER BY {Q("Code")}");

        foreach (var car in cars)
        {
            car.StatusText = string.IsNullOrWhiteSpace(car.TaskStatus) ? L("Wcs.V.Idle") : car.TaskStatus;
            car.LoadText = L(WcsStatus.LoadStatusKey(car.LoadStatus));
            Devices.Add(car);
        }

        var hoists = await QueryAsync<DeviceMonitorRow>(
            $@"SELECT {Q("Name")} AS Name, 1 AS IsOnline, {Q("DevicePosition")} AS Position,
                      0 AS Battery, {Q("LoadStatus")} AS LoadStatus, {Q("CurrentStatus")} AS TaskStatus,
                      '提升机' AS Category
               FROM {hoistTable} WHERE {Q("IsDeleted")} = 0 ORDER BY {Q("Code")}");

        foreach (var hoist in hoists)
        {
            hoist.StatusText = string.IsNullOrWhiteSpace(hoist.TaskStatus) ? L("Wcs.V.Idle") : hoist.TaskStatus;
            hoist.LoadText = L(WcsStatus.LoadStatusKey(hoist.LoadStatus));
            Devices.Add(hoist);
        }

        var chargers = await QueryAsync<DeviceMonitorRow>(
            $@"SELECT {Q("Code")} AS Name, 1 AS IsOnline, {Q("PositionId")} AS Position,
                      0 AS Battery, '' AS LoadStatus, {Q("CurrentCar")} AS TaskStatus,
                      '充电桩' AS Category
               FROM {chargerTable} WHERE {Q("IsDeleted")} = 0 ORDER BY {Q("Code")}");

        foreach (var charger in chargers)
        {
            charger.StatusText = string.IsNullOrWhiteSpace(charger.TaskStatus) ? L("Wcs.V.Idle") : charger.TaskStatus;
            charger.LoadText = L("Wcs.V.None");
            Devices.Add(charger);
        }
    }

    [RelayCommand]
    private async Task RefreshTasksAsync() => await LoadActiveTasksAsync();

    [RelayCommand]
    private async Task RefreshDevicesAsync() => await LoadDevicesAsync();

    [RelayCommand]
    private async Task RefreshAllAsync() => await RefreshAsync();

    private string Q(string identifier) => UnitOfWork.Dialect.Quote(identifier);
}

/// <summary>近 7 日任务类型统计行。</summary>
public partial class TaskTypeStat : ObservableObject
{
    [ObservableProperty] private string _name = string.Empty;

    [ObservableProperty] private long _count;

    /// <summary>相对最大值的百分比（用于柱子宽度）。</summary>
    [ObservableProperty] private double _ratio;
}

/// <summary>首页当前任务行。</summary>
public partial class WcsTaskRow : ObservableObject
{
    public string TaskNo { get; set; } = string.Empty;
    public int TaskStatus { get; set; }
    public string? WarehouseName { get; set; }
    public string? TaskTypeName { get; set; }
    public string? PalletCode { get; set; }
    public string? FromLocation { get; set; }
    public string? ToLocation { get; set; }
    public string? VehicleName { get; set; }
    public DateTime CreatedAt { get; set; }

    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private string _transportText = string.Empty;
}

/// <summary>首页设备监控行。</summary>
public partial class DeviceMonitorRow : ObservableObject
{
    public string Name { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
    public string? Position { get; set; }
    public decimal Battery { get; set; }
    public string? LoadStatus { get; set; }
    public string? TaskStatus { get; set; }

    /// <summary>设备类别（四向车 / 提升机 / 充电桩）。</summary>
    public string Category { get; set; } = string.Empty;

    [ObservableProperty] private string _statusText = string.Empty;

    [ObservableProperty] private string _loadText = string.Empty;

    [ObservableProperty] private string _batteryText = string.Empty;
}
