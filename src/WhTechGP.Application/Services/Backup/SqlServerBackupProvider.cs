using System.Diagnostics;
using System.Globalization;
using System.IO;
using WhTechGP.Core;
using WhTechGP.Infrastructure.Data;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// SQL Server 备份 / 恢复提供程序（sqlcmd + BACKUP/RESTORE DATABASE）。
/// <para>
/// MES 项目普遍部署在 SQL Server 上，缺了这条链路，平台就只适用于 MySQL 场景。
/// 备份走 <c>BACKUP DATABASE ... TO DISK</c>，恢复走 <c>RESTORE ... WITH REPLACE</c>；
/// 恢复前会先把库切到单用户模式再切回，避免「数据库正在使用，无法获得独占访问权」。
/// </para>
/// </summary>
public sealed class SqlServerBackupProvider : IDatabaseBackupProvider
{
    private readonly string _connectionString;
    private readonly ILogger? _logger;

    public SqlServerBackupProvider(string connectionString, ILogger? logger = null)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public DatabaseProvider Provider => DatabaseProvider.SqlServer;

    public string FileExtension => ".bak";

    public string ToolRequirement => "需要 sqlcmd（SQL Server 命令行工具），可从 Microsoft Command Line Utilities for SQL Server 安装";

    public string? ToolRequirementKey => "Backup.ToolRequirementSqlServer";

    public object?[]? ToolRequirementArgs => null;

    public bool IsToolAvailable => FindSqlCmd() is not null;

    public async Task<Result<string>> BackupAsync(
        BackupRequest request,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var (host, _, database, user, password, _) = ConnectionStringParser.Parse(_connectionString);
        if (string.IsNullOrWhiteSpace(database))
            return Result.Failure<string>("连接串中未指定数据库名（Initial Catalog）", ErrorCodes.Validation);

        Directory.CreateDirectory(request.OutputDirectory);

        var fileName = string.IsNullOrWhiteSpace(request.FileName)
            ? $"{database}_{DateTime.Now:yyyyMMdd_HHmmss}{FileExtension}"
            : request.FileName!;

        var filePath = Path.Combine(request.OutputDirectory, fileName);

        // 注意：SQL Server 备份是「服务端路径」，sqlcmd 在本机执行时两者一致
        var sql = $"BACKUP DATABASE [{database}] TO DISK = N'{filePath.Replace("'", "''")}' WITH COMPRESSION, INIT, STATS = 10;";

        progress?.Report(new BackupProgress("备份中…", 30));

        var result = await RunSqlAsync(sql, host, user, password, database, cancellationToken);
        if (!result.IsSuccess) return Result.Failure<string>(result.Message, result.Code, result.Exception);

        if (!File.Exists(filePath))
            return Result.Failure<string>($"备份命令已执行但未找到文件：{filePath}", ErrorCodes.Unknown);

        progress?.Report(new BackupProgress("完成", 100));
        return Result.Success(filePath, $"备份成功：{fileName}（{MySqlBackupProvider.FormatSize(new FileInfo(filePath).Length)}）");
    }

    public async Task<Result> RestoreAsync(
        string backupFilePath,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
            return Result.Failure("备份文件不存在：" + backupFilePath, ErrorCodes.NotFound);

        var (host, _, database, user, password, _) = ConnectionStringParser.Parse(_connectionString);
        if (string.IsNullOrWhiteSpace(database))
            return Result.Failure("连接串中未指定数据库名", ErrorCodes.Validation);

        // 逻辑文件名可能不同于库名，先从备份头里读出来
        progress?.Report(new BackupProgress("读取备份头…", 20));

        var fileList = await RunSqlAsync(
            $"RESTORE FILELISTONLY FROM DISK = N'{backupFilePath.Replace("'", "''")}';",
            host, user, password, "master", cancellationToken);

        var logicalName = ParseLogicalName(fileList.Message);

        progress?.Report(new BackupProgress("切换到单用户模式…", 40));
        await RunSqlAsync(
            $"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;",
            host, user, password, "master", cancellationToken);

        progress?.Report(new BackupProgress("恢复中…", 60));

        var move = string.IsNullOrWhiteSpace(logicalName)
            ? string.Empty
            : $", MOVE N'{logicalName}' TO N'{DefaultDataPath(database)}'";

        var restore = $"RESTORE DATABASE [{database}] FROM DISK = N'{backupFilePath.Replace("'", "''")}' " +
                      $"WITH REPLACE{move}, STATS = 10;";

        var result = await RunSqlAsync(restore, host, user, password, "master", cancellationToken);

        progress?.Report(new BackupProgress("恢复多用户模式…", 85));
        await RunSqlAsync(
            $"ALTER DATABASE [{database}] SET MULTI_USER;",
            host, user, password, "master", cancellationToken);

        if (!result.IsSuccess)
            return Result.Failure(result.Message, result.Code, result.Exception);

        progress?.Report(new BackupProgress("完成", 100));
        return Result.Success("恢复完成（建议重启应用以刷新缓存）");
    }

