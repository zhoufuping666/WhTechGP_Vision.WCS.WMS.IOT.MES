using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities;

/// <summary>
/// 通用日志实体（对应 logs 表）。
/// </summary>
[Table("logs")]
public class LogEntry
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    /// <summary>日志级别：Trace / Debug / Info / Warn / Error / Fatal。</summary>
    public string Level { get; set; } = "Info";

    /// <summary>日志内容。</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>异常详情（可选）。</summary>
    public string? ExceptionText { get; set; }

    /// <summary>来源（模块 / 方法名，可选）。</summary>
    public string? Source { get; set; }

    /// <summary>操作用户 Id（可选）。</summary>
    public long? UserId { get; set; }

    /// <summary>操作用户名（可选）。</summary>
    public string? UserName { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
