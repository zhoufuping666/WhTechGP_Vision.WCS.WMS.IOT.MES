using WhTechGP.Domain.Common;
using WhTechGP.Domain.Entities.Wcs;

namespace WhTechGP.Domain.Entities.Mes;

/// <summary>
/// MES 生产制造模块 — 设备管理（dv）、工具管理（tm）分组实体。
/// </summary>

/// <summary>设备台账（对应「设备管理 → 设备台账」）。</summary>
[Table("mes_dv_machinery")]
public class MesMachinery : WcsEntityBase
{
    public string? DeviceCode { get; set; }
    public string? DeviceName { get; set; }
    public string? Brand { get; set; }
    public string? SpecModel { get; set; }
    public string? DeviceType { get; set; }
    public string? Workshop { get; set; }
    public string? DeviceStatus { get; set; }
}

/// <summary>设备类型（对应「设备管理 → 设备类型」，树形）。</summary>
[Table("mes_dv_machinery_type")]
public class MesMachineryType : WcsEntityBase
{
    public string? DeviceTypeCode { get; set; }
    public string? DeviceTypeName { get; set; }
    public long ParentId { get; set; }
    public string? Status { get; set; }
    public int Sort { get; set; }
}

/// <summary>点检保养项目（对应「设备管理 → 点检保养项目」）。</summary>
[Table("mes_dv_subject")]
public class MesSubject : WcsEntityBase
{
    public string? ProjectCode { get; set; }
    public string? ProjectName { get; set; }
    public string? ProjectType { get; set; }
    public string? ProjectContent { get; set; }
    public string? Standard { get; set; }
    public string? Status { get; set; }
}

/// <summary>点检保养方案（对应「设备管理 → 点检保养方案」）。</summary>
[Table("mes_dv_checkplan")]
public class MesCheckPlan : WcsEntityBase
{
    public string? PlanCode { get; set; }
    public string? PlanName { get; set; }
    public string? PlanType { get; set; }
    public int CycleCount { get; set; }
    public string? CycleType { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? Status { get; set; }
}

/// <summary>点检记录（对应「设备管理 → 点检记录」）。</summary>
[Table("mes_dv_check_record")]
public class MesCheckRecord : WcsEntityBase
{
    public string? DeviceCode { get; set; }
    public string? DeviceName { get; set; }
    public string? Brand { get; set; }
    public string? SpecModel { get; set; }
    public string? PlanCode { get; set; }
    public string? PlanName { get; set; }
    public DateTime? CheckTime { get; set; }
    public string? CheckBy { get; set; }
    public string? Status { get; set; }
}

/// <summary>保养记录（对应「设备管理 → 保养记录」）。</summary>
[Table("mes_dv_mainten_record")]
public class MesMaintenRecord : WcsEntityBase
{
    public string? DeviceCode { get; set; }
    public string? DeviceName { get; set; }
    public string? Brand { get; set; }
    public string? SpecModel { get; set; }
    public string? PlanName { get; set; }
    public DateTime? MaintainTime { get; set; }
    public string? MaintainBy { get; set; }
    public string? Status { get; set; }
}

/// <summary>维修单（对应「设备管理 → 维修单」）。</summary>
[Table("mes_dv_repair")]
public class MesRepair : WcsEntityBase
{
    public string? RepairNo { get; set; }
    public string? RepairName { get; set; }
    public string? DeviceCode { get; set; }
    public string? DeviceName { get; set; }
    public DateTime? RepairReportDate { get; set; }
    public DateTime? RepairDoneDate { get; set; }
    public DateTime? AcceptDate { get; set; }
    public string? RepairResult { get; set; }
    public string? RepairBy { get; set; }
    public string? AcceptBy { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>工装夹具台账（对应「工具管理 → 工装夹具台账」）。</summary>
[Table("mes_tm_tool")]
public class MesTool : WcsEntityBase
{
    public string? ToolCode { get; set; }
    public string? ToolName { get; set; }
    public string? Brand { get; set; }
    public string? SpecModel { get; set; }
    public string? ToolType { get; set; }
    public decimal StockQty { get; set; }
    public decimal AvailableQty { get; set; }
    public string? MaintainType { get; set; }
    public DateTime? NextMaintain { get; set; }
    public string? Status { get; set; }
}

/// <summary>工具类型（对应「工具管理 → 工具类型设置」）。</summary>
[Table("mes_tm_tool_type")]
public class MesToolType : WcsEntityBase
{
    public string? TypeCode { get; set; }
    public string? TypeName { get; set; }
    public bool IsCodeManaged { get; set; }
    public string? MaintainType { get; set; }
    public string? MaintainCycle { get; set; }
    public string? Remark { get; set; }
}
