using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// 基础信息 → 托盘类型。
/// </summary>
public partial class PalletTypeViewModel : WcsCrudViewModel<WcsPalletType>
{
    public PalletTypeViewModel(
        IRepository<WcsPalletType> repository,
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
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(160),
            new WcsFieldDefinition("PalletWeight", WcsKeys.Field.PalletWeight, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("LoadCapacity", WcsKeys.Field.LoadCapacity, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Length", WcsKeys.Field.PalletLength, WcsEditorKind.Decimal).WithWidth(90),
            new WcsFieldDefinition("Width", WcsKeys.Field.PalletWidth, WcsEditorKind.Decimal).WithWidth(90),
            new WcsFieldDefinition("Height", WcsKeys.Field.PalletHeight, WcsEditorKind.Decimal).WithWidth(90),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.PalletType;

    protected override string? OrderBy => $"{Q("Code")} ASC";
}

/// <summary>
/// 基础信息 → 托盘信息。支持「导入」：现场托盘动辄成百上千条，手工录入不现实。
/// </summary>
public partial class PalletViewModel : WcsCrudViewModel<WcsPallet>
{
    public PalletViewModel(
        IRepository<WcsPallet> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.PalletCode).Required().WithWidth(140),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).WithWidth(130),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).WithWidth(120),
            new WcsFieldDefinition("CurrentPosition", WcsKeys.Field.CurrentPosition).WithWidth(140),
            new WcsFieldDefinition("TypeCode", WcsKeys.Field.PalletType, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.PalletType).WithWidth(120),
            new WcsFieldDefinition("TypeName", WcsKeys.Field.PalletTypeName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(120),
            new WcsFieldDefinition("ParentPalletCode", WcsKeys.Field.ParentPallet).WithWidth(130),
            new WcsFieldDefinition("HasGoods", WcsKeys.Field.HasGoods, WcsEditorKind.Boolean).WithWidth(90),
            new WcsFieldDefinition("PalletStatus", WcsKeys.Field.PalletStatus, WcsEditorKind.Combo)
                .WithOption("0", "在库", WcsKeys.Value.InStock)
                .WithOption("1", "出库", WcsKeys.Value.OutStock)
                .WithOption("2", "锁定", WcsKeys.Value.Locked)
                .WithWidth(100),
            new WcsFieldDefinition("Weight", WcsKeys.Field.Weight, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Pallet;

    protected override bool CanImport => true;

    protected override bool HasWarehouseFilter => true;

    protected override string? OrderBy => $"{Q("Code")} ASC";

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
/// 基础信息 → 扫码器。工具栏比常规页多一个「恢复」（把最近扫描值与处理状态复位）。
/// </summary>
public partial class ScannerViewModel : WcsCrudViewModel<WcsScanner>
{
    public ScannerViewModel(
        IRepository<WcsScanner> repository,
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
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).WithWidth(140),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).WithWidth(120),
            new WcsFieldDefinition("WarehouseName", WcsKeys.Field.WarehouseName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(130),
            new WcsFieldDefinition("LocationCode", WcsKeys.Field.LocationCode).WithWidth(130),
            new WcsFieldDefinition("ScanValue", WcsKeys.Field.ScanValue).WithWidth(150),
            new WcsFieldDefinition("RequestDestination", WcsKeys.Field.RequestDestination).WithWidth(140),
            new WcsFieldDefinition("ExecCommand", WcsKeys.Field.ExecCommand).WithWidth(130),
            new WcsFieldDefinition("HandleStatus", WcsKeys.Field.HandleStatus, WcsEditorKind.Combo)
                .WithOption("0", "未处理", WcsKeys.Value.NotProcessed)
                .WithOption("1", "已处理", WcsKeys.Value.Processed)
                .WithWidth(110),
            new WcsFieldDefinition("Executor", WcsKeys.Field.Executor).WithWidth(140),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "restore",
            LabelKey = L(WcsKeys.Action.Restore),
            Icon = "Restore",
            RequiresSelection = true,
            Command = RestoreCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.Scanner;

    protected override string? OrderBy => $"{Q("Code")} ASC";

    /// <summary>
    /// 「恢复」：清掉最近扫描值并把处理状态复位为未处理。
    /// <para>
    /// 现场用途：扫码器读到脏码或某次请求卡在半途时，需要人工把这一条清干净再让它重新接收，
    /// 否则该扫码器的后续请求会一直被「已处理」状态挡住。
    /// </para>
    /// </summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task RestoreAsync()
    {
        var target = SelectedRow?.Entity;
        if (target is null)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        target.ScanValue = null;
        target.ExecCommand = null;
        target.RequestDestination = null;
        target.HandleStatus = 0;

        try
        {
            IsLoading = true;
            await Repository.UpdateAsync(target);
            StatusMessage = L(WcsKeys.Message.Saved);
            await WriteLogAsync("Info", $"{L(TitleKey)} - {L(WcsKeys.Action.Restore)} {target.Code}");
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

/// <summary>
/// 基础信息 → 呼叫盒。
/// </summary>
public partial class CallBoxViewModel : WcsCrudViewModel<WcsCallBox>
{
    public CallBoxViewModel(
        IRepository<WcsCallBox> repository,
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
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).WithWidth(150),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).WithWidth(120),
            new WcsFieldDefinition("WarehouseName", WcsKeys.Field.WarehouseName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(130),
            new WcsFieldDefinition("LocationCode", WcsKeys.Field.LocationCode).WithWidth(140),
            new WcsFieldDefinition("Ip", WcsKeys.Field.Ip).WithWidth(140),
            new WcsFieldDefinition("Handler", WcsKeys.Field.Handler).WithWidth(160),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.CallBox;

    protected override string? OrderBy => $"{Q("Code")} ASC";
}

/// <summary>
/// 基础信息 → 物料类型（父级类型用下拉选择，避免手填 Id）。
/// </summary>
public partial class MaterialTypeViewModel : WcsCrudViewModel<WcsMaterialType>
{
    public MaterialTypeViewModel(
        IRepository<WcsMaterialType> repository,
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
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(180),
            new WcsFieldDefinition("ParentId", WcsKeys.Field.ParentId, WcsEditorKind.Integer).WithWidth(110),
            new WcsFieldDefinition("ParentName", WcsKeys.Field.ParentName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(150),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.MaterialType;

    protected override string? OrderBy => $"{Q("Code")} ASC";
}

/// <summary>
/// 基础信息 → 物料信息。
/// </summary>
public partial class MaterialViewModel : WcsCrudViewModel<WcsMaterial>
{
    public MaterialViewModel(
        IRepository<WcsMaterial> repository,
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
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(170),
            new WcsFieldDefinition("TypeCode", WcsKeys.Field.MaterialType, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.MaterialType).WithWidth(130),
            new WcsFieldDefinition("Specification", WcsKeys.Field.Specification).WithWidth(130),
            new WcsFieldDefinition("Model", WcsKeys.Field.Model).WithWidth(130),
            new WcsFieldDefinition("PutawayStrategy", WcsKeys.Field.PutawayStrategy).WithWidth(130),
            new WcsFieldDefinition("UseFrequency", WcsKeys.Field.UseFrequency, WcsEditorKind.Combo)
                .WithOption("a", "A", WcsKeys.Value.FrequencyA)
                .WithOption("b", "B", WcsKeys.Value.FrequencyB)
                .WithOption("c", "C", WcsKeys.Value.FrequencyC)
                .WithWidth(110),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Material;

    protected override string? OrderBy => $"{Q("Code")} ASC";
}

/// <summary>
/// 基础信息 → 策略配置（内置策略不允许删除）。
/// </summary>
public partial class StrategyViewModel : WcsCrudViewModel<WcsStrategy>
{
    public StrategyViewModel(
        IRepository<WcsStrategy> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.StrategyCode).Required().WithWidth(120),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(170),
            new WcsFieldDefinition("MatchAbc", WcsKeys.Field.MatchAbc, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("AisleStrategy", WcsKeys.Field.AisleStrategy).WithWidth(140),
            new WcsFieldDefinition("XStrategy", WcsKeys.Field.XStrategy).WithWidth(140),
            new WcsFieldDefinition("YStrategy", WcsKeys.Field.YStrategy).WithWidth(140),
            new WcsFieldDefinition("ZStrategy", WcsKeys.Field.ZStrategy).WithWidth(140),
            new WcsFieldDefinition("IsBuiltIn", WcsKeys.Field.BuiltIn, WcsEditorKind.Boolean)
                .ReadOnlyField().WithWidth(100),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Strategy;

    protected override string? OrderBy => $"{Q("Code")} ASC";

    protected override string? VerifyDeletable(WcsStrategy entity)
        => entity.IsBuiltIn ? L(WcsKeys.Message.BuiltInNotDeletable) : null;
}

/// <summary>
/// 基础信息 → 报警代码（支持「复制新增」与「导入」）。
/// </summary>
public partial class AlarmCodeViewModel : WcsCrudViewModel<WcsAlarmCode>
{
    public AlarmCodeViewModel(
        IRepository<WcsAlarmCode> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.AlarmCode).Required().WithWidth(120),
            new WcsFieldDefinition("DeviceType", WcsKeys.Field.DeviceType, WcsEditorKind.Combo)
                .WithOption("拆垛机", "拆垛机", "Wcs.V.DeviceStacker")
                .WithOption("输送线", "输送线", "Wcs.V.DeviceConveyor")
                .WithOption("提升机", "提升机", "Wcs.V.DeviceHoist")
                .WithOption("四向车", "四向车", "Wcs.V.DeviceCar")
                .WithWidth(120),
            new WcsFieldDefinition("Content", WcsKeys.Field.AlarmContent).Required().WithWidth(300),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.AlarmCode;

    protected override bool CanCopy => true;

    protected override bool CanImport => true;

    protected override string? OrderBy => $"{Q("Code")} ASC";
}
