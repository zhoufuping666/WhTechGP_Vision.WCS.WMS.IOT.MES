using WhTechGP.Domain.Common;
using WhTechGP.Domain.Entities.Wcs;

namespace WhTechGP.Domain.Entities.Iot;

/// <summary>
/// IoT 物联网模块实体。对应「IoT物联网」下的设备接入 / 规则引擎 / 运维管理。
/// 表名统一 iot_ 前缀。
/// </summary>

/// <summary>产品分类（对应「设备接入 → 产品分类」，树形）。</summary>
[Table("iot_product_category")]
public class IotProductCategory : WcsEntityBase
{
    public string? Name { get; set; }
    public long ParentId { get; set; }
    public int Sort { get; set; }
    public string? Status { get; set; }
    public string? Description { get; set; }
}

/// <summary>产品（对应「设备接入 → 产品管理」）。</summary>
[Table("iot_product")]
public class IotProduct : WcsEntityBase
{
    public string? ProductName { get; set; }
    public string? ProductKey { get; set; }
    public string? CategoryCode { get; set; }
    public string? Description { get; set; }
}

/// <summary>产品物模型功能（对应「设备接入 → 产品物模型」）。</summary>
[Table("iot_thing_model")]
public class IotThingModel : WcsEntityBase
{
    public string? ProductKey { get; set; }
    public string? FunctionType { get; set; }
    public string? FunctionName { get; set; }
    public string? Identifier { get; set; }
    public string? DataType { get; set; }
    public string? DataDefinition { get; set; }
}

/// <summary>设备分组（对应「设备接入 → 设备分组」）。</summary>
[Table("iot_device_group")]
public class IotDeviceGroup : WcsEntityBase
{
    public string? GroupId { get; set; }
    public string? GroupName { get; set; }
    public string? GroupStatus { get; set; }
    public string? GroupDesc { get; set; }
    public int DeviceCount { get; set; }
}

/// <summary>设备（对应「设备接入 → 设备管理」）。</summary>
[Table("iot_device")]
public class IotDevice : WcsEntityBase
{
    public string? ProductKey { get; set; }
    public string? DeviceName { get; set; }
    public string? RemarkName { get; set; }
    public string? DeviceType { get; set; }
    public string? DeviceStatus { get; set; }
    public string? DeviceGroup { get; set; }
}

/// <summary>插件配置（对应「运维管理 → 插件管理」）。</summary>
[Table("iot_plugin_config")]
public class IotPluginConfig : WcsEntityBase
{
    public string? PluginName { get; set; }
    public string? Status { get; set; }
    public string? Description { get; set; }
}

/// <summary>数据桥梁（对应「规则引擎 → 数据桥梁」）。</summary>
[Table("iot_data_bridge")]
public class IotDataBridge : WcsEntityBase
{
    public string? BridgeCode { get; set; }
    public string? BridgeName { get; set; }
    public string? BridgeDesc { get; set; }
    public string? BridgeStatus { get; set; }
    public string? BridgeDirection { get; set; }
    public string? BridgeType { get; set; }
}

/// <summary>场景联动（对应「规则引擎 → 场景联动」）。</summary>
[Table("iot_scene")]
public class IotScene : WcsEntityBase
{
    public string? SceneName { get; set; }
    public string? Description { get; set; }
    public string? Status { get; set; }
}
