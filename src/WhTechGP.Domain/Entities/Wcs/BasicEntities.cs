using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities.Wcs;

/// <summary>托盘类型（对应「基础信息 → 托盘类型」）。</summary>
[Table("wcs_pallet_type")]
public class WcsPalletType : WcsEntityBase
{
    /// <summary>类型编码（唯一）。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>类型名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>托盘自重（kg）。</summary>
    public decimal PalletWeight { get; set; }

    /// <summary>托盘承重（kg）。</summary>
    public decimal LoadCapacity { get; set; }

    /// <summary>长（cm）。</summary>
    public decimal Length { get; set; }

    /// <summary>宽（cm）。</summary>
    public decimal Width { get; set; }

    /// <summary>高（cm）。</summary>
    public decimal Height { get; set; }
}

/// <summary>托盘信息（对应「基础信息 → 托盘信息」）。</summary>
[Table("wcs_pallet")]
public class WcsPallet : WcsEntityBase
{
    /// <summary>托盘编码（唯一）。</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? WarehouseCode { get; set; }

    /// <summary>当前位置（库位编码 / 站台编码 / 车辆名称）。</summary>
    public string? CurrentPosition { get; set; }

    /// <summary>类型编码。</summary>
    public string? TypeCode { get; set; }

    /// <summary>类型名称。</summary>
    public string? TypeName { get; set; }

    /// <summary>父级托盘编码（子母托盘场景）。</summary>
    public string? ParentPalletCode { get; set; }

    /// <summary>是否存货。</summary>
    public bool HasGoods { get; set; }

    /// <summary>托盘状态（0=在库，1=出库，2=锁定）。</summary>
    public int PalletStatus { get; set; }

    /// <summary>当前重量（kg）。</summary>
    public decimal Weight { get; set; }
}

/// <summary>扫码器（对应「基础信息 → 扫码器」）。</summary>
[Table("wcs_scanner")]
public class WcsScanner : WcsEntityBase
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }

    /// <summary>位置编码（绑定的库位/站台）。</summary>
    public string? LocationCode { get; set; }

    /// <summary>最近扫描值。</summary>
    public string? ScanValue { get; set; }

    /// <summary>请求目的地。</summary>
    public string? RequestDestination { get; set; }

    /// <summary>执行命令。</summary>
    public string? ExecCommand { get; set; }

    /// <summary>事件处理状态（0=未处理，1=已处理）。</summary>
    public int HandleStatus { get; set; }

    /// <summary>执行器（流程处理器名称）。</summary>
    public string? Executor { get; set; }
}

/// <summary>呼叫盒（对应「基础信息 → 呼叫盒」）。</summary>
[Table("wcs_call_box")]
public class WcsCallBox : WcsEntityBase
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }

    /// <summary>位置编码。</summary>
    public string? LocationCode { get; set; }

    /// <summary>IP 地址。</summary>
    public string? Ip { get; set; }

    /// <summary>处理器（执行器名称）。</summary>
    public string? Handler { get; set; }
}

/// <summary>物料类型（对应「基础信息 → 物料类型」）。</summary>
[Table("wcs_material_type")]
public class WcsMaterialType : WcsEntityBase
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>父级类型 Id（0 表示根）。</summary>
    public long ParentId { get; set; }

    /// <summary>父级类型名称。</summary>
    public string? ParentName { get; set; }
}

/// <summary>物料信息（对应「基础信息 → 物料信息」）。</summary>
[Table("wcs_material")]
public class WcsMaterial : WcsEntityBase
{
    /// <summary>物料编码（唯一）。</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>物料类型编码。</summary>
    public string? TypeCode { get; set; }

    /// <summary>规格。</summary>
    public string? Specification { get; set; }

    /// <summary>型号。</summary>
    public string? Model { get; set; }

    /// <summary>上架策略。</summary>
    public string? PutawayStrategy { get; set; }

    /// <summary>使用频率（a / b / c）。</summary>
    public string? UseFrequency { get; set; }
}

/// <summary>策略配置（对应「基础信息 → 策略配置」）。</summary>
[Table("wcs_strategy")]
public class WcsStrategy : WcsEntityBase
{
    /// <summary>策略编码。</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>是否匹配 abc 频率。</summary>
    public bool MatchAbc { get; set; }

    /// <summary>巷道策略。</summary>
    public string? AisleStrategy { get; set; }

    /// <summary>X 向策略。</summary>
    public string? XStrategy { get; set; }

    /// <summary>Y 向策略。</summary>
    public string? YStrategy { get; set; }

    /// <summary>Z 向策略。</summary>
    public string? ZStrategy { get; set; }

    /// <summary>系统内置（内置策略不允许删除）。</summary>
    public bool IsBuiltIn { get; set; }
}

/// <summary>报警代码（对应「基础信息 → 报警代码」）。</summary>
[Table("wcs_alarm_code")]
public class WcsAlarmCode : WcsEntityBase
{
    /// <summary>报警编码（唯一）。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>设备类型（拆垛机 / 输送线 / 提升机 / 四向车）。</summary>
    public string? DeviceType { get; set; }

    /// <summary>报警内容。</summary>
    public string Content { get; set; } = string.Empty;
}
