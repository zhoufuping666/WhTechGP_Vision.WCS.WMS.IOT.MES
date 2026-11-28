using WhTechGP.Domain.Common;
using WhTechGP.Domain.Entities.Wcs;

namespace WhTechGP.Domain.Entities.Mes;

/// <summary>
/// MES 生产制造模块 — 仓库管理（wm）分组实体。
/// 表名统一 mes_wm_ 前缀。
/// </summary>

/// <summary>仓库设置（对应「仓库管理 → 仓库设置」）。</summary>
[Table("mes_wm_warehouse")]
public class MesWarehouse : WcsEntityBase
{
    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }
    public string? WarehouseAddress { get; set; }
    public decimal AreaSize { get; set; }
    public string? Manager { get; set; }
    public bool Frozen { get; set; }
    public string? Remark { get; set; }
}

/// <summary>库区设置（对应「仓库设置 → 库区设置」）。</summary>
[Table("mes_wm_location")]
public class MesLocation : WcsEntityBase
{
    public string? AreaCode { get; set; }
    public string? AreaName { get; set; }
    public string? WarehouseCode { get; set; }
    public decimal AreaSize { get; set; }
    public bool Frozen { get; set; }
    public string? Remark { get; set; }
}

/// <summary>库位设置（对应「仓库设置 → 库位设置」）。</summary>
[Table("mes_wm_area")]
public class MesArea : WcsEntityBase
{
    public string? LocationCode { get; set; }
    public string? LocationName { get; set; }
    public string? AreaCode { get; set; }
    public decimal AreaSize { get; set; }
    public decimal MaxLoad { get; set; }
    public int PosX { get; set; }
    public int PosY { get; set; }
    public int PosZ { get; set; }
    public string? Status { get; set; }
    public bool Frozen { get; set; }
    public string? Remark { get; set; }
}

/// <summary>库存现有量（对应「仓库管理 → 库存现有量」）。</summary>
[Table("mes_wm_material_stock")]
public class MesMaterialStock : WcsEntityBase
{
    public string? MaterialCode { get; set; }
    public string? MaterialName { get; set; }
    public string? SpecModel { get; set; }
    public decimal StockQty { get; set; }
    public string? Unit { get; set; }
    public string? BatchNo { get; set; }
    public string? Warehouse { get; set; }
    public string? Area { get; set; }
    public string? Location { get; set; }
    public DateTime? StockInDate { get; set; }
    public bool Frozen { get; set; }
}

