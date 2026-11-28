using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities.Wcs;

/// <summary>设备设置（对应「设备管理 → 设备设置」）。</summary>
[Table("wcs_device")]
public class WcsDevice : WcsEntityBase
{
    /// <summary>设备编码（唯一）。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>设备名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>设备类型：拆垛机 / 扫码器 / 输送线 / RGV / 站台 / 提升机 / 四向车。</summary>
    public string? DeviceType { get; set; }

    /// <summary>通讯方式：s7 / modbus tcp / opc ua。</summary>
    public string? Protocol { get; set; }

    /// <summary>S7 类型（S1500 / S1200 / 无）。</summary>
    public string? S7Type { get; set; }

    /// <summary>通讯地址（IP）。</summary>
    public string? Host { get; set; }

    /// <summary>通讯端口。</summary>
    public int Port { get; set; }

    /// <summary>是否在线。</summary>
    public bool IsOnline { get; set; }

    /// <summary>运行状态：空闲 / 运行 / 故障。</summary>
    public string? RunStatus { get; set; }
}

/// <summary>设备属性（对应「设备管理 → 设备属性」）。</summary>
[Table("wcs_device_property")]
public class WcsDeviceProperty : WcsEntityBase
{
    /// <summary>属性编码（唯一）。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>属性名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>属性地址（PLC 寄存器地址，如 DB1.DBW0）。</summary>
    public string? Address { get; set; }

    /// <summary>方向：R=只读，W=只写，RW=读写。</summary>
    public string? Direction { get; set; }

    /// <summary>数据类型映射。</summary>
    public string? S7DataType { get; set; }
    public string? ModbusDataType { get; set; }
    public string? PlcDataType { get; set; }
    public string? JavaDataType { get; set; }

    /// <summary>从属设备编码。</summary>
    public string? DeviceCode { get; set; }

    /// <summary>从属设备名称。</summary>
    public string? DeviceName { get; set; }

    /// <summary>属性长度（寄存器个数）。</summary>
    public int Length { get; set; }

    /// <summary>读取到的属性值。</summary>
    public string? ReadValue { get; set; }

    /// <summary>读取时间。</summary>
    public DateTime? ReadTime { get; set; }

    /// <summary>待写入的属性值。</summary>
    public string? WriteValue { get; set; }

    /// <summary>写入时间。</summary>
    public DateTime? WriteTime { get; set; }
}
