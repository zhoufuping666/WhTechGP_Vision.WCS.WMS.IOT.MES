using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// 任务监控 → 库位日志记录。日志类页面：只读、可导出，不允许手工新增/修改。
/// </summary>
public partial class LocationLogViewModel : WcsCrudViewModel<WcsLocationLog>
{
    public LocationLogViewModel(
        IRepository<WcsLocationLog> repository,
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
            new WcsFieldDefinition("LocationCode", WcsKeys.Field.LocationCode).WithWidth(150),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).WithWidth(120),
            new WcsFieldDefinition("Content", WcsKeys.Field.Content).WithWidth(0),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(110),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
        };
    }

    protected override string TitleKey => WcsKeys.Page.LocationLog;

    protected override bool CanAdd => false;

    protected override bool CanEdit => false;

    protected override bool CanDelete => false;

    protected override bool HasWarehouseFilter => true;

    protected override string? OrderBy => $"{Q("Id")} DESC";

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
}

/// <summary>任务监控 → 站台日志。</summary>
public partial class StationLogViewModel : WcsCrudViewModel<WcsStationLog>
{
    public StationLogViewModel(
        IRepository<WcsStationLog> repository,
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
            new WcsFieldDefinition("StationCode", WcsKeys.Field.StationCode).WithWidth(150),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).WithWidth(120),
            new WcsFieldDefinition("Content", WcsKeys.Field.Content).WithWidth(0),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(110),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
        };
    }

    protected override string TitleKey => WcsKeys.Page.StationLog;

    protected override bool CanAdd => false;

    protected override bool CanEdit => false;

    protected override bool CanDelete => false;

    protected override bool HasWarehouseFilter => true;

    protected override string? OrderBy => $"{Q("Id")} DESC";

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
}

/// <summary>
/// 任务监控 → 托盘记录。原型用时间线形式展示同一托盘的流转次序，
/// 这里仍走统一列表（按托盘编码 + 序号排序），但额外提供一个按托盘聚焦的筛选入口。
/// </summary>
public partial class PalletRecordViewModel : WcsCrudViewModel<WcsPalletRecord>
{
    /// <summary>按托盘编码聚焦（可空 = 全部）。</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private string _palletFilter = string.Empty;

    public PalletRecordViewModel(
        IRepository<WcsPalletRecord> repository,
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
            new WcsFieldDefinition("PalletCode", WcsKeys.Field.PalletCode).WithWidth(150),
            new WcsFieldDefinition("Sequence", WcsKeys.Field.Sequence, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("LocationCode", WcsKeys.Field.LocationCode).WithWidth(140),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).WithWidth(120),
            new WcsFieldDefinition("Content", WcsKeys.Field.Content).WithWidth(0),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
        };
    }

    protected override string TitleKey => WcsKeys.Page.PalletRecord;

    protected override bool CanAdd => false;

    protected override bool CanEdit => false;

    protected override bool CanDelete => false;

    /// <summary>托盘编码按升序、同托盘内按序号排——这样时间线读下来是连贯的。</summary>
    protected override string? OrderBy => $"{Q("PalletCode")} ASC, {Q("Sequence")} ASC";

    protected override string? BuildWhere(out object? parameters)
    {
        var pallet = PalletFilter?.Trim();

        if (string.IsNullOrEmpty(pallet))
        {
            parameters = null;
            return null;
        }

        parameters = new { Pallet = pallet };
        return $"{Q("PalletCode")} = @Pallet";
    }

    partial void OnPalletFilterChanged(string value)
    {
        PageIndex = 1;
        _ = LoadAsync();
    }
}

/// <summary>
/// 任务监控 → WCS 任务（活动任务）。
/// <para>
/// 原型会定时刷新这一页。这里不引入 DispatcherTimer：定时器在停靠面板里会随每次
/// 切页累积（视图被缓存但 Loaded 不再触发），最后变成多个定时器疯狂打库。
/// 改成由用户点「刷新」驱动，行为可预期，也不会在无人值守时持续占用数据库连接。
/// </para>
/// </summary>
public partial class WcsTaskViewModel : WcsCrudViewModel<WcsTask>
{
    public WcsTaskViewModel(
        IRepository<WcsTask> repository,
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
            new WcsFieldDefinition("TaskNo", WcsKeys.Field.TaskNo).WithWidth(140),
            new WcsFieldDefinition("WmsTaskNo", WcsKeys.Field.WmsTaskNo).WithWidth(140),
            new WcsFieldDefinition("TaskStatus", WcsKeys.Field.TaskStatus, WcsEditorKind.Integer).WithWidth(110),
            new WcsFieldDefinition("WarehouseName", WcsKeys.Field.Warehouse).WithWidth(120),
            new WcsFieldDefinition("TaskTypeName", WcsKeys.Field.TaskType).WithWidth(160),
            new WcsFieldDefinition("PalletCode", WcsKeys.Field.PalletCode).WithWidth(140),
            new WcsFieldDefinition("PalletTypeName", WcsKeys.Field.PalletType).WithWidth(120),
            new WcsFieldDefinition("FromLocation", WcsKeys.Field.FromLocation).WithWidth(140),
            new WcsFieldDefinition("ToLocation", WcsKeys.Field.ToLocation).WithWidth(140),
            new WcsFieldDefinition("VehicleName", WcsKeys.Field.Vehicle).WithWidth(120),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
            new WcsFieldDefinition("FinishedAt", WcsKeys.Field.FinishedAt, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).WithWidth(200),
        };

