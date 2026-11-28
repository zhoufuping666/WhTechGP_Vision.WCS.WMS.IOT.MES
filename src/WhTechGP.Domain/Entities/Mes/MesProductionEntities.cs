using WhTechGP.Domain.Common;
using WhTechGP.Domain.Entities.Wcs;

namespace WhTechGP.Domain.Entities.Mes;

/// <summary>
/// MES 生产制造模块 — 生产管理（pro）、质量管理（qc）、排班管理（cal）分组实体。
/// </summary>

/// <summary>生产工单（对应「生产管理 → 生产工单」）。</summary>
[Table("mes_pro_work_order")]
public class MesWorkOrder : WcsEntityBase
{
    public string? WorkOrderCode { get; set; }
    public string? WorkOrderName { get; set; }
    public string? WorkOrderType { get; set; }
    public string? WorkOrderSource { get; set; }
    public string? SourceDocNo { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public string? SpecModel { get; set; }
    public string? Unit { get; set; }
    public decimal WorkOrderQty { get; set; }
    public decimal ProducedQty { get; set; }
    public string? ClientCode { get; set; }
    public string? ClientName { get; set; }
    public DateTime? RequiredDate { get; set; }
    public string? WorkOrderStatus { get; set; }
}

/// <summary>工序设置（对应「生产管理 → 工序设置」）。</summary>
[Table("mes_pro_process")]
public class MesProcess : WcsEntityBase
{
    public string? ProcessCode { get; set; }
    public string? ProcessName { get; set; }
    public string? Status { get; set; }
    public string? Remark { get; set; }
}

/// <summary>工艺流程（对应「生产管理 → 工艺流程」）。</summary>
[Table("mes_pro_route")]
public class MesRoute : WcsEntityBase
{
    public string? RouteCode { get; set; }
    public string? RouteName { get; set; }
    public string? RouteDesc { get; set; }
    public string? Status { get; set; }
    public string? Remark { get; set; }
}

/// <summary>生产排产（对应「生产管理 → 生产排产」）。</summary>
[Table("mes_pro_task")]
public class MesProductionTask : WcsEntityBase
{
    public string? WorkOrderCode { get; set; }
    public string? WorkOrderName { get; set; }
    public string? WorkOrderSource { get; set; }
    public string? SourceDocNo { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public string? SpecModel { get; set; }
    public string? Unit { get; set; }
    public decimal WorkOrderQty { get; set; }
    public decimal AdjustedQty { get; set; }
    public decimal ProducedQty { get; set; }
    public string? ClientCode { get; set; }
    public string? ClientName { get; set; }
    public DateTime? RequiredDate { get; set; }
    public string? ScheduleStatus { get; set; }
}

/// <summary>生产报工（对应「生产管理 → 生产报工」）。</summary>
[Table("mes_pro_feedback")]
public class MesFeedback : WcsEntityBase
{
    public string? FeedbackNo { get; set; }
    public string? FeedbackType { get; set; }
    public string? Workstation { get; set; }
    public string? Process { get; set; }
    public string? WorkOrderCode { get; set; }
    public string? ProductMaterialCode { get; set; }
    public string? ProductMaterialName { get; set; }
    public string? SpecModel { get; set; }
    public string? Unit { get; set; }
    public decimal FeedbackQty { get; set; }
    public string? FeedbackBy { get; set; }
    public DateTime? FeedbackTime { get; set; }
    public string? AuditBy { get; set; }
    public string? Status { get; set; }
}

/// <summary>工序流转（对应「生产管理 → 工序流转」）。</summary>
[Table("mes_pro_card")]
public class MesCard : WcsEntityBase
{
    public string? CardCode { get; set; }
    public string? WorkOrderNo { get; set; }
    public string? WorkOrderName { get; set; }
    public string? BatchNo { get; set; }
    public string? ProductMaterialCode { get; set; }
    public string? ProductMaterialName { get; set; }
    public string? SpecModel { get; set; }
    public string? Unit { get; set; }
    public decimal CardQty { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>安灯呼叫（对应「生产管理 → 安灯呼叫」）。</summary>
[Table("mes_pro_andon")]
public class MesAndon : WcsEntityBase
{
    public string? WorkstationCode { get; set; }
    public string? WorkstationName { get; set; }
    public string? WorkOrderCode { get; set; }
    public string? ProcessName { get; set; }
    public string? Initiator { get; set; }
    public DateTime? InitiateTime { get; set; }
    public string? CallReason { get; set; }
    public string? Level { get; set; }
    public DateTime? HandleTime { get; set; }
    public string? Handler { get; set; }
    public string? HandleStatus { get; set; }
}

/// <summary>工作记录（对应「生产管理 → 工作记录」）。</summary>
[Table("mes_pro_workrecord")]
public class MesWorkRecord : WcsEntityBase
{
    public string? Code { get; set; }
    public string? User { get; set; }
    public string? WorkstationCode { get; set; }
    public string? WorkstationName { get; set; }
    public string? OperType { get; set; }
}

/// <summary>常见缺陷（对应「质量管理 → 常见缺陷」）。</summary>
[Table("mes_qc_defect")]
public class MesDefect : WcsEntityBase
{
    public string? DefectCode { get; set; }
    public string? DefectDesc { get; set; }
    public string? IndicatorType { get; set; }
    public string? DefectLevel { get; set; }
    public string? Remark { get; set; }
}

/// <summary>检测项设置（对应「质量管理 → 检测项设置」）。</summary>
[Table("mes_qc_indicator")]
public class MesIndicator : WcsEntityBase
{
    public string? IndicatorCode { get; set; }
    public string? IndicatorName { get; set; }
    public string? IndicatorType { get; set; }
    public string? CheckTool { get; set; }
    public string? ResultValueType { get; set; }
    public string? Remark { get; set; }
}

/// <summary>质检方案（对应「质量管理 → 质检方案」）。</summary>
[Table("mes_qc_template")]
public class MesQcTemplate : WcsEntityBase
{
    public string? PlanCode { get; set; }
    public string? PlanName { get; set; }
    public string? CheckCategory { get; set; }
    public string? Status { get; set; }
    public string? Remark { get; set; }
}

/// <summary>待检任务（对应「质量管理 → 待检任务」）。</summary>
[Table("mes_qc_pending_inspect")]
public class MesPendingInspect : WcsEntityBase
{
    public string? SourceDocType { get; set; }
    public string? SourceDocNo { get; set; }
    public string? InspectType { get; set; }
    public string? MaterialCode { get; set; }
    public string? MaterialName { get; set; }
    public string? SpecModel { get; set; }
    public decimal PendingQty { get; set; }
    public string? Unit { get; set; }
}

/// <summary>来料检验（对应「质量管理 → 来料检验」）。</summary>
[Table("mes_qc_iqc")]
public class MesIqc : WcsEntityBase
{
    public string? IqcNo { get; set; }
    public string? IqcName { get; set; }
    public string? VendorShortName { get; set; }
    public string? VendorBatchNo { get; set; }
    public string? ProductMaterialCode { get; set; }
    public string? ProductMaterialName { get; set; }
    public decimal ReceiveQty { get; set; }
    public decimal CheckQty { get; set; }
    public decimal UnqualifiedQty { get; set; }
    public string? CheckResult { get; set; }
    public DateTime? IncomingDate { get; set; }
    public DateTime? CheckDate { get; set; }
    public string? CheckBy { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>过程检验（对应「质量管理 → 过程检验」）。</summary>
[Table("mes_qc_ipqc")]
public class MesIpqc : WcsEntityBase
{
    public string? InspectNo { get; set; }
    public string? InspectName { get; set; }
    public string? InspectType { get; set; }
    public string? WorkOrderNo { get; set; }
    public string? ProductMaterialCode { get; set; }
    public string? ProductMaterialName { get; set; }
    public string? SpecModel { get; set; }
    public string? Unit { get; set; }
    public decimal CheckQty { get; set; }
    public string? CheckResult { get; set; }
    public DateTime? CheckDate { get; set; }
    public string? CheckBy { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>退料检验（对应「质量管理 → 退料检验」）。</summary>
[Table("mes_qc_rqc")]
public class MesRqc : WcsEntityBase
{
    public string? InspectNo { get; set; }
    public string? InspectName { get; set; }
    public string? SourceDocType { get; set; }
    public string? SourceDocCode { get; set; }
    public string? ProductMaterialCode { get; set; }
    public string? ProductMaterialName { get; set; }
    public string? SpecModel { get; set; }
    public string? Unit { get; set; }
    public string? BatchNo { get; set; }
    public string? CheckResult { get; set; }
    public DateTime? CheckDate { get; set; }
    public string? CheckBy { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>出货检验（对应「质量管理 → 出货检验」）。</summary>
[Table("mes_qc_oqc")]
public class MesOqc : WcsEntityBase
{
    public string? InspectNo { get; set; }
    public string? InspectName { get; set; }
    public string? ClientName { get; set; }
    public string? BatchNo { get; set; }
    public string? ProductMaterialCode { get; set; }
    public string? ProductMaterialName { get; set; }
    public string? SpecModel { get; set; }
    public string? Unit { get; set; }
    public decimal ShipQuantity { get; set; }
    public decimal CheckQty { get; set; }
    public decimal UnqualifiedQty { get; set; }
    public string? CheckResult { get; set; }
    public DateTime? OutputDate { get; set; }
    public DateTime? CheckDate { get; set; }
    public string? CheckBy { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>批次追溯（对应「质量管理 → 批次追溯」）。</summary>
[Table("mes_qc_batch_trace")]
public class MesBatchTrace : WcsEntityBase
{
    public string? BatchNo { get; set; }
    public string? ProductMaterialCode { get; set; }
    public string? ProductMaterialName { get; set; }
    public string? SpecModel { get; set; }
    public string? Unit { get; set; }
    public string? VendorCode { get; set; }
    public string? VendorName { get; set; }
    public string? ClientCode { get; set; }
    public string? ClientName { get; set; }
    public string? SalesOrderNo { get; set; }
    public string? PurchaseOrderNo { get; set; }
}

/// <summary>班组设置（对应「排班管理 → 班组设置」）。</summary>
[Table("mes_cal_team")]
public class MesTeam : WcsEntityBase
{
    public string? TeamCode { get; set; }
    public string? TeamName { get; set; }
    public string? TeamType { get; set; }
    public string? Remark { get; set; }
}

/// <summary>排班计划（对应「排班管理 → 排班计划」）。</summary>
[Table("mes_cal_plan")]
public class MesCalPlan : WcsEntityBase
{
    public string? PlanCode { get; set; }
    public string? PlanName { get; set; }
    public string? TeamType { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? ShiftMode { get; set; }
    public string? RotationMode { get; set; }
    public string? DocStatus { get; set; }
}

/// <summary>节假日设置（对应「排班管理 → 节假日设置」）。</summary>
[Table("mes_cal_holiday")]
public class MesHoliday : WcsEntityBase
{
    public DateTime? HolidayDate { get; set; }
    public string? HolidayName { get; set; }
    public string? Remark { get; set; }
}
