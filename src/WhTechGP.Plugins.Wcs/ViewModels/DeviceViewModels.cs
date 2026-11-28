using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>设备管理 → 设备设置（通讯参数与运行状态）。</summary>
public partial class DeviceSettingViewModel : WcsCrudViewModel<WcsDevice>
{
    public DeviceSettingViewModel(
        IRepository<WcsDevice> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.DeviceCode).Required().WithWidth(130),
            new WcsFieldDefinition("Name", WcsKeys.Field.DeviceName).Required().WithWidth(150),
            new WcsFieldDefinition("DeviceType", WcsKeys.Field.DeviceType, WcsEditorKind.Combo)
                .WithOption("拆垛机", "拆垛机", "Wcs.V.DeviceStacker")
                .WithOption("扫码器", "扫码器", "Wcs.V.DeviceScanner")
                .WithOption("输送线", "输送线", "Wcs.V.DeviceConveyor")
                .WithOption("RGV", "RGV", "Wcs.V.DeviceRgv")
                .WithOption("站台", "站台", "Wcs.V.DeviceStation")
                .WithOption("提升机", "提升机", "Wcs.V.DeviceHoist")
                .WithOption("四向车", "四向车", "Wcs.V.DeviceCar")
                .WithWidth(130),
            new WcsFieldDefinition("Protocol", WcsKeys.Field.Protocol, WcsEditorKind.Combo)
                .WithOption("s7", "S7", "Wcs.V.ProtocolS7")
                .WithOption("modbusTcp", "Modbus TCP", "Wcs.V.ProtocolModbus")
                .WithOption("opcUa", "OPC UA", "Wcs.V.ProtocolOpcUa")
                .WithWidth(140),
            new WcsFieldDefinition("S7Type", WcsKeys.Field.S7Type, WcsEditorKind.Combo)
                .WithOption("S1500", "S1500", "Wcs.V.S7S1500")
                .WithOption("S1200", "S1200", "Wcs.V.S7S1200")
                .WithOption("none", "无", WcsKeys.Value.None)
                .WithWidth(120),
            new WcsFieldDefinition("Host", WcsKeys.Field.Host).WithWidth(150),
            new WcsFieldDefinition("Port", WcsKeys.Field.Port, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("IsOnline", WcsKeys.Field.Online, WcsEditorKind.Boolean)
                .ReadOnlyField().WithWidth(100),
            new WcsFieldDefinition("RunStatus", WcsKeys.Field.RunStatus, WcsEditorKind.Combo)
                .WithOption("空闲", "空闲", WcsKeys.Value.Idle)
                .WithOption("运行", "运行", WcsKeys.Value.Running)
                .WithOption("故障", "故障", WcsKeys.Value.Fault)
                .WithWidth(110),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.DeviceSetting;

    protected override string? OrderBy => $"{Q("Code")} ASC";
}

/// <summary>
/// 设备管理 → 设备属性（设备控制中心 / 数据通信监控 / 数据管理）。
/// <para>
/// 原型把这一页做成三个 Tab：控制中心（看板）、通信监控（实时值）、数据管理（属性表）。
/// 这里把三者合并到一页：顶部一段设备状态看板 + 按设备类型筛选 + 属性表，
/// 因为现场真正的操作路径是「先框定设备 → 再看/写它的属性」，
/// 拆成三个 Tab 只会让用户在筛选条件之间反复切换。
/// </para>
/// <para>
/// 工具栏额外提供「批量写入」「批量读取」：调试阶段常常要一次给一组属性赋值或取值。
/// </para>
/// </summary>
public partial class DevicePropertyViewModel : WcsCrudViewModel<WcsDeviceProperty>
{
    /// <summary>按设备编码筛选（可空 = 全部）。</summary>
    [ObservableProperty] private string _deviceFilter = string.Empty;

    /// <summary>按数据类型方向筛选：R / W / RW（可空 = 全部）。</summary>
    [ObservableProperty] private WcsOption? _directionFilter;

    /// <summary>方向筛选候选。</summary>
    public ObservableCollection<WcsOption> DirectionOptions { get; } = new();

    // ---------------------------------------------------------------- 设备控制中心看板

    /// <summary>设备总数。</summary>
    [ObservableProperty] private int _deviceCount;

