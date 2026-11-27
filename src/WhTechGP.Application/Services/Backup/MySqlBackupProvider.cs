using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using WhTechGP.Core;
using WhTechGP.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// MySQL 备份 / 恢复提供程序（mysqldump / mysql）。
/// <para>
/// 口令通过临时选项文件（<c>--defaults-extra-file</c>）传递，绝不出现在命令行里：
/// 命令行参数会被 <c>wmic process</c>、任务管理器、进程审计日志原样记录，
/// 把生产库口令暴露给任何能看进程列表的人是不可接受的。
/// </para>
/// </summary>
public sealed class MySqlBackupProvider : IDatabaseBackupProvider
{
    private readonly string _connectionString;
    private readonly string _mysqlBin;
    private readonly ILogger? _logger;

    public MySqlBackupProvider(string connectionString, string? mysqlBin, ILogger? logger = null)
    {
        _connectionString = connectionString;
        _mysqlBin = string.IsNullOrWhiteSpace(mysqlBin)
            ? @"C:\Program Files\MySQL\MySQL Server 8.0\bin"
            : mysqlBin;
        _logger = logger;
    }

    public DatabaseProvider Provider => DatabaseProvider.MySql;

    public string FileExtension => ".sql";

    public string ToolRequirement => $"需要 mysqldump.exe 与 mysql.exe，请安装 MySQL 客户端或在 appsettings.json 配置 Backup:MysqlBin（当前：{_mysqlBin}）";

    public string? ToolRequirementKey => "Backup.ToolRequirementMySql";

    public object?[]? ToolRequirementArgs => new object?[] { _mysqlBin };

    public bool IsToolAvailable
        => File.Exists(Path.Combine(_mysqlBin, "mysqldump.exe"))
           && File.Exists(Path.Combine(_mysqlBin, "mysql.exe"));

