using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;
using WhTechGP.Plugins.Wcs.Views;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>仓库设置 → 仓库信息。工具栏比其他页多一个「流程设计」。</summary>
public partial class WarehouseInfoViewModel : WcsCrudViewModel<WcsWarehouse>
{
    public WarehouseInfoViewModel(
        IRepository<WcsWarehouse> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.Code).Required().WithWidth(110),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(160),
            new WcsFieldDefinition("WarehouseType", WcsKeys.Field.Type, WcsEditorKind.Combo)
                .WithOption("拆垛机仓库", "拆垛机仓库", "Wcs.V.WarehouseStacker")
                .WithOption("四向车仓库", "四向车仓库", "Wcs.V.WarehouseFourWay")
                .WithWidth(130),
            new WcsFieldDefinition("PutawayStrategy", WcsKeys.Field.PutawayStrategy).WithWidth(130),
            new WcsFieldDefinition("BasePath", WcsKeys.Field.BasePath).WithWidth(200),
            new WcsFieldDefinition("TestMode", WcsKeys.Field.TestMode, WcsEditorKind.Boolean).WithWidth(90),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(150),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
            new WcsFieldDefinition("UpdatedAt", WcsKeys.Field.UpdatedAt, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(150),
            new WcsFieldDefinition("UpdatedBy", WcsKeys.Field.UpdatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "flow",
            LabelKey = L(WcsKeys.Action.FlowDesign),
            Icon = "Sitemap",
            RequiresSelection = true,
            Command = FlowDesignCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.WarehouseInfo;

    protected override string? BuildWhere(out object? parameters)
    {
        parameters = null;
        return null;
    }

    /// <summary>
    /// 流程设计：原型的核心是把「上架策略 + 执行器序列」画成流程图。
    /// 这里以只读方式展示该仓库的策略与执行器链路，避免做一个真正不能下发任务的编辑器误导现场。
    /// </summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void FlowDesign()
    {
        var target = SelectedRow?.Entity;
        if (target is null)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        var vm = ActivatorUtilities.CreateInstance<FlowDesignViewModel>(ServiceProvider, target);

        // 流程设计窗口需要在展示前把节点拉好，所以先同步初始化再打开
        vm.InitializeCommand.Execute(null);

        var window = ActivatorUtilities.CreateInstance<FlowDesignWindow>(ServiceProvider, vm);
        WcsWindowHelper.SafeSetOwner(window);
        WcsWindowHelper.ShowDialogSafe(window);
    }
}

/// <summary>仓库设置 → 楼层设置。</summary>
public partial class FloorViewModel : WcsCrudViewModel<WcsFloor>
{
    public FloorViewModel(
        IRepository<WcsFloor> repository,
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
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).Required().WithWidth(130),
            new WcsFieldDefinition("WarehouseName", WcsKeys.Field.WarehouseName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(140),
            new WcsFieldDefinition("ZoneCode", WcsKeys.Field.ZoneCode, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Zone).WithWidth(120),
            new WcsFieldDefinition("FloorZ", WcsKeys.Field.FloorZ, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("MaxRows", WcsKeys.Field.MaxRows, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("MaxColumns", WcsKeys.Field.MaxColumns, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("FloorArea", WcsKeys.Field.FloorArea, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("IsDisabled", WcsKeys.Field.Disabled, WcsEditorKind.Boolean).WithWidth(90),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Floor;
}

/// <summary>仓库设置 → 库区设置。</summary>
public partial class ZoneViewModel : WcsCrudViewModel<WcsZone>
{
    public ZoneViewModel(
        IRepository<WcsZone> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.Code).Required().WithWidth(110),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(160),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).Required().WithWidth(130),
            new WcsFieldDefinition("WarehouseName", WcsKeys.Field.WarehouseName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(140),
            new WcsFieldDefinition("ZoneType", WcsKeys.Field.Type, WcsEditorKind.Combo)
                .WithOption("拆垛机", "拆垛机", "Wcs.V.ZoneStacker")
                .WithOption("四向车", "四向车", "Wcs.V.ZoneFourWay")
                .WithWidth(120),
            new WcsFieldDefinition("AisleAssign", WcsKeys.Field.AisleAssign, WcsEditorKind.Combo)
                .WithOption("0", "自动", WcsKeys.Value.Auto)
                .WithOption("1", "手动", WcsKeys.Value.Manual)
                .WithWidth(110),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
            new WcsFieldDefinition("UpdatedBy", WcsKeys.Field.UpdatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Zone;
}

/// <summary>仓库设置 → 巷道设置。</summary>
public partial class AisleViewModel : WcsCrudViewModel<WcsAisle>
{
    public AisleViewModel(
        IRepository<WcsAisle> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.Code).Required().WithWidth(110),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(150),
            new WcsFieldDefinition("AisleType", WcsKeys.Field.Type, WcsEditorKind.Combo)
                .WithOption("line", "直线型", "Wcs.V.AisleLine")
                .WithOption("cross", "交叉型", "Wcs.V.AisleCross")
                .WithWidth(110),
            new WcsFieldDefinition("Width", WcsKeys.Field.Width, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).Required().WithWidth(130),
            new WcsFieldDefinition("WarehouseName", WcsKeys.Field.WarehouseName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(130),
            new WcsFieldDefinition("ZoneCode", WcsKeys.Field.Zone, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Zone).WithWidth(120),
            new WcsFieldDefinition("ZoneName", WcsKeys.Field.ZoneName, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(120),
            new WcsFieldDefinition("DeviceCode", WcsKeys.Field.Device, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Device).WithWidth(120),
            new WcsFieldDefinition("StockStatus", WcsKeys.Field.StockStatus, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("TaskStatus", WcsKeys.Field.TaskStatus, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
            new WcsFieldDefinition("UpdatedBy", WcsKeys.Field.UpdatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Aisle;
}

/// <summary>仓库设置 → 站台设置（支持「复制新增」）。</summary>
public partial class StationViewModel : WcsCrudViewModel<WcsStation>
{
    public StationViewModel(
        IRepository<WcsStation> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.Code).Required().WithWidth(110),
            new WcsFieldDefinition("LowerCode", WcsKeys.Field.LowerCode).WithWidth(120),
            new WcsFieldDefinition("GroupCode", WcsKeys.Field.Group).WithWidth(110),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(150),
            new WcsFieldDefinition("StationType", WcsKeys.Field.Type, WcsEditorKind.Combo)
                .WithOption("入库站台", "入库站台", "Wcs.V.StationIn")
                .WithOption("出库站台", "出库站台", "Wcs.V.StationOut")
                .WithOption("输送站台", "输送站台", "Wcs.V.StationConvey")
                .WithWidth(120),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).Required().WithWidth(130),
            new WcsFieldDefinition("WarehouseName", WcsKeys.Field.WarehouseName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(130),
            new WcsFieldDefinition("StockStatus", WcsKeys.Field.StockStatus, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("TaskStatus", WcsKeys.Field.TaskStatus, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("IsDisabled", WcsKeys.Field.Disabled, WcsEditorKind.Boolean).WithWidth(90),
            new WcsFieldDefinition("PlcIp", WcsKeys.Field.PlcIp).WithWidth(140),
            new WcsFieldDefinition("Address1", WcsKeys.Field.Address1, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("Address2", WcsKeys.Field.Address2, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("Address3", WcsKeys.Field.Address3, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
            new WcsFieldDefinition("UpdatedBy", WcsKeys.Field.UpdatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Station;

    protected override bool CanCopy => true;
}