    private async Task<Result> RunSqlAsync(
        string sql,
        string? host,
        string? user,
        string? password,
        string? database,
        CancellationToken cancellationToken)
    {
        var tool = FindSqlCmd();
        if (tool is null)
            return Result.Failure("未找到 sqlcmd，无法执行备份/恢复", ErrorCodes.NotFound);

        var tempScript = Path.Combine(Path.GetTempPath(), $"gp_sqlcmd_{Guid.NewGuid():N}.sql");
        await File.WriteAllTextAsync(tempScript, sql, cancellationToken);

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = tool,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            psi.ArgumentList.Add("-S");
            psi.ArgumentList.Add(host ?? "localhost");
            psi.ArgumentList.Add("-i");
            psi.ArgumentList.Add(tempScript);

            if (!string.IsNullOrWhiteSpace(database))
            {
                psi.ArgumentList.Add("-d");
                psi.ArgumentList.Add(database);
            }

            // SQL 身份验证时才传凭据；集成身份验证下留空
            if (!string.IsNullOrWhiteSpace(user))
            {
                psi.ArgumentList.Add("-U");
                psi.ArgumentList.Add(user);
                psi.ArgumentList.Add("-P");
                psi.ArgumentList.Add(password ?? string.Empty);
            }

            psi.ArgumentList.Add("-b"); // 出错时返回非 0

            using var proc = Process.Start(psi);
            if (proc is null) return Result.Failure("无法启动 sqlcmd", ErrorCodes.Unknown);

            var stdoutTask = proc.StandardOutput.ReadToEndAsync();
            var stderrTask = proc.StandardError.ReadToEndAsync();

            await proc.WaitForExitAsync(cancellationToken);

            var stdout = await stdoutTask;
            var stderr = await stderrTask;

            if (proc.ExitCode != 0)
            {
                var msg = $"SQL 执行失败（退出码 {proc.ExitCode}）：{stderr.Trim()}";
                _logger?.LogError(msg);
                return Result.Failure(msg, ErrorCodes.Unknown);
            }

            return Result.Success(stdout.Trim());
        }
        catch (Exception ex)
        {
            return Result.Failure("SQL 执行异常：" + ex.Message, ErrorCodes.Unknown, ex);
        }
        finally
        {
            try
            {
                if (File.Exists(tempScript)) File.Delete(tempScript);
            }
            catch
            {
                // 忽略
            }
        }
    }

    private static string? FindSqlCmd()
    {
        var candidates = new[]
        {
            "sqlcmd.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft SQL Server", "Client SDK", "ODBC", "170", "Tools", "Binn", "SQLCMD.EXE"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft SQL Server", "Client SDK", "ODBC", "130", "Tools", "Binn", "SQLCMD.EXE"),
            @"C:\Program Files\Microsoft SQL Server\Client SDK\ODBC\170\Tools\Binn\SQLCMD.EXE",
        };

        foreach (var c in candidates)
        {
            if (Path.IsPathRooted(c) && File.Exists(c)) return c;

            var resolved = ResolveOnPath(c);
            if (resolved is not null) return resolved;
        }

        return null;
    }

    private static string? ResolveOnPath(string exe)
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator);

        foreach (var dir in paths)
        {
            if (string.IsNullOrWhiteSpace(dir)) continue;

            var full = Path.Combine(dir.Trim(), exe);
            if (File.Exists(full)) return full;
        }

        return null;
    }

    /// <summary>从 RESTORE FILELISTONLY 的输出里取逻辑数据文件名。</summary>
    private static string? ParseLogicalName(string? output)
    {
        if (string.IsNullOrWhiteSpace(output)) return null;

        foreach (var line in output.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0) continue;
            if (trimmed.StartsWith("-", StringComparison.Ordinal)) continue;
            if (trimmed.StartsWith("LogicalName", StringComparison.OrdinalIgnoreCase)) continue;

            // 形如： MyDB    D:\Data\MyDB.mdf   D   PRIMARY ...
            var parts = trimmed.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 3 && parts[2].Equals("D", StringComparison.OrdinalIgnoreCase))
                return parts[0];
        }

        return null;
    }

    private static string DefaultDataPath(string database)
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "WhTechGP", "SqlData");

        try
        {
            Directory.CreateDirectory(dir);
        }
        catch
        {
            // 建目录失败时退回临时目录
            dir = Path.GetTempPath();
        }

        return Path.Combine(dir, $"{database}.mdf");
    }
}
