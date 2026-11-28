namespace WhTechGP.Plugins.Wms;

/// <summary>
/// WMS 仓储模块的资源键常量。
/// 通用字段（编码/名称/状态/备注/审计）复用 <see cref="WhTechGP.Plugins.Wcs.Common.WcsKeys"/>，
/// 这里只声明 WMS 特有的字段与页面标题键。
/// <para>键名规范：<c>Wms.F.*</c> = 字段标签，<c>Wms.P.*</c> = 页面标题，<c>Wms.V.*</c> = 枚举取值。</para>
/// </summary>
public static class WmsKeys
{
    public static class Page
    {
        public const string Home = "Wms.P.Home";
        public const string Receipt = "Wms.P.Receipt";
        public const string Shipment = "Wms.P.Shipment";
        public const string Movement = "Wms.P.Movement";
        public const string Check = "Wms.P.Check";
        public const string Inventory = "Wms.P.Inventory";
        public const string InventoryHistory = "Wms.P.InventoryHistory";
        public const string Warehouse = "Wms.P.Warehouse";
        public const string Item = "Wms.P.Item";
        public const string Merchant = "Wms.P.Merchant";
        public const string ItemCategory = "Wms.P.ItemCategory";
        public const string ItemBrand = "Wms.P.ItemBrand";
    }

    public static class Field
    {
        public const string ReceiptNo = "Wms.F.ReceiptNo";
        public const string ReceiptName = "Wms.F.ReceiptName";
        public const string ReceiptStatus = "Wms.F.ReceiptStatus";
        public const string ReceiptType = "Wms.F.ReceiptType";
        public const string ReceiptDate = "Wms.F.ReceiptDate";
        public const string BusinessNo = "Wms.F.BusinessNo";
        public const string ShipmentNo = "Wms.F.ShipmentNo";
        public const string ShipmentName = "Wms.F.ShipmentName";
        public const string ShipmentStatus = "Wms.F.ShipmentStatus";
        public const string ShipmentType = "Wms.F.ShipmentType";
        public const string ShipmentDate = "Wms.F.ShipmentDate";
        public const string MovementNo = "Wms.F.MovementNo";
        public const string MovementStatus = "Wms.F.MovementStatus";
        public const string SourceWarehouse = "Wms.F.SourceWarehouse";
        public const string TargetWarehouse = "Wms.F.TargetWarehouse";
        public const string MovementDate = "Wms.F.MovementDate";
        public const string CheckNo = "Wms.F.CheckNo";
        public const string CheckStatus = "Wms.F.CheckStatus";
        public const string CheckDate = "Wms.F.CheckDate";
        public const string ProfitLossQty = "Wms.F.ProfitLossQty";
        public const string TotalAmount = "Wms.F.TotalAmount";
        public const string ActualAmount = "Wms.F.ActualAmount";
        public const string Quantity = "Wms.F.Quantity";
        public const string Vendor = "Wms.F.Vendor";
        public const string Client = "Wms.F.Client";
        public const string Warehouse = "Wms.F.Warehouse";
        public const string WarehouseCode = "Wms.F.WarehouseCode";
        public const string WarehouseName = "Wms.F.WarehouseName";
        public const string Stock = "Wms.F.Stock";
        public const string DocNo = "Wms.F.DocNo";
        public const string DocType = "Wms.F.DocType";
        public const string BeforeValue = "Wms.F.BeforeValue";
        public const string AfterValue = "Wms.F.AfterValue";
        public const string OperTime = "Wms.F.OperTime";
        public const string ItemCode = "Wms.F.ItemCode";
        public const string ItemName = "Wms.F.ItemName";
        public const string ItemBrand = "Wms.F.ItemBrand";
        public const string SpecCode = "Wms.F.SpecCode";
        public const string SpecName = "Wms.F.SpecName";
        public const string Amount = "Wms.F.Amount";
        public const string Weight = "Wms.F.Weight";
        public const string Dimension = "Wms.F.Dimension";
        public const string MerchantCode = "Wms.F.MerchantCode";
        public const string MerchantName = "Wms.F.MerchantName";
        public const string MerchantType = "Wms.F.MerchantType";
        public const string Level = "Wms.F.Level";
        public const string Contact = "Wms.F.Contact";
        public const string CategoryCode = "Wms.F.CategoryCode";
        public const string CategoryName = "Wms.F.CategoryName";
        public const string CategoryStatus = "Wms.F.CategoryStatus";
        public const string BrandCode = "Wms.F.BrandCode";
        public const string BrandName = "Wms.F.BrandName";
    }

    public static class Dashboard
    {
        public const string ReceiptCount = "Wms.D.ReceiptCount";
        public const string ShipmentCount = "Wms.D.ShipmentCount";
        public const string MovementCount = "Wms.D.MovementCount";
        public const string CheckCount = "Wms.D.CheckCount";
        public const string ItemCount = "Wms.D.ItemCount";
        public const string WarehouseCount = "Wms.D.WarehouseCount";
    }
}
