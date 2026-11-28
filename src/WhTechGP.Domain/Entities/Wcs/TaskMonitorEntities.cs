using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities.Wcs;

/// <summary>库位日志记录（对应「任务监控 → 库位日志记录」）。</summary>
[Table("wcs_location_log")]
public class WcsLocationLog : WcsEntityBase
{
    public long LocationId { get; set; }

    public string? LocationCode { get; set; }

    public string? WarehouseCode { get; set; }

    /// <summary>日志内容。</summary>
    public string Content { get; set; } = string.Empty;
}

/// <summary>站台日志（对应「任务监控 → 站台日志」）。</summary>
[Table("wcs_station_log")]
public class WcsStationLog : WcsEntityBase
{
    public string? WarehouseCode { get; set; }

    public string? StationCode { get; set; }

    /// <summary>日志内容。</summary>
    public string Content { get; set; } = string.Empty;
}

/// <summary>托盘流转记录（对应「任务监控 → 托盘记录」时间线）。</summary>
[Table("wcs_pallet_record")]
public class WcsPalletRecord : WcsEntityBase
{
    public string PalletCode { get; set; } = string.Empty;

    /// <summary>记录内容（如「托盘 #1 - 上架完成」）。</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>记录序号（同托盘内的流转次序）。</summary>
    public int Sequence { get; set; }

    public string? WarehouseCode { get; set; }

    public string? LocationCode { get; set; }
}

/// <summary>WCS 任务（对应「任务监控 → WCS任务」，与历史任务共用结构）。</summary>
[Table("wcs_task")]
public class WcsTask : WcsEntityBase
{
    /// <summary>任务编号（业务主键，如 2609150001）。</summary>
    public string TaskNo { get; set; } = string.Empty;

    /// <summary>WMS 任务号。</summary>
    public string? WmsTaskNo { get; set; }

    /// <summary>任务状态：0=待执行，1=执行中，2=已完成，3=异常，4=已取消。</summary>
    public int TaskStatus { get; set; }

    public string? WarehouseCode { get; set; }
    public string? WarehouseName { get; set; }

    /// <summary>任务类型编码。</summary>
    public string? TaskTypeCode { get; set; }

    /// <summary>任务类型名称。</summary>
    public string? TaskTypeName { get; set; }

    /// <summary>托盘编码。</summary>
    public string? PalletCode { get; set; }

    /// <summary>托盘类型。</summary>
    public string? PalletTypeName { get; set; }

    /// <summary>起始位置。</summary>
    public string? FromLocation { get; set; }

    /// <summary>目标位置。</summary>
    public string? ToLocation { get; set; }

    /// <summary>车辆信息（执行该任务的车辆名称）。</summary>
    public string? VehicleName { get; set; }

    /// <summary>完成时间。</summary>
    public DateTime? FinishedAt { get; set; }

    /// <summary>备注。</summary>
    public string? Remark { get; set; }

    /// <summary>是否为历史任务（0=活动任务，1=已归档历史）。</summary>
    public bool IsHistory { get; set; }
}

/// <summary>设备回传（对应「任务监控 → 设备回传」）。</summary>
[Table("wcs_device_return")]
public class WcsDeviceReturn : WcsEntityBase
{
    /// <summary>设备任务编码。</summary>
    public string? DeviceTaskCode { get; set; }

    /// <summary>状态：COMPLETED / PROCESSING / INIT。</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>当前位置。</summary>
    public string? CurrentPosition { get; set; }

    /// <summary>类型。</summary>
    public string? ReturnType { get; set; }

    /// <summary>回传时间。</summary>
    public DateTime ReturnTime { get; set; }

    /// <summary>备注数据（原始报文）。</summary>
    public string? PayloadData { get; set; }

    /// <summary>设备名（车辆/提升机名称）。</summary>
    public string? DeviceName { get; set; }
}

/// <summary>接口记录（对应「任务监控 → 接口记录」）。</summary>
[Table("wcs_interface_record")]
public class WcsInterfaceRecord : WcsEntityBase
{
    /// <summary>接口名称。</summary>
    public string? InterfaceName { get; set; }

    /// <summary>接口路径。</summary>
    public string? InterfacePath { get; set; }

    /// <summary>发送方。</summary>
    public string? Sender { get; set; }

    /// <summary>接收方。</summary>
    public string? Receiver { get; set; }

    /// <summary>通讯时间。</summary>
    public DateTime? SendTime { get; set; }

    /// <summary>结束时间。</summary>
    public DateTime? EndTime { get; set; }

    /// <summary>发送次数。</summary>
    public int SendCount { get; set; }

    /// <summary>发送状态：0=失败，1=成功。</summary>
    public int SendStatus { get; set; }

    /// <summary>请求参数（JSON 报文）。</summary>
    public string? RequestBody { get; set; }

    /// <summary>返回值（JSON 报文）。</summary>
    public string? ResponseBody { get; set; }

    /// <summary>发送结果描述。</summary>
    public string? SendResult { get; set; }
}
