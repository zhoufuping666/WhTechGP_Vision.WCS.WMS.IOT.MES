using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wms;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wms.ViewModels;

/// <summary>入库管理。</summary>
public partial class WmsReceiptViewModel : WcsCrudViewModel<WmsReceipt>
{
    public WmsReceiptViewModel(
        IRepository<WmsReceipt> repository,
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
            new WcsFieldDefinition("ReceiptNo", WmsKeys.Field.ReceiptNo).Required().WithWidth(150),
            new WcsFieldDefinition("BusinessNo", WmsKeys.Field.BusinessNo).WithWidth(130),
            new WcsFieldDefinition("ReceiptStatus", WmsKeys.Field.ReceiptStatus, WcsEditorKind.Combo)
                .WithOption("待审核", "待审核", WcsKeys.Value.PendingReview).WithOption("已审核", "已审核", WcsKeys.Value.Reviewed).WithOption("已完成", "已完成", WcsKeys.Value.Completed)
                .WithWidth(100),
            new WcsFieldDefinition("ReceiptType", WmsKeys.Field.ReceiptType, WcsEditorKind.Combo)
                .WithOption("采购入库", "采购入库", WcsKeys.Value.PurchaseIn).WithOption("退货入库", "退货入库", WcsKeys.Value.ReturnIn).WithOption("其他入库", "其他入库", WcsKeys.Value.OtherIn)
                .WithWidth(110),
            new WcsFieldDefinition("Warehouse", WmsKeys.Field.Warehouse).WithWidth(110),
            new WcsFieldDefinition("Vendor", WmsKeys.Field.Vendor).WithWidth(150),
            new WcsFieldDefinition("ReceiptDate", WmsKeys.Field.ReceiptDate, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Quantity", WmsKeys.Field.Quantity, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("TotalAmount", WmsKeys.Field.TotalAmount, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark).Wide(),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(150),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WmsKeys.Page.Receipt;

    protected override string? OrderBy => $"{Q("ReceiptNo")} DESC";
}

/// <summary>出库管理。</summary>
public partial class WmsShipmentViewModel : WcsCrudViewModel<WmsShipment>
{
    public WmsShipmentViewModel(
        IRepository<WmsShipment> repository,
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
            new WcsFieldDefinition("ShipmentNo", WmsKeys.Field.ShipmentNo).Required().WithWidth(150),
            new WcsFieldDefinition("BusinessNo", WmsKeys.Field.BusinessNo).WithWidth(130),
            new WcsFieldDefinition("ShipmentStatus", WmsKeys.Field.ShipmentStatus, WcsEditorKind.Combo)
                .WithOption("待审核", "待审核", WcsKeys.Value.PendingReview).WithOption("已审核", "已审核", WcsKeys.Value.Reviewed).WithOption("已完成", "已完成", WcsKeys.Value.Completed)
                .WithWidth(100),
            new WcsFieldDefinition("ShipmentType", WmsKeys.Field.ShipmentType, WcsEditorKind.Combo)
                .WithOption("销售出库", "销售出库", WcsKeys.Value.SalesOut).WithOption("领用出库", "领用出库", WcsKeys.Value.IssueOut).WithOption("其他出库", "其他出库", WcsKeys.Value.OtherOut)
                .WithWidth(110),
            new WcsFieldDefinition("Warehouse", WmsKeys.Field.Warehouse).WithWidth(110),
            new WcsFieldDefinition("Client", WmsKeys.Field.Client).WithWidth(150),
            new WcsFieldDefinition("ShipmentDate", WmsKeys.Field.ShipmentDate, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Quantity", WmsKeys.Field.Quantity, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("TotalAmount", WmsKeys.Field.TotalAmount, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark).Wide(),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(150),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WmsKeys.Page.Shipment;

    protected override string? OrderBy => $"{Q("ShipmentNo")} DESC";
}

/// <summary>移库管理。</summary>
public partial class WmsMovementViewModel : WcsCrudViewModel<WmsMovement>
{
    public WmsMovementViewModel(
        IRepository<WmsMovement> repository,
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
            new WcsFieldDefinition("MovementNo", WmsKeys.Field.MovementNo).Required().WithWidth(150),
            new WcsFieldDefinition("MovementStatus", WmsKeys.Field.MovementStatus, WcsEditorKind.Combo)
                .WithOption("待审核", "待审核", WcsKeys.Value.PendingReview).WithOption("已审核", "已审核", WcsKeys.Value.Reviewed).WithOption("已完成", "已完成", WcsKeys.Value.Completed)
                .WithWidth(100),
            new WcsFieldDefinition("SourceWarehouse", WmsKeys.Field.SourceWarehouse).WithWidth(120),
            new WcsFieldDefinition("TargetWarehouse", WmsKeys.Field.TargetWarehouse).WithWidth(120),
            new WcsFieldDefinition("MovementDate", WmsKeys.Field.MovementDate, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("Quantity", WmsKeys.Field.Quantity, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("TotalAmount", WmsKeys.Field.TotalAmount, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark).Wide(),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(150),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WmsKeys.Page.Movement;

    protected override string? OrderBy => $"{Q("MovementNo")} DESC";
}

/// <summary>盘库管理。</summary>
public partial class WmsCheckViewModel : WcsCrudViewModel<WmsCheck>
{
    public WmsCheckViewModel(
        IRepository<WmsCheck> repository,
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
            new WcsFieldDefinition("CheckNo", WmsKeys.Field.CheckNo).Required().WithWidth(150),
            new WcsFieldDefinition("CheckStatus", WmsKeys.Field.CheckStatus, WcsEditorKind.Combo)
                .WithOption("待审核", "待审核", WcsKeys.Value.PendingReview).WithOption("已审核", "已审核", WcsKeys.Value.Reviewed).WithOption("已完成", "已完成", WcsKeys.Value.Completed)
                .WithWidth(100),
            new WcsFieldDefinition("Warehouse", WmsKeys.Field.Warehouse).WithWidth(110),
            new WcsFieldDefinition("CheckDate", WmsKeys.Field.CheckDate, WcsEditorKind.Text).WithWidth(130),
            new WcsFieldDefinition("ProfitLossQty", WmsKeys.Field.ProfitLossQty, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("TotalAmount", WmsKeys.Field.TotalAmount, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("ActualAmount", WmsKeys.Field.ActualAmount, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark).Wide(),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(150),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WmsKeys.Page.Check;

    protected override string? OrderBy => $"{Q("CheckNo")} DESC";
}

/// <summary>库存统计（只读，不提供增删改）。</summary>
public partial class WmsInventoryViewModel : WcsCrudViewModel<WmsInventory>
{
    public WmsInventoryViewModel(
        IRepository<WmsInventory> repository,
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
            new WcsFieldDefinition("Warehouse", WmsKeys.Field.Warehouse).WithWidth(120),
            new WcsFieldDefinition("ItemCode", WmsKeys.Field.ItemCode).WithWidth(130),
            new WcsFieldDefinition("ItemName", WmsKeys.Field.ItemName).WithWidth(160),
            new WcsFieldDefinition("SpecCode", WmsKeys.Field.SpecCode).WithWidth(130),
            new WcsFieldDefinition("SpecName", WmsKeys.Field.SpecName).WithWidth(130),
            new WcsFieldDefinition("Stock", WmsKeys.Field.Stock, WcsEditorKind.Decimal).WithWidth(100),
        };
    }

    protected override string TitleKey => WmsKeys.Page.Inventory;

    protected override bool CanAdd => false;
    protected override bool CanEdit => false;
    protected override bool CanDelete => false;

    protected override string? OrderBy => $"{Q("Warehouse")} ASC";
}

/// <summary>库存流水（只读日志页）。</summary>
public partial class WmsInventoryHistoryViewModel : WcsCrudViewModel<WmsInventoryHistory>
{
    public WmsInventoryHistoryViewModel(
        IRepository<WmsInventoryHistory> repository,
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
            new WcsFieldDefinition("DocNo", WmsKeys.Field.DocNo).WithWidth(140),
            new WcsFieldDefinition("DocType", WmsKeys.Field.DocType).WithWidth(100),
            new WcsFieldDefinition("ItemCode", WmsKeys.Field.ItemCode).WithWidth(130),
            new WcsFieldDefinition("ItemName", WmsKeys.Field.ItemName).WithWidth(160),
            new WcsFieldDefinition("SpecCode", WmsKeys.Field.SpecCode).WithWidth(130),
            new WcsFieldDefinition("SpecName", WmsKeys.Field.SpecName).WithWidth(130),
            new WcsFieldDefinition("Warehouse", WmsKeys.Field.Warehouse).WithWidth(120),
            new WcsFieldDefinition("BeforeValue", WmsKeys.Field.BeforeValue, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("AfterValue", WmsKeys.Field.AfterValue, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("Quantity", WmsKeys.Field.Quantity, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("OperTime", WmsKeys.Field.OperTime, WcsEditorKind.ReadOnly).WithWidth(150),
        };
    }

    protected override string TitleKey => WmsKeys.Page.InventoryHistory;

    protected override bool CanAdd => false;
    protected override bool CanEdit => false;
    protected override bool CanDelete => false;

    protected override string? OrderBy => $"{Q("OperTime")} DESC";
}

/// <summary>仓库管理。</summary>
public partial class WmsWarehouseViewModel : WcsCrudViewModel<WmsWarehouse>
{
    public WmsWarehouseViewModel(
        IRepository<WmsWarehouse> repository,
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
            new WcsFieldDefinition("WarehouseCode", WmsKeys.Field.WarehouseCode).Required().WithWidth(130),
            new WcsFieldDefinition("WarehouseName", WmsKeys.Field.WarehouseName).Required().WithWidth(160),
            new WcsFieldDefinition("Sort", WcsKeys.Field.Sort, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark).Wide(),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(150),
        };
    }

    protected override string TitleKey => WmsKeys.Page.Warehouse;

    protected override string? OrderBy => $"{Q("Sort")} ASC, {Q("WarehouseCode")} ASC";
}

/// <summary>商品管理。</summary>
public partial class WmsItemViewModel : WcsCrudViewModel<WmsItem>
{
    public WmsItemViewModel(
        IRepository<WmsItem> repository,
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
            new WcsFieldDefinition("ItemCode", WmsKeys.Field.ItemCode).Required().WithWidth(140),
            new WcsFieldDefinition("ItemName", WmsKeys.Field.ItemName).Required().WithWidth(170),
            new WcsFieldDefinition("ItemBrand", WmsKeys.Field.ItemBrand).WithWidth(130),
            new WcsFieldDefinition("Amount", WmsKeys.Field.Amount, WcsEditorKind.Decimal).WithWidth(110),
            new WcsFieldDefinition("Weight", WmsKeys.Field.Weight, WcsEditorKind.Decimal).WithWidth(100),
            new WcsFieldDefinition("Dimension", WmsKeys.Field.Dimension).WithWidth(130),
        };
    }

    protected override string TitleKey => WmsKeys.Page.Item;

    protected override string? OrderBy => $"{Q("ItemCode")} ASC";
}

/// <summary>往来企业。</summary>
public partial class WmsMerchantViewModel : WcsCrudViewModel<WmsMerchant>
{
    public WmsMerchantViewModel(
        IRepository<WmsMerchant> repository,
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
            new WcsFieldDefinition("MerchantCode", WmsKeys.Field.MerchantCode).Required().WithWidth(140),
            new WcsFieldDefinition("MerchantName", WmsKeys.Field.MerchantName).Required().WithWidth(170),
            new WcsFieldDefinition("MerchantType", WmsKeys.Field.MerchantType, WcsEditorKind.Combo)
                .WithOption("供应商", "供应商", WcsKeys.Value.Supplier).WithOption("客户", "客户", WcsKeys.Value.Customer).WithOption("两者皆是", "两者皆是", WcsKeys.Value.Both)
                .WithWidth(110),
            new WcsFieldDefinition("Level", WmsKeys.Field.Level).WithWidth(90),
            new WcsFieldDefinition("Contact", WmsKeys.Field.Contact).WithWidth(120),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark).Wide(),
        };
    }

    protected override string TitleKey => WmsKeys.Page.Merchant;

    protected override string? OrderBy => $"{Q("MerchantCode")} ASC";
}

/// <summary>商品品牌。</summary>
public partial class WmsItemBrandViewModel : WcsCrudViewModel<WmsItemBrand>
{
    public WmsItemBrandViewModel(
        IRepository<WmsItemBrand> repository,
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
            new WcsFieldDefinition("BrandCode", WmsKeys.Field.BrandCode).Required().WithWidth(140),
            new WcsFieldDefinition("BrandName", WmsKeys.Field.BrandName).Required().WithWidth(170),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(150),
        };
    }

    protected override string TitleKey => WmsKeys.Page.ItemBrand;

    protected override string? OrderBy => $"{Q("BrandCode")} ASC";
}
