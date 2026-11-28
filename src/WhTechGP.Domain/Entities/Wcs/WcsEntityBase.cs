using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities.Wcs;

/// <summary>
/// WCS 实体的公共基类：统一承载自增主键、软删除标记与审计字段。
/// <para>
/// 为什么统一基类：WCS 有 30 多张业务表，每张表都要「软删除 + 创建人/时间 + 更新人/时间」。
/// 老做法是逐表复制四个字段，一旦某张表漏了 <see cref="ISoftDelete"/>，
/// 仓储层的删除就会从软删除退化成物理删除，现场的库位/任务历史会被真删掉——
/// 这类问题在代码评审里极难发现，只能靠类型系统兜住。
/// </para>
/// </summary>
public abstract class WcsEntityBase : ISoftDelete, IHasAudit
{
    /// <summary>自增主键。</summary>
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    /// <summary>软删除标记（0=未删除，1=已删除）。</summary>
    public bool IsDeleted { get; set; }

    /// <summary>创建时间。</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>创建人。</summary>
    public string? CreatedBy { get; set; }

    /// <summary>更新时间。</summary>
    public DateTime? UpdatedAt { get; set; }

    /// <summary>更新人。</summary>
    public string? UpdatedBy { get; set; }
}
