using System.IO;
using WhTechGP.Core;
using WhTechGP.Infrastructure.Data;
using Microsoft.Data.Sqlite;

namespace WhTechGP.Application.Services;

/// <summary>
/// SQLite 备份 / 恢复提供程序（零外部依赖）。
/// <para>
/// WCS 现场机常用 SQLite 做本地缓存，没有 DBA、没有客户端工具，
/// 备份必须能在程序内完成：用 <c>VACUUM INTO</c> 生成一致性快照，
/// 它可以在数据库仍有连接打开时安全执行，这一点比简单 File.Copy 可靠得多。
/// </para>
/// </summary>
public sealed class SqliteBackupProvider : IDatabaseBackupProvider
{
    private readonly string _connectionString;

    public SqliteBackupProvider(string connectionString)
    {
        _connectionString = connectionString;
    }

    public DatabaseProvider Provider => DatabaseProvider.Sqlite;

    public string FileExtension => ".db";

    public bool IsToolAvailable => true;

    public string ToolRequirement => "SQLite 备份内置实现，无需外部工具";

    public string? ToolRequirementKey => "Backup.ToolRequirementSqlite";

    public object?[]? ToolRequirementArgs => null;

    private string? DatabaseFile
    {
        get
        {
            var (_, _, _, _, _, dataSource) = ConnectionStringParser.Parse(_connectionString);
            return dataSource;
        }
    }

    public async Task<Result<string>> BackupAsync(
        BackupRequest request,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var source = DatabaseFile;
        if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
            return Result.Failure<string>($"源数据库文件不存在：{source}", ErrorCodes.NotFound);

        Directory.CreateDirectory(request.OutputDirectory);

        var fileName = string.IsNullOrWhiteSpace(request.FileName)
            ? $"sqlite_{DateTime.Now:yyyyMMdd_HHmmss}{FileExtension}"
            : request.FileName!;

        var filePath = Path.Combine(request.OutputDirectory, fileName);

        try
        {
            progress?.Report(new BackupProgress("生成一致性快照…", 50));

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = connection.CreateCommand();
            command.CommandText = $"VACUUM INTO '{filePath.Replace("'", "''")}';";
            await command.ExecuteNonQueryAsync(cancellationToken);

            if (!File.Exists(filePath))
                return Result.Failure<string>("快照生成失败：未产生输出文件", ErrorCodes.Unknown);

            progress?.Report(new BackupProgress("完成", 100));
            return Result.Success(filePath, $"备份成功：{fileName}（{MySqlBackupProvider.FormatSize(new FileInfo(filePath).Length)}）");
        }
        catch (Exception ex)
        {
            return Result.Failure<string>("备份失败：" + ex.Message, ErrorCodes.Unknown, ex);
        }
    }

    public async Task<Result> RestoreAsync(
        string backupFilePath,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var target = DatabaseFile;
        if (string.IsNullOrWhiteSpace(target))
            return Result.Failure("连接串中未指定 SQLite 数据文件（Data Source）", ErrorCodes.Validation);

        if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
            return Result.Failure("备份文件不存在：" + backupFilePath, ErrorCodes.NotFound);

        try
        {
            progress?.Report(new BackupProgress("校验备份文件…", 20));

            // 先校验备份文件本身可打开，避免覆盖完才发现是个坏文件
            await using (var check = new SqliteConnection($"Data Source={backupFilePath}"))
            {
                await check.OpenAsync(cancellationToken);
                await using var cmd = check.CreateCommand();
                cmd.CommandText = "PRAGMA integrity_check;";
                var result = (await cmd.ExecuteScalarAsync(cancellationToken))?.ToString();

                if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                    return Result.Failure($"备份文件完整性校验失败：{result}", ErrorCodes.Validation);
            }

            progress?.Report(new BackupProgress("恢复中…", 60));

            // 覆盖目标库：先备份现有文件为 .bak，失败可回滚
            var existingBackup = target + ".before-restore";
            if (File.Exists(target))
            {
                File.Copy(target, existingBackup, true);
                SqliteConnection.ClearAllPools();
            }

            try
            {
                File.Copy(backupFilePath, target, true);
            }
            catch
            {
                if (File.Exists(existingBackup)) File.Copy(existingBackup, target, true);
                throw;
            }

            progress?.Report(new BackupProgress("完成", 100));
            return Result.Success("恢复完成（建议重启应用以重建连接）");
        }
        catch (Exception ex)
        {
            return Result.Failure("恢复失败：" + ex.Message, ErrorCodes.Unknown, ex);
        }
    }
}
