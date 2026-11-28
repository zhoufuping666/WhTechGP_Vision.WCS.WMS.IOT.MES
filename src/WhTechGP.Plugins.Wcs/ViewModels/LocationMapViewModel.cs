using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// 库位一览：按仓库切换，用网格方式把库位以「层 × 排 × 列」呈现，颜色表示库存状态。
/// <para>
/// 库位数据量可达数万条，因此这里按「仓库 + 巷道」两级收敛后再渲染，
/// 并且限制单次渲染的层数，避免一次铺几万个 Border 把界面卡死。
/// </para>
/// </summary>
public partial class LocationMapViewModel : WcsPageViewModel
{
    /// <summary>单次渲染的最大层数（超出部分靠层选择器切换）。</summary>
    private const int MaxRenderedFloors = 6;

    /// <summary>单层渲染的最大库位数。</summary>
    private const int MaxRenderedCells = 2400;

    public LocationMapViewModel(
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        IWcsLookupService? lookups = null)
        : base(serviceProvider, unitOfWork, languageService, lookups)
    {
    }

    public override string PageTitle => L("Wcs.P.LocationMap");

    /// <summary>仓库下拉。</summary>
    public ObservableCollection<WcsOption> WarehouseOptions { get; } = new();

    [ObservableProperty] private WcsOption? _selectedWarehouse;

    /// <summary>巷道下拉（按选中仓库过滤）。</summary>
    public ObservableCollection<WcsOption> AisleOptions { get; } = new();

    [ObservableProperty] private WcsOption? _selectedAisle;

    /// <summary>层下拉（Z 值）。</summary>
    public ObservableCollection<int> FloorOptions { get; } = new();

    [ObservableProperty] private int _selectedFloor;

    /// <summary>当前层渲染的库位格。</summary>
    public ObservableCollection<LocationCell> Cells { get; } = new();

    /// <summary>统计信息。</summary>
    [ObservableProperty] private long _totalLocations;

    [ObservableProperty] private long _occupiedLocations;

    [ObservableProperty] private long _disabledLocations;

    [ObservableProperty] private string _legendOccupiedText = string.Empty;

    [ObservableProperty] private string _legendEmptyText = string.Empty;

    [ObservableProperty] private string _legendDisabledText = string.Empty;

    [ObservableProperty] private string _legendTaskText = string.Empty;

    [ObservableProperty] private string _emptyText = string.Empty;

    [ObservableProperty] private string _summaryText = string.Empty;

    // ---------------------------------------------------------------- 加载

    public override async Task RefreshAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        try
        {
            await LoadWarehousesAsync();
            await LoadAislesAsync();
            await LoadFloorsAsync();
            await LoadCellsAsync();

            StatusMessage = SummaryText;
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
        LegendOccupiedText = L("Wcs.D.LegendOccupied");
        LegendEmptyText = L("Wcs.D.LegendEmpty");
        LegendDisabledText = L("Wcs.D.LegendDisabled");
        LegendTaskText = L("Wcs.D.LegendTask");
        EmptyText = L("Wcs.M.NoData");

        BuildSummary();
        StatusMessage = SummaryText;
    }

    private async Task LoadWarehousesAsync()
    {
        if (Lookups is null || WarehouseOptions.Count > 0) return;

        var options = await Lookups.GetOptionsAsync(WcsLookupKind.Warehouse);

        WarehouseOptions.Clear();
        foreach (var option in options) WarehouseOptions.Add(option);

        SelectedWarehouse = WarehouseOptions.FirstOrDefault();
    }

    private async Task LoadAislesAsync()
    {
        AisleOptions.Clear();
        AisleOptions.Add(new WcsOption(string.Empty, L("Common.All")));

        var warehouse = SelectedWarehouse?.Value;
        if (string.IsNullOrEmpty(warehouse)) return;

        var table = Table("wcs_aisle");
        var rows = await QueryAsync<AisleItem>(
            $@"SELECT {Q("Code")} AS Code, {Q("Name")} AS Name
               FROM {table}
               WHERE {Q("IsDeleted")} = 0 AND {Q("WarehouseCode")} = @Warehouse
               ORDER BY {Q("Code")}",
            new { Warehouse = warehouse });

        foreach (var row in rows)
            AisleOptions.Add(new WcsOption(row.Code, $"{row.Code} {row.Name}".Trim()));

        SelectedAisle = AisleOptions[0];
    }

    private async Task LoadFloorsAsync()
    {
        FloorOptions.Clear();

        var warehouse = SelectedWarehouse?.Value;
        if (string.IsNullOrEmpty(warehouse)) return;

        var conditions = new List<string> { $"{Q("IsDeleted")} = 0", $"{Q("WarehouseCode")} = @Warehouse" };
        var aisle = SelectedAisle?.Value;
        if (!string.IsNullOrEmpty(aisle))
            conditions.Add($"{Q("AisleCode")} = @Aisle");

        var table = Table("wcs_location");
        var floors = await QueryAsync<int>(
            $@"SELECT DISTINCT {Q("Z")} AS Value FROM {table}
               WHERE {string.Join(" AND ", conditions)} ORDER BY {Q("Z")}",
            new { Warehouse = warehouse, Aisle = aisle });

        foreach (var floor in floors) FloorOptions.Add(floor);

        if (FloorOptions.Count > 0 && !FloorOptions.Contains(SelectedFloor))
            SelectedFloor = FloorOptions[0];
    }

