using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities;

/// <summary>
/// 系统运行配置项（运行时可改，存库）。
/// 现场调试 WCS/MES 时，很多参数（心跳周期、重连间隔、扫描前缀）必须能不重启生效。
/// </summary>
[Table("settings")]
public class SystemSetting
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    /// <summary>分组（如 Wcs.Devices、Mes.Report）。</summary>
    public string Category { get; set; } = "General";

    /// <summary>配置键。</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>配置值（字符串存储，读取时按 ValueType 转换）。</summary>
    public string? Value { get; set; }

    /// <summary>值类型：String / Int / Double / Bool / Json。</summary>
    public string ValueType { get; set; } = "String";

    /// <summary>默认值（用于「恢复默认」）。</summary>
    public string? DefaultValue { get; set; }

    public string? Description { get; set; }

    /// <summary>是否允许在运行期修改。</summary>
    public bool IsEditable { get; set; } = true;

    public DateTime? UpdatedAt { get; set; }

    public string? UpdatedBy { get; set; }
}

/// <summary>告警状态。</summary>
public enum AlarmState
{
    /// <summary>活动中（未确认）。</summary>
    Active = 0,

    /// <summary>已确认但未消除。</summary>
    Acknowledged = 1,

    /// <summary>已消除。</summary>
    Cleared = 2,
}

/// <summary>
/// 告警记录。WCS 设备故障、MES 质量越限、接口断连都统一收敛到这里，
/// 支撑「告警确认/消除」「重复计数」「按等级统计」的工业软件基本诉求。
/// </summary>
[Table("alarms")]
public class AlarmEntry
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    /// <summary>告警码（设备号+故障码等，同一告警码用于聚合去重）。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>告警源（设备/模块）。</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>等级：Info / Warning / Error / Critical。</summary>
    public string Level { get; set; } = "Error";

    public string Message { get; set; } = string.Empty;

    public string State { get; set; } = nameof(AlarmState.Active);

    /// <summary>重复发生次数（同一 Code 未消除前累加）。</summary>
    public int Count { get; set; } = 1;

    public DateTime OccurredAt { get; set; } = DateTime.Now;

    public DateTime? AcknowledgedAt { get; set; }

    public string? AcknowledgedBy { get; set; }

    public DateTime? ClearedAt { get; set; }

    /// <summary>附加数据（JSON，如任务号、工位、实测值）。</summary>
    public string? Data { get; set; }
}

/// <summary>
/// 审计日志：记录「谁在什么时候对什么数据做了什么」。
/// MES 的追溯要求、WMS 的库存变更审计都依赖它。
/// </summary>
[Table("audit_logs")]
public class AuditLog
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    public long? UserId { get; set; }

    public string? UserName { get; set; }

    /// <summary>操作类型：Create / Update / Delete / Login / Logout / Execute。</summary>
    public string Action { get; set; } = "Update";

    /// <summary>业务对象（表名或业务名）。</summary>
    public string? EntityName { get; set; }

    /// <summary>业务对象主键。</summary>
    public string? EntityId { get; set; }

    public string? Description { get; set; }

    /// <summary>变更前值（JSON，可选）。</summary>
    public string? OldValue { get; set; }

    /// <summary>变更后值（JSON，可选）。</summary>
    public string? NewValue { get; set; }

    public string? IpAddress { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>
/// 单据流水号计数器。按「键 + 业务日期」维度自增，
/// 配合数据库 UPSERT 保证多客户端并发不重号。
/// </summary>
[Table("sequences")]
public class SequenceCounter
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    /// <summary>序列键（如 MO、INBOUND、WCS_TASK）。</summary>
    public string SeqKey { get; set; } = string.Empty;

    /// <summary>业务日期（按天重置流水）。</summary>
    public DateTime BusinessDate { get; set; }

    /// <summary>当前已用最大值。</summary>
    public long CurrentValue { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// 角色操作权限（按钮/接口级权限码）。
/// 菜单权限只能控制「能不能进页面」，工业软件还需要控制「能不能点下发/强制完成」。
/// </summary>
[Table("role_permissions")]
public class RolePermission
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    public long RoleId { get; set; }

    /// <summary>权限码，如 <c>wcs.task.forceComplete</c>。</summary>
    public string PermissionCode { get; set; } = string.Empty;

    public string? Description { get; set; }
}
