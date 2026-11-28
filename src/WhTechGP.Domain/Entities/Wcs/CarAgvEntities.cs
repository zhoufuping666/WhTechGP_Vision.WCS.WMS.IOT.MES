using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities.Wcs;

/// <summary>车型号（对应「四向车AGV → 车型号」）。</summary>
[Table("wcs_car_model")]
public class WcsCarModel : WcsEntityBase
{
    /// <summary>品牌。</summary>
    public string? Brand { get; set; }

    /// <summary>型号。</summary>
    public string? Model { get; set; }

    /// <summary>最大行驶速度（m/s）。</summary>
    public decimal MaxSpeed { get; set; }

    /// <summary>载重能力（kg）。</summary>
    public decimal LoadCapacity { get; set; }

    /// <summary>最小充电电量（%）。</summary>
    public decimal MinChargePower { get; set; }

    /// <summary>空闲时充电电量（%）。</summary>
    public decimal IdleChargePower { get; set; }
}

/// <summary>提升机（对应「四向车AGV → 提升机」）。</summary>
[Table("wcs_hoist")]
public class WcsHoist : WcsEntityBase
{
    /// <summary>提升机编号。</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>设备型号。</summary>
    public string? DeviceModel { get; set; }

    /// <summary>设备位置。</summary>
    public string? DevicePosition { get; set; }

    /// <summary>接驳位置。</summary>
    public string? DockPosition { get; set; }

    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }

    /// <summary>当前状态：空闲 / 运行中 / 维护中。</summary>
    public string? CurrentStatus { get; set; }

    /// <summary>当前层数。</summary>
    public int CurrentFloor { get; set; }

    /// <summary>目标层数。</summary>
    public int TargetFloor { get; set; }

    /// <summary>运行方向：上行 / 下行 / 停止。</summary>
    public string? RunDirection { get; set; }

    /// <summary>负载状态：空载 / 满载。</summary>
    public string? LoadStatus { get; set; }

    /// <summary>当前任务 ID。</summary>
    public string? CurrentTaskId { get; set; }

    /// <summary>累计运行时长（小时）。</summary>
    public decimal TotalRunHours { get; set; }
}

/// <summary>RcsCarHandle（对应「四向车AGV → RcsCarHandle」，外部系统下发的车辆句柄表）。</summary>
[Table("wcs_rcs_car_handle")]
public class WcsRcsCarHandle : WcsEntityBase
{
    /// <summary>车辆编号。</summary>
    public string? CarCode { get; set; }

    /// <summary>句柄值（外部 RCS 系统的车辆标识）。</summary>
    public string? HandleValue { get; set; }

    /// <summary>状态。</summary>
    public string? Status { get; set; }

    /// <summary>备注。</summary>
    public string? Remark { get; set; }
}

/// <summary>四向车 / AGV（对应「四向车AGV → 四向车AGV」）。</summary>
[Table("wcs_car")]
public class WcsCar : WcsEntityBase
{
    /// <summary>车辆编码（现场习惯直接用编号作为名称，如 5042）。</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>车辆类型（对应车型号）。</summary>
    public string? CarType { get; set; }

    /// <summary>是否在线。</summary>
    public bool IsOnline { get; set; }

    /// <summary>当前位置。</summary>
    public string? CurrentPosition { get; set; }

    /// <summary>目标位置。</summary>
    public string? TargetPosition { get; set; }

    /// <summary>电量（%）。</summary>
    public decimal Battery { get; set; }

    /// <summary>是否充电中。</summary>
    public bool IsCharging { get; set; }

    /// <summary>负载状态：空载 / 满载。</summary>
    public string? LoadStatus { get; set; }

    /// <summary>任务状态：空闲 / 执行中。</summary>
    public string? TaskStatus { get; set; }

    /// <summary>禁用状态。</summary>
    public bool IsDisabled { get; set; }
}

/// <summary>充电桩（对应「四向车AGV → 充电桩」）。</summary>
[Table("wcs_charger")]
public class WcsCharger : WcsEntityBase
{
    public string Code { get; set; } = string.Empty;

    /// <summary>位置 ID。</summary>
    public string? PositionId { get; set; }

    public string? WarehouseCode { get; set; }

    /// <summary>使用的车子类型。</summary>
    public string? CarType { get; set; }

    /// <summary>当前充电的车子。</summary>
    public string? CurrentCar { get; set; }

    /// <summary>禁用状态。</summary>
    public bool IsDisabled { get; set; }
}
