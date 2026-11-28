using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;
using WhTechGP.Plugins.Wcs.Views;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// 仓库设置 → 库位设置。
/// <para>
/// 这一页在原型上工具栏最复杂：除常规增删改查，还有「批量新增堆垛机库位」「批量新增四向车库位」「日志」。
/// 批量新增是现场首次建仓的刚需——一个仓库上万库位，手工一条条加不现实。
/// </para>
/// </summary>
public partial class LocationViewModel : WcsCrudViewModel<WcsLocation>
{
    public LocationViewModel(
        IRepository<WcsLocation> repository,
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        ILogService? logService = null,
        IWcsLookupService? lookups = null)
        : base(repository, serviceProvider, unitOfWork, languageService, logService, lookups)
    {
        Fields = new List<WcsFieldDefinition>
        {
            new WcsFieldDefinition("Id", WcsKeys.Field.Id, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(70),
            new WcsFieldDefinition("Code", WcsKeys.Field.Code).Required().WithWidth(130),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).WithWidth(130),
            new WcsFieldDefinition("UpperCode", WcsKeys.Field.UpperCode).WithWidth(120),
            new WcsFieldDefinition("LowerCode", WcsKeys.Field.LowerCode).WithWidth(120),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).Required().WithWidth(120),
            new WcsFieldDefinition("AisleCode", WcsKeys.Field.Aisle, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Aisle).WithWidth(110),
            new WcsFieldDefinition("AisleName", WcsKeys.Field.AisleName, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(120),
            new WcsFieldDefinition("PreLocationCode", WcsKeys.Field.PreLocation).WithWidth(130),
            new WcsFieldDefinition("X", WcsKeys.Field.X, WcsEditorKind.Integer).WithWidth(80),
            new WcsFieldDefinition("Y", WcsKeys.Field.Y, WcsEditorKind.Integer).WithWidth(80),
            new WcsFieldDefinition("Z", WcsKeys.Field.Z, WcsEditorKind.Integer).WithWidth(80),
            new WcsFieldDefinition("UseFrequency", WcsKeys.Field.UseFrequency, WcsEditorKind.Combo)
                .WithOption("a", "A", WcsKeys.Value.FrequencyA)
                .WithOption("b", "B", WcsKeys.Value.FrequencyB)
                .WithOption("c", "C", WcsKeys.Value.FrequencyC)
                .WithWidth(110),
            new WcsFieldDefinition("StockStatus", WcsKeys.Field.StockStatus, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("TaskStatus", WcsKeys.Field.TaskStatus, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("IsDisabled", WcsKeys.Field.Disabled, WcsEditorKind.Boolean).WithWidth(90),
            new WcsFieldDefinition("LocationType", WcsKeys.Field.LocationType, WcsEditorKind.Combo)
                .WithOption("stacker", "堆垛机库位", "Wcs.V.Stacker")
                .WithOption("fourway", "四向车库位", "Wcs.V.FourWay")
                .HideInGrid().WithWidth(120),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "batchStacker",
            LabelKey = L(WcsKeys.Action.BatchAddStacker),
            Icon = "GridLarge",
            Command = BatchAddStackerCommand,
        });

        ExtraActions.Add(new WcsToolAction
        {
            Key = "batchFourWay",
            LabelKey = L(WcsKeys.Action.BatchAddFourWay),
            Icon = "Grid",
            Command = BatchAddFourWayCommand,
        });

        ExtraActions.Add(new WcsToolAction
        {
            Key = "log",
            LabelKey = L(WcsKeys.Action.Log),
            Icon = "TextBoxSearch",
            RequiresSelection = true,
            Command = ShowLogCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.Location;

    protected override bool HasWarehouseFilter => true;

    protected override string? BuildWhere(out object? parameters)
    {
        var warehouse = WarehouseFilter?.Value;

        if (string.IsNullOrEmpty(warehouse))
        {
            parameters = null;
            return null;
        }

        parameters = new { Warehouse = warehouse };
        return $"{Q("WarehouseCode")} = @Warehouse";
    }

    protected override void ApplyDefaults(WcsLocation entity)
    {
        if (string.IsNullOrEmpty(entity.WarehouseCode) && WarehouseFilter is { Value.Length: > 0 })
            entity.WarehouseCode = WarehouseFilter.Value;
    }

    protected override string? ValidateBeforeSave(WcsLocation entity, bool isNew)
    {
        if (string.IsNullOrWhiteSpace(entity.Code))
            return string.Format(L(WcsKeys.Message.RequiredMissing), L(WcsKeys.Field.Code));

        return null;
    }

    // ---------------------------------------------------------------- 批量新增

    [RelayCommand]
    private void BatchAddStacker() => ShowBatchDialog("stacker");

    [RelayCommand]
    private void BatchAddFourWay() => ShowBatchDialog("fourway");

    private void ShowBatchDialog(string locationType)
    {
        // 只传业务参数，服务（IRepository / ILanguageService / IWcsLookupService）交给
        // ActivatorUtilities 从容器解析——显式传 null 既会触发可空性告警，
        // 也会让 ActivatorUtilities 的类型匹配变得不确定。
        var warehouseCode = WarehouseFilter?.Value ?? string.Empty;

        var vm = ActivatorUtilities.CreateInstance<BatchLocationViewModel>(
            ServiceProvider, locationType, warehouseCode, Repository);

        var window = ActivatorUtilities.CreateInstance<BatchLocationDialog>(ServiceProvider, vm);
        WcsWindowHelper.SafeSetOwner(window);

        if (WcsWindowHelper.ShowDialogSafe(window) == true)
        {
            StatusMessage = string.Format(L(WcsKeys.Message.ImportDone), vm.CreatedCount, vm.SkippedCount);
            _ = LoadAsync();
        }
    }

    /// <summary>「日志」：查看该库位的库位日志记录。</summary>
    [RelayCommand]
    private void ShowLog()
    {
        var target = SelectedRow?.Entity;
        if (target is null)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        var vm = ActivatorUtilities.CreateInstance<LocationLogDialogViewModel>(
            ServiceProvider, target.Id, target.Code, UnitOfWork);

        var window = ActivatorUtilities.CreateInstance<LocationLogDialog>(ServiceProvider, vm);
        WcsWindowHelper.SafeSetOwner(window);
        WcsWindowHelper.ShowDialogSafe(window);
    }
}

/// <summary>
/// 库位日志弹窗（库位的「日志」按钮）。
/// </summary>
public partial class LocationLogDialogViewModel : ObservableObject, IWcsLanguageAware
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly long _locationId;
    private readonly string _locationCode;

    public LocationLogDialogViewModel(
        long locationId,
        string locationCode,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null)
    {
        _locationId = locationId;
        _locationCode = locationCode;
        _unitOfWork = unitOfWork;
        LanguageService = languageService;
    }

    public ILanguageService? LanguageService { get; }

    public string Localize(string key) => L(key);

    public string Title => $"{L(WcsKeys.Message.LogTitle)} - {_locationCode}";

    public ObservableCollection<LocationLogRow> Logs { get; } = new();

    [ObservableProperty] private bool _isLoading;

    [ObservableProperty] private string _emptyText = string.Empty;

    [RelayCommand]
    public async Task InitializeAsync()
    {
        IsLoading = true;
        try
        {
            Logs.Clear();

            var table = _unitOfWork.Dialect.Quote("wcs_location_log");
            var sql = $@"SELECT {Alias("Content")} AS Content, {Alias("CreatedAt")} AS CreatedAt,
                                {Alias("CreatedBy")} AS CreatedBy
                         FROM {table}
                         WHERE {Alias("IsDeleted")} = 0 AND {Alias("LocationId")} = @Id
                         ORDER BY {Alias("Id")} DESC";

            var rows = await Dapper.SqlMapper.QueryAsync<LocationLogRow>(
                _unitOfWork.Connection,
                new Dapper.CommandDefinition(sql, new { Id = _locationId }, _unitOfWork.Transaction));

            foreach (var row in rows.Take(200)) Logs.Add(row);
        }
        catch
        {
            // 日志表为空/不可达时弹窗仍应可用
        }
        finally
        {
            IsLoading = false;
            EmptyText = L(WcsKeys.Message.NoData);
        }
    }

    [RelayCommand]
    private void Close() => RequestClose?.Invoke(this, EventArgs.Empty);

    public event EventHandler? RequestClose;

    private string Alias(string identifier) => _unitOfWork.Dialect.Quote(identifier);

    private string L(string key) => LanguageService?.GetString(key) ?? key;
}

/// <summary>库位日志行。</summary>
public sealed class LocationLogRow
{
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
}

/// <summary>
/// 批量新增库位弹窗。按「起止巷道 / X / Y / Z 区间」规则化生成库位编码。
/// </summary>
public partial class BatchLocationViewModel : ObservableObject, IWcsLanguageAware
{
    private readonly IRepository<WcsLocation> _repository;
    private readonly IWcsLookupService? _lookups;
    private readonly string _locationType;

    public BatchLocationViewModel(
        string locationType,
        string? warehouseCode,
        IRepository<WcsLocation> repository,
        ILanguageService? languageService = null,
        IWcsLookupService? lookups = null)
    {
        _locationType = locationType;
        _repository = repository;
        _lookups = lookups;
        LanguageService = languageService;
        WarehouseCode = warehouseCode ?? string.Empty;
    }

    public ILanguageService? LanguageService { get; }

    public string Localize(string key) => L(key);

    public string Title => _locationType == "stacker"
        ? L(WcsKeys.Action.BatchAddStacker)
        : L(WcsKeys.Action.BatchAddFourWay);

    /// <summary>库位页当前选中的仓库（用于预选下拉，用户仍可在弹窗里改）。</summary>
    public string WarehouseCode { get; }

    public ObservableCollection<WcsOption> WarehouseOptions { get; } = new();

    public ObservableCollection<WcsOption> AisleOptions { get; } = new();

    [ObservableProperty] private WcsOption? _selectedWarehouse;

    [ObservableProperty] private WcsOption? _selectedAisle;

    // 区间定义：X/Y/Z 各自起止
    [ObservableProperty] private int _xFrom = 1;
    [ObservableProperty] private int _xTo = 1;
    [ObservableProperty] private int _yFrom = 1;
    [ObservableProperty] private int _yTo = 10;
    [ObservableProperty] private int _zFrom = 1;
    [ObservableProperty] private int _zTo = 1;

    [ObservableProperty] private string _codeFormat = "{0}-{1}-{2}";

    [ObservableProperty] private int _positionOffset;

    [ObservableProperty] private string _errorMessage = string.Empty;

    [ObservableProperty] private string _previewText = string.Empty;

    /// <summary>成功创建的库位数。</summary>
    public int CreatedCount { get; private set; }

    /// <summary>因编码已存在而跳过的库位数。</summary>
    public int SkippedCount { get; private set; }

    public event EventHandler? RequestClose;

    public bool Success { get; private set; }

    [RelayCommand]
    public async Task InitializeAsync()
    {
        if (_lookups is null) return;

        var warehouses = await _lookups.GetOptionsAsync(WcsLookupKind.Warehouse);
        WarehouseOptions.Clear();
        foreach (var option in warehouses) WarehouseOptions.Add(option);

        SelectedWarehouse = WarehouseOptions.FirstOrDefault(w => w.Value == WarehouseCode)
                            ?? WarehouseOptions.FirstOrDefault();

        UpdatePreview();
    }

    partial void OnSelectedWarehouseChanged(WcsOption? value) => _ = LoadAislesAsync();

    private async Task LoadAislesAsync()
    {
        AisleOptions.Clear();

        if (_lookups is null || string.IsNullOrEmpty(SelectedWarehouse?.Value)) return;

        var aisles = await _lookups.GetOptionsAsync(WcsLookupKind.Aisle);
        foreach (var aisle in aisles.Where(a => a.Value.Length > 0)) AisleOptions.Add(aisle);

        SelectedAisle = AisleOptions.FirstOrDefault();
    }

    partial void OnXFromChanged(int value) => UpdatePreview();
    partial void OnXToChanged(int value) => UpdatePreview();
    partial void OnYFromChanged(int value) => UpdatePreview();
    partial void OnYToChanged(int value) => UpdatePreview();
    partial void OnZFromChanged(int value) => UpdatePreview();
    partial void OnZToChanged(int value) => UpdatePreview();
    partial void OnCodeFormatChanged(string value) => UpdatePreview();

    /// <summary>预览将要生成的库位编码（避免用户配错区间一次生成上万条垃圾数据）。</summary>
    private void UpdatePreview()
    {
        try
        {
            var count = Math.Max(0, XTo - XFrom + 1) * Math.Max(0, YTo - YFrom + 1) * Math.Max(0, ZTo - ZFrom + 1);
            var sample = Format(XFrom, YFrom, ZFrom);

            PreviewText = string.Format(L("Wcs.M.BatchPreviewFormat"), count, sample);
        }
        catch
        {
            PreviewText = string.Empty;
        }
    }

    private string Format(int x, int y, int z)
    {
        try
        {
            return string.Format(CodeFormat, x, y, z);
        }
        catch (FormatException)
        {
            return $"{x}-{y}-{z}";
        }
    }

    [RelayCommand]
    private async Task ConfirmAsync()
    {
        ErrorMessage = string.Empty;

        if (string.IsNullOrEmpty(SelectedWarehouse?.Value))
        {
            ErrorMessage = string.Format(L(WcsKeys.Message.RequiredMissing), L(WcsKeys.Field.Warehouse));
            return;
        }

        if (XTo < XFrom || YTo < YFrom || ZTo < ZFrom)
        {
            ErrorMessage = L("Wcs.M.RangeInvalid");
            return;
        }

        var total = (XTo - XFrom + 1) * (YTo - YFrom + 1) * (ZTo - ZFrom + 1);
        if (total > 50000)
        {
            // 上限保护：一次生成过多会让插入事务长时间占锁，现场表现为整个系统卡住
            ErrorMessage = string.Format(L("Wcs.M.BatchTooMany"), total, 50000);
            return;
        }

        try
        {
            CreatedCount = 0;
            SkippedCount = 0;

            // 已有的编码一次性读出来放进 HashSet，避免逐条 SELECT 造成 N+1 查询
            var existing = (await _repository.GetAllAsync())
                .Select(l => l.Code)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var batch = new List<WcsLocation>();

            for (var x = XFrom; x <= XTo; x++)
            for (var y = YFrom; y <= YTo; y++)
            for (var z = ZFrom; z <= ZTo; z++)
            {
                var code = Format(x, y, z);
                if (!existing.Add(code))
                {
                    SkippedCount++;
                    continue;
                }

                batch.Add(new WcsLocation
                {
                    Code = code,
                    Name = code,
                    WarehouseCode = SelectedWarehouse?.Value,
                    AisleCode = SelectedAisle?.Value,
                    AisleName = SelectedAisle?.Text,
                    X = x,
                    Y = y,
                    Z = z,
                    LocationType = _locationType,
                    UseFrequency = "c",
                });
            }

            if (batch.Count > 0)
            {
                await _repository.InsertManyAsync(batch);
                CreatedCount = batch.Count;
            }

            Success = true;
            RequestClose?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            ErrorMessage = L(WcsKeys.Message.SaveFailed) + "：" + ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        Success = false;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    private string L(string key) => LanguageService?.GetString(key) ?? key;
}
