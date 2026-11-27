namespace WhTechGP.Domain.Common;

/// <summary>软删除：删除时置位标记而非物理删除，保证 MES/WCS 数据可追溯。</summary>
public interface ISoftDelete
{
    bool IsDeleted { get; set; }
}

/// <summary>审计字段：记录创建人/时间、最后修改人/时间。</summary>
public interface IHasAudit
{
    DateTime CreatedAt { get; set; }
    string? CreatedBy { get; set; }
    DateTime? UpdatedAt { get; set; }
    string? UpdatedBy { get; set; }
}

/// <summary>乐观并发：版本号由仓储自动维护，防止多工位同时编辑互相覆盖。</summary>
public interface IHasVersion
{
    int RowVersion { get; set; }
}

/// <summary>多租户隔离（集团型 MES/多仓 WMS 可用）。</summary>
public interface IHasTenant
{
    string? TenantId { get; set; }
}

/// <summary>标记该属性为乐观并发控制列。</summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class VersionAttribute : Attribute
{
}

/// <summary>标记该属性参与插入（默认全部公共读写属性参与）。</summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class ColumnAttribute : Attribute
{
    public string? Name { get; }

    public ColumnAttribute()
    {
    }

    public ColumnAttribute(string name) => Name = name;
}
