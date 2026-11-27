namespace WhTechGP.Domain.Common;

/// <summary>
/// 标记实体对应的数据库表名。
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class TableAttribute : Attribute
{
    public string Name { get; }

    public TableAttribute(string name)
    {
        Name = name;
    }
}

/// <summary>
/// 标记实体的主键属性（默认约定为 Id）。
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class KeyAttribute : Attribute
{
}

/// <summary>
/// 标记该属性在插入时忽略（如自增主键）。
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class IgnoreInsertAttribute : Attribute
{
}
