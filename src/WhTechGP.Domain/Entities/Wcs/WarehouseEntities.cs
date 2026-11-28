using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities.Wcs;

/// <summary>
/// 仓库信息（对应「仓库设置 → 仓库信息」）。
/// 表名保持 wcs_warehouse，编码 P1 / P4 / P6 / P9 是现场既有编码习惯。
/// </summary>
[Table("wcs_warehouse")]
public class WcsWarehouse : WcsEntityBase
{
    /// <summary>仓库编码（唯一，如 P1）。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>仓库名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>仓库类型：拆垛机仓库 / 四向车仓库。</summary>
    public string? WarehouseType { get; set; }

    /// <summary>上架策略编码。</summary>
    public string? PutawayStrategy { get; set; }

    /// <summary>底座路径（流程设计用的模型根路径）。</summary>
    public string? BasePath { get; set; }

    /// <summary>测试模式。</summary>
    public bool TestMode { get; set; }
}

/// <summary>楼层设置（对应「仓库设置 → 楼层设置」）。</summary>
[Table("wcs_floor")]
public class WcsFloor : WcsEntityBase
{
    public string WarehouseCode { get; set; } = string.Empty;
    public string? WarehouseName { get; set; }

    /// <summary>库区编码。</summary>
    public string? ZoneCode { get; set; }

    /// <summary>楼层 Z 坐标。</summary>
    public int FloorZ { get; set; }

    /// <summary>最大排数。</summary>
    public int MaxRows { get; set; }

    /// <summary>最大列数。</summary>
    public int MaxColumns { get; set; }

    /// <summary>层总面积（㎡）。</summary>
    public decimal FloorArea { get; set; }

    /// <summary>禁用状态。</summary>
    public bool IsDisabled { get; set; }
}

/// <summary>库区设置（对应「仓库设置 → 库区设置」）。</summary>
[Table("wcs_zone")]
public class WcsZone : WcsEntityBase
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }

    /// <summary>库区类型：拆垛机 / 四向车。</summary>
    public string? ZoneType { get; set; }

    /// <summary>巷道分配方式（0=自动，1=手动）。</summary>
    public string? AisleAssign { get; set; }
}

/// <summary>巷道设置（对应「仓库设置 → 巷道设置」）。</summary>
[Table("wcs_aisle")]
public class WcsAisle : WcsEntityBase
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>巷道类型（line / cross）。</summary>
    public string? AisleType { get; set; }

    /// <summary>宽度（cm）。</summary>
    public int Width { get; set; }

    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }
    public string? ZoneCode { get; set; }
    public string? ZoneName { get; set; }

    /// <summary>绑定设备编码。</summary>
    public string? DeviceCode { get; set; }

    /// <summary>库存状态（0=无库存，1=有库存）。</summary>
    public int StockStatus { get; set; }

    /// <summary>任务状态（0=无任务，1=有任务）。</summary>
    public int TaskStatus { get; set; }
}

/// <summary>库位设置（对应「仓库设置 → 库位设置」）。</summary>
[Table("wcs_location")]
public class WcsLocation : WcsEntityBase
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>上位编码（上位机使用的库位号）。</summary>
    public string? UpperCode { get; set; }

    /// <summary>下位编码（PLC 使用的库位号）。</summary>
    public string? LowerCode { get; set; }

    public string? WarehouseCode { get; set; }
    public string? AisleCode { get; set; }
    public string? AisleName { get; set; }

    /// <summary>前置货位（必须空才能进出的库位）。</summary>
    public string? PreLocationCode { get; set; }

    /// <summary>坐标。</summary>
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }

    /// <summary>使用频率（a / b / c）。</summary>
    public string? UseFrequency { get; set; }

    /// <summary>库存状态（0=无库存，1=有库存）。</summary>
    public int StockStatus { get; set; }

    /// <summary>任务状态（0=无任务，1=有任务）。</summary>
    public int TaskStatus { get; set; }

    /// <summary>禁用状态。</summary>
    public bool IsDisabled { get; set; }

    /// <summary>库位类型（stacker=堆垛机库位，fourway=四向车库位）。</summary>
    public string? LocationType { get; set; }
}

/// <summary>站台设置（对应「仓库设置 → 站台设置」）。</summary>
[Table("wcs_station")]
public class WcsStation : WcsEntityBase
{
    public string Code { get; set; } = string.Empty;

    /// <summary>下位站台编码。</summary>
    public string? LowerCode { get; set; }

    /// <summary>分组编码。</summary>
    public string? GroupCode { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>站台类型：入库站台 / 出库站台 / IN / OUT。</summary>
    public string? StationType { get; set; }

    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }

    /// <summary>库存状态。</summary>
    public int StockStatus { get; set; }

    /// <summary>任务状态。</summary>
    public int TaskStatus { get; set; }

    /// <summary>禁用状态。</summary>
    public bool IsDisabled { get; set; }

    /// <summary>PLC 通讯地址。</summary>
    public string? PlcIp { get; set; }

    /// <summary>PLC 地址位。</summary>
    public int Address1 { get; set; }
    public int Address2 { get; set; }
    public int Address3 { get; set; }

    /// <summary>画布 X/Y 坐标（站台监控 2D 画面定位）。</summary>
    public double CanvasX { get; set; }
    public double CanvasY { get; set; }
}