    private async Task LoadCellsAsync()
    {
        Cells.Clear();

        var warehouse = SelectedWarehouse?.Value;
        if (string.IsNullOrEmpty(warehouse))
        {
            BuildSummary();
            return;
        }

        var table = Table("wcs_location");
        var conditions = new List<string> { $"{Q("IsDeleted")} = 0", $"{Q("WarehouseCode")} = @Warehouse" };

        var aisle = SelectedAisle?.Value;
        if (!string.IsNullOrEmpty(aisle)) conditions.Add($"{Q("AisleCode")} = @Aisle");

        if (FloorOptions.Count > 0) conditions.Add($"{Q("Z")} = @Z");

        var rows = await QueryAsync<LocationCell>(
            $@"SELECT {Q("Code")} AS Code, {Q("Name")} AS Name, {Q("AisleCode")} AS AisleCode,
                      {Q("X")} AS X, {Q("Y")} AS Y, {Q("Z")} AS Z,
                      {Q("StockStatus")} AS StockStatus, {Q("TaskStatus")} AS TaskStatus,
                      {Q("IsDisabled")} AS IsDisabled
               FROM {table}
               WHERE {string.Join(" AND ", conditions)}
               ORDER BY {Q("X")}, {Q("Y")}
               {UnitOfWork.Dialect.Limit(MaxRenderedCells)}",
            new { Warehouse = warehouse, Aisle = aisle, Z = SelectedFloor });

        foreach (var row in rows) Cells.Add(row);

        // 全量统计（不受渲染上限影响，否则利用率会算错）
        TotalLocations = await ScalarAsync<long>(
            $"SELECT COUNT(1) FROM {table} WHERE {Q("IsDeleted")} = 0 AND {Q("WarehouseCode")} = @Warehouse",
            new { Warehouse = warehouse });

        OccupiedLocations = await ScalarAsync<long>(
            $"SELECT COUNT(1) FROM {table} WHERE {Q("IsDeleted")} = 0 AND {Q("WarehouseCode")} = @Warehouse AND {Q("StockStatus")} = 1",
            new { Warehouse = warehouse });

        DisabledLocations = await ScalarAsync<long>(
            $"SELECT COUNT(1) FROM {table} WHERE {Q("IsDeleted")} = 0 AND {Q("WarehouseCode")} = @Warehouse AND {Q("IsDisabled")} = 1",
            new { Warehouse = warehouse });

        BuildSummary();
    }

    private void BuildSummary()
    {
        var usage = TotalLocations <= 0 ? 0 : Math.Round(OccupiedLocations * 100.0 / TotalLocations, 1);

        SummaryText = string.Format(
            L("Wcs.D.LocationSummaryFormat"),
            TotalLocations,
            OccupiedLocations,
            usage);
    }

    // ---------------------------------------------------------------- 命令

    partial void OnSelectedWarehouseChanged(WcsOption? value)
    {
        if (IsLoading) return;
        _ = ReloadForWarehouseAsync();
    }

    partial void OnSelectedAisleChanged(WcsOption? value)
    {
        if (IsLoading) return;
        _ = ReloadForAisleAsync();
    }

    partial void OnSelectedFloorChanged(int value)
    {
        if (IsLoading) return;
        _ = LoadCellsAsync();
    }

    private async Task ReloadForWarehouseAsync()
    {
        IsLoading = true;
        try
        {
            await LoadAislesAsync();
            await LoadFloorsAsync();
            await LoadCellsAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task ReloadForAisleAsync()
    {
        IsLoading = true;
        try
        {
            await LoadFloorsAsync();
            await LoadCellsAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task RefreshLocationsAsync()
    {
        IsLoading = true;
        try
        {
            await LoadFloorsAsync();
            await LoadCellsAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private string Q(string identifier) => UnitOfWork.Dialect.Quote(identifier);

    private sealed class AisleItem
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }
}

/// <summary>库位格。</summary>
public partial class LocationCell : ObservableObject
{
    public string Code { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? AisleCode { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public int StockStatus { get; set; }
    public int TaskStatus { get; set; }
    public bool IsDisabled { get; set; }

    /// <summary>提示气泡文本（鼠标悬停看编码与状态）。</summary>
    public string ToolTipText
        => $"{Code}  X={X} Y={Y} Z={Z}";

    /// <summary>格子的填充色：禁用灰、有货绿、有任务橙、空置白。</summary>
    public string FillColor => IsDisabled
        ? "#9E9E9E"
        : StockStatus == 1
            ? "#66BB6A"
            : TaskStatus == 1
                ? "#FFA726"
                : "#E0E0E0";
}
