using WhTechGP.Domain.Common;
using WhTechGP.Domain.Entities.Wcs;

namespace WhTechGP.Domain.Entities.Wms;

/// <summary>
/// WMS 仓储模块实体。对应「WMS仓储」下的单据与基础数据。
/// 表名统一 wms_ 前缀，沿用 WCS 的软删除 + 审计约定。
/// </summary>

/// <summary>入库单（对应「入库管理」）。</summary>
[Table("wms_receipt")]
public class WmsReceipt : WcsEntityBase
{
    /// <summary>入库单号。</summary>
    public string ReceiptNo { get; set; } = string.Empty;

    /// <summary>业务单号。</summary>
    public string? BusinessNo { get; set; }

    /// <summary>单据状态。</summary>
    public string? ReceiptStatus { get; set; }

    /// <summary>入库类型。</summary>
    public string? ReceiptType { get; set; }

    /// <summary>仓库。</summary>
    public string? Warehouse { get; set; }

    /// <summary>供应商。</summary>
    public string? Vendor { get; set; }

    /// <summary>单据日期。</summary>
    public DateTime? ReceiptDate { get; set; }

    /// <summary>总数量。</summary>
    public decimal Quantity { get; set; }

    /// <summary>总金额。</summary>
    public decimal TotalAmount { get; set; }

    /// <summary>备注。</summary>
    public string? Remark { get; set; }
}

/// <summary>出库单（对应「出库管理」）。</summary>
[Table("wms_shipment")]
public class WmsShipment : WcsEntityBase
{
    public string ShipmentNo { get; set; } = string.Empty;
    public string? BusinessNo { get; set; }
    public string? ShipmentStatus { get; set; }
    public string? ShipmentType { get; set; }
    public string? Warehouse { get; set; }
    public string? Client { get; set; }
    public DateTime? ShipmentDate { get; set; }
    public decimal Quantity { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Remark { get; set; }
}

/// <summary>移库单（对应「移库管理」）。</summary>
[Table("wms_movement")]
public class WmsMovement : WcsEntityBase
{
    public string MovementNo { get; set; } = string.Empty;
    public string? MovementStatus { get; set; }
    public string? SourceWarehouse { get; set; }
    public string? TargetWarehouse { get; set; }
    public DateTime? MovementDate { get; set; }
    public decimal Quantity { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Remark { get; set; }
}

/// <summary>盘库单（对应「盘库管理」）。</summary>
[Table("wms_check")]
public class WmsCheck : WcsEntityBase
{
    public string CheckNo { get; set; } = string.Empty;
    public string? CheckStatus { get; set; }
    public string? Warehouse { get; set; }
    public DateTime? CheckDate { get; set; }
    public decimal ProfitLossQty { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal ActualAmount { get; set; }
    public string? Remark { get; set; }
}

/// <summary>库存（对应「库存统计」）。</summary>
[Table("wms_inventory")]
public class WmsInventory : WcsEntityBase
{
    public string? Warehouse { get; set; }
    public string? ItemCode { get; set; }
    public string? ItemName { get; set; }
    public string? SpecCode { get; set; }
    public string? SpecName { get; set; }
    public decimal Stock { get; set; }
}

/// <summary>库存流水（对应「库存流水」）。</summary>
[Table("wms_inventory_history")]
public class WmsInventoryHistory : WcsEntityBase
{
    public string? DocNo { get; set; }
    public string? DocType { get; set; }
    public string? ItemCode { get; set; }
    public string? ItemName { get; set; }
    public string? SpecCode { get; set; }
    public string? SpecName { get; set; }
    public string? Warehouse { get; set; }
    public decimal BeforeValue { get; set; }
    public decimal AfterValue { get; set; }
    public decimal Quantity { get; set; }
    public DateTime OperTime { get; set; }
}

/// <summary>仓库（对应「基础数据 → 仓库管理」）。</summary>
[Table("wms_warehouse")]
public class WmsWarehouse : WcsEntityBase
{
    public string WarehouseName { get; set; } = string.Empty;
    public string WarehouseCode { get; set; } = string.Empty;
    public string? Remark { get; set; }
    public int Sort { get; set; }
}

/// <summary>商品（对应「基础数据 → 商品管理」）。</summary>
[Table("wms_item")]
public class WmsItem : WcsEntityBase
{
    public string? ItemCode { get; set; }
    public string? ItemName { get; set; }
    public string? ItemBrand { get; set; }
    public decimal Amount { get; set; }
    public decimal Weight { get; set; }
    public string? Dimension { get; set; }
}

/// <summary>往来企业（对应「基础数据 → 往来企业」）。</summary>
[Table("wms_merchant")]
public class WmsMerchant : WcsEntityBase
{
    public string? MerchantCode { get; set; }
    public string? MerchantName { get; set; }
    public string? MerchantType { get; set; }
    public string? Level { get; set; }
    public string? Contact { get; set; }
    public string? Remark { get; set; }
}

/// <summary>商品分类（对应「基础数据 → 商品分类」，树形）。</summary>
[Table("wms_item_category")]
public class WmsItemCategory : WcsEntityBase
{
    public string? CategoryCode { get; set; }
    public string? CategoryName { get; set; }
    public long ParentId { get; set; }
    public int Sort { get; set; }
    public string? CategoryStatus { get; set; }
}

/// <summary>商品品牌（对应「基础数据 → 商品品牌」）。</summary>
[Table("wms_item_brand")]
public class WmsItemBrand : WcsEntityBase
{
    public string? BrandCode { get; set; }
    public string? BrandName { get; set; }
}