/// <summary>采购入库（对应「仓库管理 → 采购入库」）。</summary>
[Table("mes_wm_item_receipt")]
public class MesItemReceipt : WcsEntityBase
{
    public string? ReceiptNo { get; set; }
    public string? ReceiptName { get; set; }
    public string? PurchaseOrderNo { get; set; }
    public string? VendorName { get; set; }
    public DateTime? ReceiptDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>到货通知（对应「仓库管理 → 到货通知」）。</summary>
[Table("mes_wm_arrival_notice")]
public class MesArrivalNotice : WcsEntityBase
{
    public string? NoticeNo { get; set; }
    public string? NoticeName { get; set; }
    public string? PurchaseOrderNo { get; set; }
    public string? VendorName { get; set; }
    public string? Contact { get; set; }
    public string? ContactPhone { get; set; }
    public DateTime? ArrivalDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>采购退货（对应「仓库管理 → 采购退货」）。</summary>
[Table("mes_wm_return_vendor")]
public class MesReturnVendor : WcsEntityBase
{
    public string? ReturnNo { get; set; }
    public string? ReturnName { get; set; }
    public string? PurchaseOrderNo { get; set; }
    public string? VendorCode { get; set; }
    public string? VendorName { get; set; }
    public DateTime? ReturnDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>生产领料（对应「仓库管理 → 生产领料」）。</summary>
[Table("mes_wm_product_issue")]
public class MesProductIssue : WcsEntityBase
{
    public string? IssueNo { get; set; }
    public string? IssueName { get; set; }
    public string? WorkOrderNo { get; set; }
    public string? Workstation { get; set; }
    public string? ClientCode { get; set; }
    public string? ClientName { get; set; }
    public DateTime? RequiredTime { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>生产退料（对应「仓库管理 → 生产退料」）。</summary>
[Table("mes_wm_return_issue")]
public class MesReturnIssue : WcsEntityBase
{
    public string? ReturnIssueNo { get; set; }
    public string? ReturnIssueName { get; set; }
    public string? ReturnIssueType { get; set; }
    public string? WorkOrderNo { get; set; }
    public string? Workstation { get; set; }
    public DateTime? ReturnIssueDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>产品入库（对应「仓库管理 → 产品入库」）。</summary>
[Table("mes_wm_product_receipt")]
public class MesProductReceipt : WcsEntityBase
{
    public string? ReceiptNo { get; set; }
    public string? ReceiptName { get; set; }
    public string? WorkOrderNo { get; set; }
    public string? ProductMaterialCode { get; set; }
    public string? ProductMaterialName { get; set; }
    public string? SpecModel { get; set; }
    public string? MeasureUnit { get; set; }
    public DateTime? ReceiptDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>发货通知（对应「仓库管理 → 发货通知」）。</summary>
[Table("mes_wm_sales_notice")]
public class MesSalesNotice : WcsEntityBase
{
    public string? NoticeNo { get; set; }
    public string? NoticeName { get; set; }
    public string? SalesOrderNo { get; set; }
    public string? ClientName { get; set; }
    public DateTime? ShipDate { get; set; }
    public string? Receiver { get; set; }
    public string? ContactPhone { get; set; }
    public string? ReceiverAddress { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>销售出库（对应「仓库管理 → 销售出库」）。</summary>
[Table("mes_wm_product_sales")]
public class MesProductSales : WcsEntityBase
{
    public string? ShipmentNo { get; set; }
    public string? ShipmentName { get; set; }
    public string? SalesNoticeNo { get; set; }
    public string? SalesOrderNo { get; set; }
    public string? ClientCode { get; set; }
    public string? ClientName { get; set; }
    public string? Receiver { get; set; }
    public string? ContactPhone { get; set; }
    public string? ReceiverAddress { get; set; }
    public string? Carrier { get; set; }
    public string? TransportNo { get; set; }
    public DateTime? ShipmentDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>销售退货（对应「仓库管理 → 销售退货」）。</summary>
[Table("mes_wm_return_sales")]
public class MesReturnSales : WcsEntityBase
{
    public string? ReturnNo { get; set; }
    public string? ReturnName { get; set; }
    public string? SalesOrderNo { get; set; }
    public string? ClientCode { get; set; }
    public string? ClientName { get; set; }
    public string? ReturnReason { get; set; }
    public DateTime? ReturnDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>转移调拨（对应「仓库管理 → 转移调拨」）。</summary>
[Table("mes_wm_transfer")]
public class MesTransfer : WcsEntityBase
{
    public string? TransferNo { get; set; }
    public string? TransferName { get; set; }
    public string? TransferType { get; set; }
    public bool IsDelivery { get; set; }
    public DateTime? TransferDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>装箱管理（对应「仓库管理 → 装箱管理」）。</summary>
[Table("mes_wm_packages")]
public class MesPackages : WcsEntityBase
{
    public string? PackageNo { get; set; }
    public DateTime? PackageDate { get; set; }
    public string? SalesOrderNo { get; set; }
    public string? InvoiceNo { get; set; }
    public string? ClientCode { get; set; }
    public string? ClientName { get; set; }
    public decimal BoxLength { get; set; }
    public decimal BoxWidth { get; set; }
    public decimal BoxHeight { get; set; }
    public string? DimensionUnit { get; set; }
    public decimal NetWeight { get; set; }
    public decimal GrossWeight { get; set; }
    public string? WeightUnit { get; set; }
    public string? Inspector { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>赋能管理 / 条码（对应「仓库管理 → 赋能管理」）。</summary>
[Table("mes_wm_barcode")]
public class MesBarcode : WcsEntityBase
{
    public string? Barcode { get; set; }
    public string? BarcodeFormat { get; set; }
    public string? BusinessType { get; set; }
    public string? BarcodeContent { get; set; }
    public string? BusinessCode { get; set; }
    public string? BusinessName { get; set; }
    public string? Status { get; set; }
}

/// <summary>SN 码（对应「仓库管理 → SN 码」）。</summary>
[Table("mes_wm_sn")]
public class MesSn : WcsEntityBase
{
    public string? MaterialCode { get; set; }
    public string? MaterialName { get; set; }
    public string? SpecModel { get; set; }
    public string? Unit { get; set; }
    public string? BatchNo { get; set; }
    public int SnCount { get; set; }
    public DateTime? GenerateTime { get; set; }
}

/// <summary>外协发料（对应「仓库管理 → 外协发料」）。</summary>
[Table("mes_wm_outsource_issue")]
public class MesOutsourceIssue : WcsEntityBase
{
    public string? DeliverNo { get; set; }
    public string? DeliverName { get; set; }
    public string? WorkOrderNo { get; set; }
    public string? VendorName { get; set; }
    public DateTime? DeliverDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>外协入库（对应「仓库管理 → 外协入库」）。</summary>
[Table("mes_wm_outsource_receipt")]
public class MesOutsourceReceipt : WcsEntityBase
{
    public string? ReceiptNo { get; set; }
    public string? ReceiptName { get; set; }
    public string? OutsourceOrderNo { get; set; }
    public string? VendorName { get; set; }
    public DateTime? ReceiptDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>杂项入库（对应「仓库管理 → 杂项入库」）。</summary>
[Table("mes_wm_misc_receipt")]
public class MesMiscReceipt : WcsEntityBase
{
    public string? ReceiptNo { get; set; }
    public string? ReceiptName { get; set; }
    public string? MiscType { get; set; }
    public string? SourceDocType { get; set; }
    public string? SourceDocNo { get; set; }
    public DateTime? ReceiptDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>杂项出库（对应「仓库管理 → 杂项出库」）。</summary>
[Table("mes_wm_misc_issue")]
public class MesMiscIssue : WcsEntityBase
{
    public string? ShipmentNo { get; set; }
    public string? ShipmentName { get; set; }
    public string? BusinessType { get; set; }
    public string? SourceDocType { get; set; }
    public string? SourceDocNo { get; set; }
    public DateTime? ShipmentDate { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>盘点方案（对应「库存盘点 → 盘点方案」）。</summary>
[Table("mes_wm_stock_taking_plan")]
public class MesStockTakingPlan : WcsEntityBase
{
    public string? PlanCode { get; set; }
    public string? PlanName { get; set; }
    public string? StockTakingType { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public bool IsBlind { get; set; }
    public bool FreezeStock { get; set; }
    public string? Status { get; set; }
}

/// <summary>盘点任务（对应「库存盘点 → 盘点任务」）。</summary>
[Table("mes_wm_stock_taking_task")]
public class MesStockTakingTask : WcsEntityBase
{
    public string? TaskCode { get; set; }
    public string? TaskName { get; set; }
    public string? StockTakingType { get; set; }
    public string? StockTakingPlan { get; set; }
    public DateTime? StockTakingDate { get; set; }
    public string? StockTakingBy { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>条码配置（对应「赋能管理 → 条码配置」）。</summary>
[Table("mes_wm_barcode_config")]
public class MesBarcodeConfig : WcsEntityBase
{
    public string? Code { get; set; }
    public string? BarcodeFormat { get; set; }
    public string? BusinessType { get; set; }
    public string? ContentFormat { get; set; }
    public string? ContentSample { get; set; }
    public string? DefaultPrintTemplate { get; set; }
    public bool AutoGenerate { get; set; }
    public string? Status { get; set; }
}