    public async Task<Result<string>> BackupAsync(
        BackupRequest request,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var dumpPath = Path.Combine(_mysqlBin, "mysqldump.exe");
        if (!File.Exists(dumpPath))
            return Result.Failure<string>("未找到 mysqldump：" + dumpPath, ErrorCodes.NotFound);

        var (host, port, database, user, password, _) = ConnectionStringParser.Parse(_connectionString);
        if (string.IsNullOrWhiteSpace(database))
            return Result.Failure<string>("连接串中未指定数据库名", ErrorCodes.Validation);

        Directory.CreateDirectory(request.OutputDirectory);

        var fileName = string.IsNullOrWhiteSpace(request.FileName)
            ? $"{database}_{DateTime.Now:yyyyMMdd_HHmmss}{FileExtension}"
            : request.FileName!;

        var filePath = Path.Combine(request.OutputDirectory, fileName);

        var optionFile = CreateOptionFile(user, password);
        try
        {
            progress?.Report(new BackupProgress("导出中…", 20));

            var psi = new ProcessStartInfo
            {
                FileName = dumpPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            psi.ArgumentList.Add($"--defaults-extra-file={optionFile}");
            psi.ArgumentList.Add($"--host={host ?? "localhost"}");
            if (!string.IsNullOrWhiteSpace(port)) psi.ArgumentList.Add($"--port={port}");
            psi.ArgumentList.Add("--single-transaction");
            psi.ArgumentList.Add("--routines");
            psi.ArgumentList.Add("--triggers");
            psi.ArgumentList.Add("--default-character-set=utf8mb4");
            psi.ArgumentList.Add($"--result-file={filePath}");
            psi.ArgumentList.Add(database);

            using var proc = Process.Start(psi);
            if (proc is null) return Result.Failure<string>("无法启动 mysqldump", ErrorCodes.Unknown);

            var stderrTask = proc.StandardError.ReadToEndAsync();
            await proc.WaitForExitAsync(cancellationToken);
            var stderr = await stderrTask;

            if (proc.ExitCode != 0 || !File.Exists(filePath))
            {
                var msg = $"备份失败（退出码 {proc.ExitCode}）：{Trim(stderr)}";
                _logger?.LogError(msg);
                return Result.Failure<string>(msg, ErrorCodes.Unknown);
            }

            progress?.Report(new BackupProgress("完成", 100));
            return Result.Success(filePath, $"备份成功：{fileName}（{FormatSize(new FileInfo(filePath).Length)}）");
        }
        catch (Exception ex)
        {
            return Result.Failure<string>("备份异常：" + ex.Message, ErrorCodes.Unknown, ex);
        }
        finally
        {
            SafeDelete(optionFile);
        }
    }

    public async Task<Result> RestoreAsync(
        string backupFilePath,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var mysqlPath = Path.Combine(_mysqlBin, "mysql.exe");
        if (!File.Exists(mysqlPath))
            return Result.Failure("未找到 mysql：" + mysqlPath, ErrorCodes.NotFound);

        if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
            return Result.Failure("备份文件不存在：" + backupFilePath, ErrorCodes.NotFound);

        var (host, port, database, user, password, _) = ConnectionStringParser.Parse(_connectionString);
        if (string.IsNullOrWhiteSpace(database))
            return Result.Failure("连接串中未指定数据库名", ErrorCodes.Validation);

        var optionFile = CreateOptionFile(user, password);
        try
        {
            progress?.Report(new BackupProgress("导入中…", 30));

            var psi = new ProcessStartInfo
            {
                FileName = mysqlPath,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            psi.ArgumentList.Add($"--defaults-extra-file={optionFile}");
            psi.ArgumentList.Add($"--host={host ?? "localhost"}");
            if (!string.IsNullOrWhiteSpace(port)) psi.ArgumentList.Add($"--port={port}");
            psi.ArgumentList.Add("--default-character-set=utf8mb4");
            psi.ArgumentList.Add(database);

            using var proc = Process.Start(psi);
            if (proc is null) return Result.Failure("无法启动 mysql", ErrorCodes.Unknown);

            // 通过标准输入喂 SQL：避免命令行长度限制，也避免文件路径转义问题
            var sql = await File.ReadAllTextAsync(backupFilePath, Encoding.UTF8, cancellationToken);
            await proc.StandardInput.WriteAsync(sql);
            proc.StandardInput.Close();

            var stderr = await proc.StandardError.ReadToEndAsync();
            await proc.WaitForExitAsync(cancellationToken);

            if (proc.ExitCode != 0)
            {
                var msg = $"恢复失败（退出码 {proc.ExitCode}）：{Trim(stderr)}";
                _logger?.LogError(msg);
                return Result.Failure(msg, ErrorCodes.Unknown);
            }

            progress?.Report(new BackupProgress("完成", 100));
            return Result.Success("恢复完成（注意：恢复后建议重启应用以刷新缓存）");
        }
        catch (Exception ex)
        {
            return Result.Failure("恢复异常：" + ex.Message, ErrorCodes.Unknown, ex);
        }
        finally
        {
            SafeDelete(optionFile);
        }
    }

    /// <summary>
    /// 生成临时选项文件。mysqldump 要求该文件权限受限，Windows 下无 chmod，
    /// 因此用完立即删除，并写入用户临时目录（仅当前用户可读）。
    /// </summary>
    private static string CreateOptionFile(string? user, string? password)
    {
        var path = Path.Combine(Path.GetTempPath(), $"gp_mysql_{Guid.NewGuid():N}.cnf");

        var sb = new StringBuilder();
        sb.AppendLine("[client]");
        if (!string.IsNullOrEmpty(user)) sb.AppendLine($"user={user}");
        if (!string.IsNullOrEmpty(password)) sb.AppendLine($"password={password}");

        File.WriteAllText(path, sb.ToString());
        return path;
    }

    private static void SafeDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // 临时文件删不掉不影响主流程
        }
    }

    private static string Trim(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        text = text.Trim();
        return text.Length > 500 ? text[..500] + "…" : text;
    }

    internal static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        < 1024L * 1024 * 1024 => $"{bytes / (1024.0 * 1024):0.#} MB",
        _ => $"{bytes / (1024.0 * 1024 * 1024):0.##} GB",
    };
}