    /// <summary>在线设备数。</summary>
    [ObservableProperty] private int _onlineDeviceCount;

    /// <summary>故障设备数。</summary>
    [ObservableProperty] private int _faultDeviceCount;

    /// <summary>属性总数。</summary>
    [ObservableProperty] private int _propertyCount;

    /// <summary>看板数据文本（如「12 / 14 在线」）。</summary>
    public string OnlineText => $"{OnlineDeviceCount} / {DeviceCount}";

    partial void OnDeviceCountChanged(int value) => OnPropertyChanged(nameof(OnlineText));

    partial void OnOnlineDeviceCountChanged(int value) => OnPropertyChanged(nameof(OnlineText));

    public DevicePropertyViewModel(
        IRepository<WcsDeviceProperty> repository,
        IRepository<WcsDevice> deviceRepository,
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        ILogService? logService = null,
        IWcsLookupService? lookups = null)
        : base(repository, serviceProvider, unitOfWork, languageService, logService, lookups)
    {
        _deviceRepository = deviceRepository;

        Fields = new List<WcsFieldDefinition>
        {
            new WcsFieldDefinition("Id", WcsKeys.Field.Id, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(70),
            new WcsFieldDefinition("Code", WcsKeys.Field.Code).Required().WithWidth(130),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(150),
            new WcsFieldDefinition("DeviceCode", WcsKeys.Field.Device, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Device).WithWidth(130),
            new WcsFieldDefinition("DeviceName", WcsKeys.Field.DeviceName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(130),
            new WcsFieldDefinition("Address", WcsKeys.Field.Address).WithWidth(140),
            new WcsFieldDefinition("Direction", WcsKeys.Field.Direction, WcsEditorKind.Combo)
                .WithOption("R", "R", WcsKeys.Value.ReadOnly)
                .WithOption("W", "W", WcsKeys.Value.WriteOnly)
                .WithOption("RW", "RW", WcsKeys.Value.ReadWrite)
                .WithWidth(110),
            new WcsFieldDefinition("S7DataType", WcsKeys.Field.S7DataType).WithWidth(120),
            new WcsFieldDefinition("ModbusDataType", WcsKeys.Field.ModbusDataType).WithWidth(130),
            new WcsFieldDefinition("PlcDataType", WcsKeys.Field.PlcDataType).WithWidth(120),
            new WcsFieldDefinition("JavaDataType", WcsKeys.Field.JavaDataType).WithWidth(120),
            new WcsFieldDefinition("Length", WcsKeys.Field.Length, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("ReadValue", WcsKeys.Field.ReadValue).WithWidth(150),
            new WcsFieldDefinition("ReadTime", WcsKeys.Field.ReadTime, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
            new WcsFieldDefinition("WriteValue", WcsKeys.Field.WriteValue).WithWidth(150),
            new WcsFieldDefinition("WriteTime", WcsKeys.Field.WriteTime, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "batchWrite",
            LabelKey = L(WcsKeys.Action.BatchWrite),
            Icon = "DatabaseExport",
            Command = BatchWriteCommand,
        });

        ExtraActions.Add(new WcsToolAction
        {
            Key = "batchRead",
            LabelKey = L(WcsKeys.Action.BatchRead),
            Icon = "DatabaseImport",
            Command = BatchReadCommand,
        });

        BuildDirectionOptions();
    }

    private readonly IRepository<WcsDevice> _deviceRepository;

    protected override string TitleKey => WcsKeys.Page.DeviceProperty;

    protected override string? OrderBy => $"{Q("DeviceCode")} ASC, {Q("Code")} ASC";

    public override async Task InitializeAsync()
    {
        await RefreshBoardAsync();
        await base.InitializeAsync();
    }

    /// <summary>设备筛选（纯条件表达式）。</summary>
    protected override string? BuildWhere(out object? parameters)
    {
        var clauses = new List<string>();

        if (!string.IsNullOrWhiteSpace(DeviceFilter))
            clauses.Add($"{Q("DeviceCode")} = @Device");

        if (!string.IsNullOrEmpty(DirectionFilter?.Value))
            clauses.Add($"{Q("Direction")} = @Direction");

        if (clauses.Count == 0)
        {
            parameters = null;
            return null;
        }

        parameters = new
        {
            Device = DeviceFilter?.Trim(),
            Direction = DirectionFilter?.Value,
        };

        return string.Join(" AND ", clauses);
    }

    partial void OnDeviceFilterChanged(string value)
    {
        PageIndex = 1;
        _ = LoadAsync();
    }

    partial void OnDirectionFilterChanged(WcsOption? value)
    {
        PageIndex = 1;
        _ = LoadAsync();
    }

    private void BuildDirectionOptions()
    {
        DirectionOptions.Clear();
        DirectionOptions.Add(new WcsOption(string.Empty, L(WcsKeys.Message.AllDirections)));
        DirectionOptions.Add(new WcsOption("R", L(WcsKeys.Value.ReadOnly)));
        DirectionOptions.Add(new WcsOption("W", L(WcsKeys.Value.WriteOnly)));
        DirectionOptions.Add(new WcsOption("RW", L(WcsKeys.Value.ReadWrite)));
        DirectionFilter = DirectionOptions[0];
    }

    /// <summary>刷新顶部设备看板。</summary>
    private async Task RefreshBoardAsync()
    {
        try
        {
            var devices = (await _deviceRepository.GetAllAsync()).ToList();

            DeviceCount = devices.Count;
            OnlineDeviceCount = devices.Count(d => d.IsOnline);
            FaultDeviceCount = devices.Count(d => d.RunStatus == "故障");
            PropertyCount = (int)TotalCount;
        }
        catch
        {
            // 看板失败不影响属性列表
        }
    }

    /// <summary>
    /// 「批量写入」：把列表里所有 <c>WriteValue</c> 非空的属性一次性下发给设备。
    /// <para>
    /// 只做「标脏」——把 <c>WriteTime</c> 置空表示「待写入」，由通讯服务扫描后实际下发。
    /// 在 UI 线程直接读写 PLC 会阻塞界面（单点超时就是几秒），也会与通讯线程抢同一路连接。
    /// </para>
    /// </summary>
    [RelayCommand]
    private async Task BatchWriteAsync()
    {
        var targets = Rows
            .Where(r => !string.IsNullOrWhiteSpace(r.Entity.WriteValue))
            .Select(r => r.Entity)
            .ToList();

        if (targets.Count == 0)
        {
            StatusMessage = L(WcsKeys.Message.BatchWriteNone);
            return;
        }

        // 统一走 WcsWindowHelper：自检/自动化下会被抑制，避免模态框挂死 UI 线程
        var confirm = WcsWindowHelper.ShowMessage(
            string.Format(L(WcsKeys.Message.BatchWriteConfirm), targets.Count),
            L(TitleKey),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (confirm != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            IsLoading = true;

            var updated = 0;
            foreach (var property in targets)
            {
                // WriteTime 清空 = 该属性处于「待写入」状态，通讯服务据此下发
                property.WriteTime = null;
                await Repository.UpdateAsync(property);
                updated++;
            }

            StatusMessage = string.Format(L(WcsKeys.Message.BatchWriteDone), updated);
            await WriteLogAsync("Info", $"{L(TitleKey)} - {L(WcsKeys.Action.BatchWrite)} x{updated}");
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.SaveFailed) + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>「批量读取」：请求刷新当前筛选范围内所有属性的实时值（同样交给通讯服务执行）。</summary>
    [RelayCommand]
    private async Task BatchReadAsync()
    {
        var targets = Rows.Where(r => r.IsMatch).Select(r => r.Entity).ToList();

        if (targets.Count == 0)
        {
            StatusMessage = L(WcsKeys.Message.NoData);
            return;
        }

        try
        {
            IsLoading = true;

            var updated = 0;
            foreach (var property in targets)
            {
                // ReadTime 清空 = 该属性处于「待读取」状态
                property.ReadTime = null;
                await Repository.UpdateAsync(property);
                updated++;
            }

            StatusMessage = string.Format(L(WcsKeys.Message.BatchReadDone), updated);
            await WriteLogAsync("Info", $"{L(TitleKey)} - {L(WcsKeys.Action.BatchRead)} x{updated}");
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.SaveFailed) + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    protected override void OnLanguageChangedCore()
    {
        BuildDirectionOptions();
        OnPropertyChanged(nameof(OnlineText));
    }
}
