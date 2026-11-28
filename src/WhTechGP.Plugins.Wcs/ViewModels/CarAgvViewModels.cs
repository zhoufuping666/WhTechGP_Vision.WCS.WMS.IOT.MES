using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>四向车AGV → 车型号。</summary>
public partial class CarModelViewModel : WcsCrudViewModel<WcsCarModel>
{
    public CarModelViewModel(
        IRepository<WcsCarModel> repository,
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
            new WcsFieldDefinition("Brand", WcsKeys.Field.Brand).WithWidth(140),
            new WcsFieldDefinition("Model", WcsKeys.Field.Model).Required().WithWidth(160),
            new WcsFieldDefinition("MaxSpeed", WcsKeys.Field.MaxSpeed, WcsEditorKind.Decimal).WithWidth(120),
            new WcsFieldDefinition("LoadCapacity", WcsKeys.Field.LoadCapacity, WcsEditorKind.Decimal).WithWidth(120),
            new WcsFieldDefinition("MinChargePower", WcsKeys.Field.MinChargePower, WcsEditorKind.Decimal).WithWidth(130),
            new WcsFieldDefinition("IdleChargePower", WcsKeys.Field.IdleChargePower, WcsEditorKind.Decimal).WithWidth(130),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.CarModel;
}

/// <summary>四向车AGV → 提升机。</summary>
public partial class HoistViewModel : WcsCrudViewModel<WcsHoist>
{
    public HoistViewModel(
        IRepository<WcsHoist> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.Code).Required().WithWidth(120),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(150),
            new WcsFieldDefinition("DeviceModel", WcsKeys.Field.DeviceModel).WithWidth(140),
            new WcsFieldDefinition("DevicePosition", WcsKeys.Field.DevicePosition).WithWidth(140),
            new WcsFieldDefinition("DockPosition", WcsKeys.Field.DockPosition).WithWidth(140),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).WithWidth(120),
            new WcsFieldDefinition("WarehouseName", WcsKeys.Field.WarehouseName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(130),
            new WcsFieldDefinition("CurrentStatus", WcsKeys.Field.CurrentStatus, WcsEditorKind.Combo)
                .WithOption("空闲", "空闲", WcsKeys.Value.Idle)
                .WithOption("运行中", "运行中", WcsKeys.Value.Running)
                .WithOption("维护中", "维护中", WcsKeys.Value.Maintenance)
                .WithWidth(120),
            new WcsFieldDefinition("CurrentFloor", WcsKeys.Field.CurrentFloor, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("TargetFloor", WcsKeys.Field.TargetFloor, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("RunDirection", WcsKeys.Field.RunDirection, WcsEditorKind.Combo)
                .WithOption("上行", "上行", WcsKeys.Value.Up)
                .WithOption("下行", "下行", WcsKeys.Value.Down)
                .WithOption("停止", "停止", WcsKeys.Value.Stop)
                .WithWidth(110),
            new WcsFieldDefinition("LoadStatus", WcsKeys.Field.LoadStatus, WcsEditorKind.Combo)
                .WithOption("空载", "空载", WcsKeys.Value.Empty)
                .WithOption("满载", "满载", WcsKeys.Value.Full)
                .WithWidth(110),
            new WcsFieldDefinition("CurrentTaskId", WcsKeys.Field.CurrentTaskId).WithWidth(140),
            new WcsFieldDefinition("TotalRunHours", WcsKeys.Field.TotalRunHours, WcsEditorKind.Decimal).WithWidth(120),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Hoist;

    protected override string? OrderBy => $"{Q("Code")} ASC";
}

/// <summary>四向车AGV → RcsCarHandle（外部 RCS 系统的车辆句柄映射）。</summary>
public partial class RcsCarHandleViewModel : WcsCrudViewModel<WcsRcsCarHandle>
{
    public RcsCarHandleViewModel(
        IRepository<WcsRcsCarHandle> repository,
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
            new WcsFieldDefinition("CarCode", WcsKeys.Field.CarCode, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Car).WithWidth(150),
            new WcsFieldDefinition("HandleValue", WcsKeys.Field.HandleValue).WithWidth(200),
            new WcsFieldDefinition("Status", WcsKeys.Field.Status).WithWidth(140),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).WithWidth(240),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.RcsCarHandle;
}

/// <summary>
/// 四向车AGV → 四向车AGV。工具栏比常规页多一个「修改位置」。
/// </summary>
public partial class CarViewModel : WcsCrudViewModel<WcsCar>
{
    public CarViewModel(
        IRepository<WcsCar> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.Code).Required().WithWidth(120),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(130),
            new WcsFieldDefinition("CarType", WcsKeys.Field.CarType, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.CarModel).WithWidth(140),
            new WcsFieldDefinition("IsOnline", WcsKeys.Field.Online, WcsEditorKind.Boolean)
                .ReadOnlyField().WithWidth(100),
            new WcsFieldDefinition("CurrentPosition", WcsKeys.Field.CurrentPosition).WithWidth(150),
            new WcsFieldDefinition("TargetPosition", WcsKeys.Field.TargetPosition).WithWidth(150),
            new WcsFieldDefinition("Battery", WcsKeys.Field.Battery, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("IsCharging", WcsKeys.Field.Charging, WcsEditorKind.Boolean)
                .ReadOnlyField().WithWidth(100),
            new WcsFieldDefinition("LoadStatus", WcsKeys.Field.LoadStatus, WcsEditorKind.Combo)
                .WithOption("空载", "空载", WcsKeys.Value.Empty)
                .WithOption("满载", "满载", WcsKeys.Value.Full)
                .WithWidth(110),
            new WcsFieldDefinition("TaskStatus", WcsKeys.Field.Status, WcsEditorKind.Combo)
                .WithOption("空闲", "空闲", WcsKeys.Value.Idle)
                .WithOption("执行中", "执行中", WcsKeys.Value.Executing)
                .WithWidth(110),
            new WcsFieldDefinition("IsDisabled", WcsKeys.Field.Disabled, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "move",
            LabelKey = L(WcsKeys.Action.MovePosition),
            Icon = "MapMarkerRadius",
            RequiresSelection = true,
            Command = MovePositionCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.Car;

    protected override string? OrderBy => $"{Q("Code")} ASC";

    /// <summary>
    /// 「修改位置」：手工校正车辆的当前位置。
    /// <para>
    /// 现场用途：车在巷道里被人工挪动或定位丢步后，当前位置会与系统记录不一致，
    /// 此时必须人工把位置改回来，否则后续任务的起点会算错。
    /// 这个操作会直接影响调度，所以走独立弹窗并要求二次确认。
    /// </para>
    /// </summary>
    [RelayCommand]
    private void MovePosition()
    {
        var target = SelectedRow?.Entity;
        if (target is null)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        // 只传业务参数；ILanguageService / IWcsLookupService 交给容器解析
        var vm = ActivatorUtilities.CreateInstance<CarPositionViewModel>(
            ServiceProvider, target, Repository);

        var window = ActivatorUtilities.CreateInstance<Views.CarPositionDialog>(ServiceProvider, vm);
        WcsWindowHelper.SafeSetOwner(window);

        if (WcsWindowHelper.ShowDialogSafe(window) == true)
        {
            StatusMessage = L(WcsKeys.Message.Saved);
            _ = LoadAsync();
        }
    }
}

/// <summary>四向车AGV → 充电桩。</summary>
public partial class ChargerViewModel : WcsCrudViewModel<WcsCharger>
{
    public ChargerViewModel(
        IRepository<WcsCharger> repository,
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
            new WcsFieldDefinition("PositionId", WcsKeys.Field.PositionId).WithWidth(150),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).WithWidth(120),
            new WcsFieldDefinition("CarType", WcsKeys.Field.CarType, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.CarModel).WithWidth(140),
            new WcsFieldDefinition("CurrentCar", WcsKeys.Field.CurrentCar, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Car).WithWidth(140),
            new WcsFieldDefinition("IsDisabled", WcsKeys.Field.Disabled, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Charger;

    protected override string? OrderBy => $"{Q("Code")} ASC";
}

/// <summary>「修改位置」弹窗 ViewModel。</summary>
public partial class CarPositionViewModel : ObservableObject, IWcsLanguageAware
{
    private readonly WcsCar _car;
    private readonly IRepository<WcsCar> _repository;
    private readonly IWcsLookupService? _lookups;

    public CarPositionViewModel(
        WcsCar car,
        IRepository<WcsCar> repository,
        ILanguageService? languageService = null,
        IWcsLookupService? lookups = null)
    {
        _car = car;
        _repository = repository;
        _lookups = lookups;
        LanguageService = languageService;

        CarCode = car.Code;
        Name = car.Name;
        CurrentPosition = car.CurrentPosition ?? string.Empty;
        TargetPosition = car.TargetPosition ?? string.Empty;
        OriginalPosition = car.CurrentPosition ?? "-";
    }

    public ILanguageService? LanguageService { get; }

    public string Localize(string key) => L(key);

    public string Title => $"{L(WcsKeys.Action.MovePosition)} - {CarCode}";

    public string CarCode { get; }

    public string Name { get; }

    /// <summary>改前的原始位置，展示出来让操作员知道正在把哪台车从哪挪到哪。</summary>
    public string OriginalPosition { get; }

    [ObservableProperty] private string _currentPosition = string.Empty;

    [ObservableProperty] private string _targetPosition = string.Empty;

    [ObservableProperty] private string _errorMessage = string.Empty;

    /// <summary>库位候选（手工输入更常见，所以是可选的下拉而非强制选择）。</summary>
    public System.Collections.ObjectModel.ObservableCollection<WcsOption> LocationOptions { get; } = new();

    [ObservableProperty] private WcsOption? _selectedLocation;

    public event EventHandler? RequestClose;

    public bool Success { get; private set; }

    [RelayCommand]
    public async Task InitializeAsync()
    {
        if (_lookups is null) return;

        var locations = await _lookups.GetOptionsAsync(WcsLookupKind.Location);
        LocationOptions.Clear();
        foreach (var option in locations) LocationOptions.Add(option);
    }

    partial void OnSelectedLocationChanged(WcsOption? value)
    {
        if (value is not null) CurrentPosition = value.Value;
    }

    [RelayCommand]
    private async Task ConfirmAsync()
    {
        ErrorMessage = string.Empty;

        var position = CurrentPosition?.Trim();
        if (string.IsNullOrEmpty(position))
        {
            ErrorMessage = string.Format(L(WcsKeys.Message.RequiredMissing), L(WcsKeys.Field.CurrentPosition));
            return;
        }

        // 改车位置会立刻影响调度，必须让操作员明确知道改的是哪台车、从哪改到哪。
        // 统一走 WcsWindowHelper：自检/自动化下会被抑制，避免模态框把 UI 线程挂死。
        var confirm = WcsWindowHelper.ShowMessage(
            string.Format(L(WcsKeys.Message.MovePositionConfirm), CarCode, OriginalPosition ?? "-", position),
            L(Title),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (confirm != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            _car.CurrentPosition = position;
            _car.TargetPosition = string.IsNullOrWhiteSpace(TargetPosition) ? null : TargetPosition.Trim();

            await _repository.UpdateAsync(_car);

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