        // 日志/任务类页面只读：任务下发由业务链路产生，人工改状态只会让现场数据与设备实际不符
        ExtraActions.Add(new WcsToolAction
        {
            Key = "detail",
            LabelKey = L(WcsKeys.Action.Detail),
            Icon = "TextBoxSearch",
            RequiresSelection = true,
            Command = ShowDetailCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.WcsTask;

    protected override bool CanAdd => false;

    protected override bool CanEdit => false;

    protected override bool CanDelete => false;

    protected override bool HasWarehouseFilter => true;

    protected override string? OrderBy => $"{Q("Id")} DESC";

    protected override string? BuildWhere(out object? parameters)
    {
        var warehouse = WarehouseFilter?.Value;
        var clauses = new List<string>();

        // 活动任务 = 未归档
        clauses.Add($"{Q("IsHistory")} = 0");

        if (!string.IsNullOrEmpty(warehouse))
            clauses.Add($"{Q("WarehouseCode")} = @Warehouse");

        parameters = string.IsNullOrEmpty(warehouse) ? null : new { Warehouse = warehouse };
        return string.Join(" AND ", clauses);
    }
}

/// <summary>任务监控 → 历史任务（与 WCS 任务同表，IsHistory = 1）。</summary>
public partial class HistoryTaskViewModel : WcsCrudViewModel<WcsTask>
{
    public HistoryTaskViewModel(
        IRepository<WcsTask> repository,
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
            new WcsFieldDefinition("TaskNo", WcsKeys.Field.TaskNo).WithWidth(140),
            new WcsFieldDefinition("WmsTaskNo", WcsKeys.Field.WmsTaskNo).WithWidth(140),
            new WcsFieldDefinition("TaskStatus", WcsKeys.Field.TaskStatus, WcsEditorKind.Integer).WithWidth(110),
            new WcsFieldDefinition("WarehouseName", WcsKeys.Field.Warehouse).WithWidth(120),
            new WcsFieldDefinition("TaskTypeName", WcsKeys.Field.TaskType).WithWidth(160),
            new WcsFieldDefinition("PalletCode", WcsKeys.Field.PalletCode).WithWidth(140),
            new WcsFieldDefinition("FromLocation", WcsKeys.Field.FromLocation).WithWidth(140),
            new WcsFieldDefinition("ToLocation", WcsKeys.Field.ToLocation).WithWidth(140),
            new WcsFieldDefinition("VehicleName", WcsKeys.Field.Vehicle).WithWidth(120),
            new WcsFieldDefinition("FinishedAt", WcsKeys.Field.FinishedAt, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).WithWidth(200),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "detail",
            LabelKey = L(WcsKeys.Action.Detail),
            Icon = "TextBoxSearch",
            RequiresSelection = true,
            Command = ShowDetailCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.HistoryTask;

    protected override bool CanAdd => false;

    protected override bool CanEdit => false;

    protected override bool CanDelete => false;

    protected override bool HasWarehouseFilter => true;

    protected override string? OrderBy => $"{Q("FinishedAt")} DESC";

    protected override string? BuildWhere(out object? parameters)
    {
        var warehouse = WarehouseFilter?.Value;
        var clauses = new List<string> { $"{Q("IsHistory")} = 1" };

        if (!string.IsNullOrEmpty(warehouse))
            clauses.Add($"{Q("WarehouseCode")} = @Warehouse");

        parameters = string.IsNullOrEmpty(warehouse) ? null : new { Warehouse = warehouse };
        return string.Join(" AND ", clauses);
    }
}

/// <summary>任务监控 → 设备回传。</summary>
public partial class DeviceReturnViewModel : WcsCrudViewModel<WcsDeviceReturn>
{
    public DeviceReturnViewModel(
        IRepository<WcsDeviceReturn> repository,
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
            new WcsFieldDefinition("DeviceTaskCode", WcsKeys.Field.DeviceTaskCode).WithWidth(160),
            new WcsFieldDefinition("Status", WcsKeys.Field.Status).WithWidth(130),
            new WcsFieldDefinition("DeviceName", WcsKeys.Field.DeviceName).WithWidth(140),
            new WcsFieldDefinition("ReturnType", WcsKeys.Field.ReturnType).WithWidth(130),
            new WcsFieldDefinition("CurrentPosition", WcsKeys.Field.CurrentPosition).WithWidth(150),
            new WcsFieldDefinition("ReturnTime", WcsKeys.Field.ReturnTime, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
            new WcsFieldDefinition("PayloadData", WcsKeys.Field.PayloadData, WcsEditorKind.Multiline).WithWidth(260),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "detail",
            LabelKey = L(WcsKeys.Action.Detail),
            Icon = "TextBoxSearch",
            RequiresSelection = true,
            Command = ShowDetailCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.DeviceReturn;

    protected override bool CanAdd => false;

    protected override bool CanEdit => false;

    protected override bool CanDelete => true;

    protected override string? OrderBy => $"{Q("Id")} DESC";
}

/// <summary>
/// 任务监控 → 接口记录。
/// <para>
/// 工具栏比常规页多一个「重新发送」：接口没通或对端超时导致报文失败时，
/// 现场需要原样重发一次，而不是让上游重新走一遍业务流程。
/// </para>
/// </summary>
public partial class InterfaceRecordViewModel : WcsCrudViewModel<WcsInterfaceRecord>
{
    public InterfaceRecordViewModel(
        IRepository<WcsInterfaceRecord> repository,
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
            new WcsFieldDefinition("InterfaceName", WcsKeys.Field.InterfaceName).WithWidth(180),
            new WcsFieldDefinition("InterfacePath", WcsKeys.Field.InterfacePath).WithWidth(220),
            new WcsFieldDefinition("Sender", WcsKeys.Field.Sender).WithWidth(110),
            new WcsFieldDefinition("Receiver", WcsKeys.Field.Receiver).WithWidth(110),
            new WcsFieldDefinition("SendStatus", WcsKeys.Field.SendStatus, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("SendCount", WcsKeys.Field.SendCount, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("SendTime", WcsKeys.Field.SendTime, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
            new WcsFieldDefinition("EndTime", WcsKeys.Field.EndTime, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
            new WcsFieldDefinition("SendResult", WcsKeys.Field.SendResult).WithWidth(200),
            new WcsFieldDefinition("RequestBody", WcsKeys.Field.RequestBody, WcsEditorKind.Multiline).WithWidth(280),
            new WcsFieldDefinition("ResponseBody", WcsKeys.Field.ResponseBody, WcsEditorKind.Multiline).WithWidth(280),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "detail",
            LabelKey = L(WcsKeys.Action.Detail),
            Icon = "TextBoxSearch",
            RequiresSelection = true,
            Command = ShowDetailCommand,
        });

        ExtraActions.Add(new WcsToolAction
        {
            Key = "resend",
            LabelKey = L(WcsKeys.Action.Resend),
            Icon = "SendOutline",
            RequiresSelection = true,
            Command = ResendCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.InterfaceRecord;

    protected override bool CanAdd => false;

    protected override bool CanEdit => false;

    protected override bool CanDelete => true;

    protected override string? OrderBy => $"{Q("Id")} DESC";

    /// <summary>
    /// 「重新发送」。
    /// <para>
    /// 这里只做状态复位与次数累加，真正的报文重发由 WCS 通讯服务在下一轮扫描时按
    /// <c>SendStatus = 0 且 SendCount 未超限</c> 的条件捡起。
    /// 直接在 UI 线程发 HTTP 会把界面卡住（对端超时可能几十秒），也会让通讯链路出现两个发送方。
    /// </para>
    /// </summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task ResendAsync()
    {
        var target = SelectedRow?.Entity;
        if (target is null)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        if (string.IsNullOrWhiteSpace(target.InterfacePath))
        {
            StatusMessage = L(WcsKeys.Message.ResendNoPath);
            return;
        }

        try
        {
            IsLoading = true;

            target.SendStatus = 0;
            target.SendCount += 1;
            target.SendResult = L(WcsKeys.Message.ResendQueued);
            target.EndTime = null;

            await Repository.UpdateAsync(target);

            StatusMessage = string.Format(L(WcsKeys.Message.ResendDone), target.InterfaceName ?? target.Id.ToString());
            await WriteLogAsync("Info", $"{L(TitleKey)} - {L(WcsKeys.Action.Resend)} {target.InterfacePath}");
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
}
