using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities.Wcs;

/// <summary>部门（货主，对应「系统管理 → 部门管理」的树形货主结构）。</summary>
[Table("wcs_department")]
public class WcsDepartment : WcsEntityBase
{
    /// <summary>父级 Id（0 表示根）。</summary>
    public long ParentId { get; set; }

    /// <summary>货主 / 部门名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>层级路径（便于树形展开与面包屑）。</summary>
    public string? Ancestors { get; set; }

    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; } = true;
}

/// <summary>岗位（对应「系统管理 → 岗位管理」）。</summary>
[Table("wcs_post")]
public class WcsPost : WcsEntityBase
{
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; } = true;
}

/// <summary>字典类型（对应「系统管理 → 字典管理」）。</summary>
[Table("wcs_dict_type")]
public class WcsDictType : WcsEntityBase
{
    public string Name { get; set; } = string.Empty;

    /// <summary>字典类型标识（如 sys_user_sex）。</summary>
    public string DictTypeCode { get; set; } = string.Empty;

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; } = true;

    public string? Remark { get; set; }
}

/// <summary>字典数据（字典类型下的明细项）。</summary>
[Table("wcs_dict_data")]
public class WcsDictData : WcsEntityBase
{
    /// <summary>所属字典类型编码。</summary>
    public string DictTypeCode { get; set; } = string.Empty;

    /// <summary>字典标签。</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>字典键值。</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>显示样式（default / success / warning / danger）。</summary>
    public string? ListClass { get; set; }

    public int Sort { get; set; }

    public bool IsEnabled { get; set; } = true;
}

/// <summary>参数设置（对应「系统管理 → 参数设置」）。</summary>
[Table("wcs_param")]
public class WcsParam : WcsEntityBase
{
    public string Name { get; set; } = string.Empty;

    /// <summary>参数键名（唯一）。</summary>
    public string KeyName { get; set; } = string.Empty;

    /// <summary>参数键值。</summary>
    public string? KeyValue { get; set; }

    /// <summary>系统内置（内置参数不允许删除）。</summary>
    public bool IsBuiltIn { get; set; }

    public string? Remark { get; set; }
}

/// <summary>通知公告（对应「系统管理 → 通知公告」）。</summary>
[Table("wcs_notice")]
public class WcsNotice : WcsEntityBase
{
    public string Title { get; set; } = string.Empty;

    /// <summary>公告类型：通知 / 公告。</summary>
    public string? NoticeType { get; set; }

    /// <summary>公告内容。</summary>
    public string? Content { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>操作人员。</summary>
    public string? OperatorName { get; set; }
}

/// <summary>登录日志（对应「日志管理 → 登录日志」）。</summary>
[Table("wcs_login_log")]
public class WcsLoginLog : WcsEntityBase
{
    public string? UserName { get; set; }

    /// <summary>登录地址（IP）。</summary>
    public string? LoginIp { get; set; }

    /// <summary>登录地点。</summary>
    public string? LoginLocation { get; set; }

    /// <summary>浏览器。</summary>
    public string? Browser { get; set; }

    /// <summary>操作系统。</summary>
    public string? Os { get; set; }

    /// <summary>登录状态：0=失败，1=成功。</summary>
    public int LoginStatus { get; set; }

    /// <summary>操作信息（提示语）。</summary>
    public string? Message { get; set; }

    /// <summary>登录时间。</summary>
    public DateTime LoginTime { get; set; }

    /// <summary>是否已锁定（供「解锁」按钮使用）。</summary>
    public bool IsLocked { get; set; }
}

/// <summary>操作日志（对应「日志管理 → 操作日志」）。</summary>
[Table("wcs_oper_log")]
public class WcsOperLog : WcsEntityBase
{
    /// <summary>系统模块。</summary>
    public string? Module { get; set; }

    /// <summary>操作类型：新增 / 修改 / 删除 / 导出 / 生成代码 / 清空。</summary>
    public string? OperType { get; set; }

    /// <summary>操作人员。</summary>
    public string? OperatorName { get; set; }

    /// <summary>操作地址。</summary>
    public string? OperIp { get; set; }

    /// <summary>操作状态：0=失败，1=成功。</summary>
    public int OperStatus { get; set; }

    /// <summary>请求参数。</summary>
    public string? RequestBody { get; set; }

    /// <summary>返回结果。</summary>
    public string? ResponseBody { get; set; }

    /// <summary>操作时间。</summary>
    public DateTime OperTime { get; set; }
}
