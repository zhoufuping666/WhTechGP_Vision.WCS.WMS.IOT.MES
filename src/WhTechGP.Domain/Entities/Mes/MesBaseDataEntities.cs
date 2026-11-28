using WhTechGP.Domain.Common;
using WhTechGP.Domain.Entities.Wcs;

namespace WhTechGP.Domain.Entities.Mes;

/// <summary>
/// MES 生产制造模块 — 基础数据（md）分组实体。
/// 表名统一 mes_ 前缀。
/// </summary>

/// <summary>物料产品（对应「物料产品管理」）。</summary>
[Table("mes_item")]
public class MesItem : WcsEntityBase
{
    public string? MaterialCode { get; set; }
    public string? MaterialName { get; set; }
    public string? SpecModel { get; set; }
    public string? Unit { get; set; }
    public string? MaterialCategory { get; set; }
    public string? MaterialType { get; set; }
    public decimal SafetyStock { get; set; }
    public string? Status { get; set; }
}

/// <summary>物料产品分类（对应「物料产品分类」，树形）。</summary>
[Table("mes_item_type")]
public class MesItemType : WcsEntityBase
{
    public string? CategoryCode { get; set; }
    public string? CategoryName { get; set; }
    public long ParentId { get; set; }
    public string? MaterialType { get; set; }
    public int Sort { get; set; }
    public string? Status { get; set; }
}

/// <summary>计量单位（对应「计量单位」）。</summary>
[Table("mes_unit_measure")]
public class MesUnitMeasure : WcsEntityBase
{
    public string? UnitCode { get; set; }
    public string? UnitName { get; set; }
    public bool IsMainUnit { get; set; }
    public decimal ConvertRate { get; set; }
    public string? Status { get; set; }
    public string? Remark { get; set; }
}

/// <summary>客户（对应「客户管理」）。</summary>
[Table("mes_client")]
public class MesClient : WcsEntityBase
{
    public string? ClientCode { get; set; }
    public string? ClientName { get; set; }
    public string? ClientShortName { get; set; }
    public string? EnglishName { get; set; }
    public string? ClientType { get; set; }
    public string? ClientPhone { get; set; }
    public string? Contact1 { get; set; }
    public string? Contact1Phone { get; set; }
    public string? Status { get; set; }
}

/// <summary>供应商（对应「供应商管理」）。</summary>
[Table("mes_vendor")]
public class MesVendor : WcsEntityBase
{
    public string? VendorCode { get; set; }
    public string? VendorName { get; set; }
    public string? VendorShortName { get; set; }
    public string? EnglishName { get; set; }
    public string? VendorLevel { get; set; }
    public decimal VendorScore { get; set; }
    public string? VendorPhone { get; set; }
    public string? Status { get; set; }
    public string? Remark { get; set; }
}

/// <summary>工作站（对应「工作站设置」）。</summary>
[Table("mes_workstation")]
public class MesWorkstation : WcsEntityBase
{
    public string? WorkstationCode { get; set; }
    public string? WorkstationName { get; set; }
    public string? WorkstationLocation { get; set; }
    public string? Workshop { get; set; }
    public string? Process { get; set; }
    public string? Status { get; set; }
}

/// <summary>编码规则（对应「编码规则」）。</summary>
[Table("mes_auto_code")]
public class MesAutoCode : WcsEntityBase
{
    public string? RuleCode { get; set; }
    public string? RuleName { get; set; }
    public string? RuleDesc { get; set; }
    public int MaxLength { get; set; }
    public bool IsPadding { get; set; }
    public string? Status { get; set; }
    public string? Remark { get; set; }
}

/// <summary>车间（对应「车间设置」）。</summary>
[Table("mes_workshop")]
public class MesWorkshop : WcsEntityBase
{
    public string? WorkshopCode { get; set; }
    public string? WorkshopName { get; set; }
    public decimal AreaSize { get; set; }
    public string? Manager { get; set; }
    public string? Status { get; set; }
    public string? Remark { get; set; }
}
