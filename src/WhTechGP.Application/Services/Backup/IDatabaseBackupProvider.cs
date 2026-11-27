using System.Data.Common;
using WhTechGP.Core;
using WhTechGP.Infrastructure.Data;

namespace WhTechGP.Application.Services;

/// <summary>备份 / 恢复进度。</summary>
public sealed record BackupProgress(string Stage, int Percent);

/// <summary>备份请求。</summary>
public sealed class BackupRequest
{
    /// <summary>输出目录。</summary>
    public string OutputDirectory { get; set; } = string.Empty;

    /// <summary>输出文件名（不含目录）。为空时由提供程序生成。</summary>
    public string? FileName { get; set; }
}

/// <summary>备份文件信息。</summary>
public sealed class BackupFileInfo
{
    public string FilePath { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public string SizeText { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    /// <summary>是否通过基本校验（存在且非空）。</summary>
    public bool IsValid { get; set; }
}

/// <summary>
/// 数据库备份 / 恢复提供程序。
/// <para>
/// 平台声称支持 MySQL / SQL Server / SQLite，备份如果只会 mysqldump，
/// 那么用 SQL Server 部署的 MES 在第一次需要恢复数据时就会傻眼——必须同等支持。
/// </para>
/// </summary>
public interface IDatabaseBackupProvider
{
    DatabaseProvider Provider { get; }

    /// <summary>备份文件扩展名（含点，如 <c>.sql</c>）。</summary>
    string FileExtension { get; }

    /// <summary>外部工具是否可用（SQLite 无需外部工具，恒为 true）。</summary>
    bool IsToolAvailable { get; }

    /// <summary>工具缺失时的排查提示（本地化资源缺失时的回退文本）。</summary>
    string ToolRequirement { get; }

    /// <summary>
    /// 工具缺失提示的本地化资源键。
    /// <para>
    /// 提供程序位于应用层之下，拿不到语言服务，因此只负责给出「资源键 + 占位参数」，
    /// 由 ViewModel 按当前语言拼装；键为空时直接使用 <see cref="ToolRequirement"/>。
    /// </para>
    /// </summary>
    string? ToolRequirementKey { get; }

    /// <summary><see cref="ToolRequirementKey"/> 对应格式串的占位参数。</summary>
    object?[]? ToolRequirementArgs { get; }

    Task<Result<string>> BackupAsync(
        BackupRequest request,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<Result> RestoreAsync(
        string backupFilePath,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// 连接串解析：把不同提供程序风格的连接串统一成备份需要的四个字段。
/// </summary>
public static class ConnectionStringParser
{
    public static (string? Host, string? Port, string? Database, string? User, string? Password, string? DataSource) Parse(string connectionString)
    {
        try
        {
            var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };

            string? Get(params string[] keys)
            {
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                var keys2 = builder.Keys.Cast<object?>().Select(k => k?.ToString()).ToList();

                foreach (var k in keys2)
                {
                    if (string.IsNullOrEmpty(k)) continue;

                    var v = builder[k]?.ToString();
                    if (string.IsNullOrWhiteSpace(v)) continue;

                    map[k] = v!;
                }

                foreach (var key in keys)
                {
                    if (map.TryGetValue(key, out var value)) return value;
                }

                return null;
            }

            return (
                Get("Server", "Host", "Data Source"),
                Get("Port"),
                Get("Database", "Initial Catalog"),
                Get("User Id", "Uid", "UserID", "User"),
                Get("Password", "Pwd"),
                Get("Data Source"));
        }
        catch
        {
            return (null, null, null, null, null, null);
        }
    }
}
