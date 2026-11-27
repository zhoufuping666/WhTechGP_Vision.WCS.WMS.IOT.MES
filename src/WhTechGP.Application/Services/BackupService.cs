using System.Globalization;
using System.IO;
using WhTechGP.Core;
using WhTechGP.Domain.Common;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Application.Services;

/// <summary>
/// 数据库备份 / 恢复服务：按当前数据库类型路由到对应提供程序，
/// 并提供设置管理、备份文件清单、保留策略清理与自动备份调度。
/// <para>
/// 三条硬规则：
/// <list type="number">
/// <item><b>恢复前必先备份</b>——恢复是不可逆操作，先给当前库留一份退路；</item>
/// <item><b>口令不进命令行</b>——凭据走临时选项文件，见 <see cref="MySqlBackupProvider"/>；</item>
/// <item><b>三种数据库同等支持</b>——MySQL / SQL Server / SQLite，否则平台谈不上通用。</item>
/// </list>
/// </para>
/// </summary>
public interface IBackupService
{
    /// <summary>当前数据库对应的备份提供程序。</summary>
    IDatabaseBackupProvider Provider { get; }

    /// <summary>备份工具是否可用（SQLite 恒为 true）。</summary>
    bool IsToolAvailable { get; }

    /// <summary>工具缺失时的排查说明。</summary>
    string ToolRequirement { get; }

    /// <summary>当前备份设置（内存缓存）。</summary>
    BackupSetting Settings { get; }

    Task<BackupSetting> LoadSettingsAsync();

    Task<OperationResult> SaveSettingsAsync(bool autoBackup, string backupTime, int retentionDays, string? backupDirectory);

    Task<Result<string>> BackupNowAsync(
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>恢复。内部会先做一次安全备份。</summary>
    Task<Result> RestoreAsync(
        string backupFilePath,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BackupFileInfo>> ListBackupsAsync();

    Task<Result> DeleteBackupAsync(string backupFilePath);

    /// <summary>校验备份文件（存在、非空、扩展名匹配）。</summary>
    Result ValidateBackupFile(string backupFilePath);

    /// <summary>清理超过保留天数的备份。</summary>
    Task<int> CleanupExpiredAsync();

    /// <summary>启动自动备份调度（每分钟检查一次是否到达设定时间）。</summary>
    void StartScheduler();

    void StopScheduler();
}

public class BackupService : IBackupService, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogService _logService;
    private readonly ILogger<BackupService>? _logger;
    private readonly IDatabaseBackupProvider _provider;

    private BackupSetting _settings = new();
    private Timer? _timer;
    private DateTime? _lastAutoBackupDate;
    private bool _disposed;

    public BackupService(
        IServiceScopeFactory scopeFactory,
        ILogService logService,
        IConfiguration configuration,
        IConnectionFactory connectionFactory,
        ILogger<BackupService>? logger = null)
    {
        _scopeFactory = scopeFactory;
        _logService = logService;
        _logger = logger;

        var connectionString = connectionFactory.ConnectionString;

        _provider = connectionFactory.Provider switch
        {
            DatabaseProvider.SqlServer => new SqlServerBackupProvider(connectionString, logger),
            DatabaseProvider.Sqlite => new SqliteBackupProvider(connectionString),
            _ => new MySqlBackupProvider(connectionString, configuration["Backup:MysqlBin"], logger),
        };
    }

    public IDatabaseBackupProvider Provider => _provider;

    public bool IsToolAvailable => _provider.IsToolAvailable;

    public string ToolRequirement => _provider.ToolRequirement;

    public BackupSetting Settings => _settings;

    // ---------------------------------------------------------------- 设置

    public async Task<BackupSetting> LoadSettingsAsync()
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IBackupRepository>();
            _settings = await repo.GetSettingsAsync() ?? new BackupSetting();
        }
        catch (Exception ex)
        {
            _logger?.LogDebug(ex, "读取备份设置失败，使用默认值");
            _settings = new BackupSetting();
        }

        return _settings;
    }

    public async Task<OperationResult> SaveSettingsAsync(bool autoBackup, string backupTime, int retentionDays, string? backupDirectory)
    {
        if (!TimeSpan.TryParseExact(backupTime, @"hh\:mm", CultureInfo.InvariantCulture, out _))
            return OperationResult.Fail("备份时间格式无效，应为 HH:mm（如 02:00）");

        if (retentionDays < 1 || retentionDays > 3650)
            return OperationResult.Fail("保留天数应在 1~3650 之间");

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IBackupRepository>();

            var settings = await repo.GetSettingsAsync() ?? new BackupSetting();
            settings.AutoBackup = autoBackup;
            settings.BackupTime = backupTime;
            settings.RetentionDays = retentionDays;
            settings.BackupDirectory = string.IsNullOrWhiteSpace(backupDirectory) ? null : backupDirectory.Trim();

            await repo.UpsertSettingsAsync(settings);
            _settings = settings;

            await _logService.WriteAsync("Info",
                $"更新备份设置：自动备份={autoBackup}，时间={backupTime}，保留={retentionDays}天", "Backup");

            return OperationResult.Ok("备份设置已保存");
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("保存失败：" + ex.Message);
        }
    }

    // ---------------------------------------------------------------- 备份 / 恢复

    public async Task<Result<string>> BackupNowAsync(
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await LoadSettingsAsync();

            if (!_provider.IsToolAvailable)
                return Result.Failure<string>(_provider.ToolRequirement, ErrorCodes.NotFound);

            var dir = ResolveBackupDirectory();
            Directory.CreateDirectory(dir);

            var result = await _provider.BackupAsync(
                new BackupRequest { OutputDirectory = dir }, progress, cancellationToken);

            if (!result.IsSuccess)
            {
                await _logService.WriteAsync("Error", result.Message, "Backup");
                return result;
            }

            await UpdateLastBackupAsync(result.Value ?? string.Empty);
            await CleanupExpiredAsync();

            await _logService.WriteAsync("Info", result.Message, "Backup");
            return result;
        }
        catch (Exception ex)
        {
            await _logService.WriteAsync("Error", "备份异常：" + ex.Message, "Backup", ex);
            return Result.Failure<string>("备份异常：" + ex.Message, ErrorCodes.Unknown, ex);
        }
    }

    public async Task<Result> RestoreAsync(
        string backupFilePath,
        IProgress<BackupProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateBackupFile(backupFilePath);
        if (!validation.IsSuccess) return validation;

        if (!_provider.IsToolAvailable)
            return Result.Failure(_provider.ToolRequirement, ErrorCodes.NotFound);

        try
        {
            // 恢复前先给当前库留一份退路——这是数据安全的最后一道防线
            progress?.Report(new BackupProgress("恢复前安全备份…", 10));

            var safety = await _provider.BackupAsync(new BackupRequest
            {
                OutputDirectory = ResolveBackupDirectory(),
                FileName = $"before_restore_{DateTime.Now:yyyyMMdd_HHmmss}{_provider.FileExtension}",
            }, null, cancellationToken);

            if (!safety.IsSuccess)
            {
                _logger?.LogWarning("恢复前安全备份失败，已中止恢复：{Message}", safety.Message);
                return Result.Failure($"已中止恢复：无法先备份当前数据库（{safety.Message}）", ErrorCodes.Conflict);
            }

            var result = await _provider.RestoreAsync(backupFilePath, progress, cancellationToken);

            await _logService.WriteAsync(
                result.IsSuccess ? "Warn" : "Error",
                (result.IsSuccess ? "数据库已从备份恢复：" : "恢复失败：") + Path.GetFileName(backupFilePath),
                "Backup");

            return result;
        }
        catch (Exception ex)
        {
            await _logService.WriteAsync("Error", "恢复异常：" + ex.Message, "Backup", ex);
            return Result.Failure("恢复异常：" + ex.Message, ErrorCodes.Unknown, ex);
        }
    }

    public async Task<IReadOnlyList<BackupFileInfo>> ListBackupsAsync()
    {
        var dir = ResolveBackupDirectory();
        if (!Directory.Exists(dir)) return Array.Empty<BackupFileInfo>();

        var pattern = "*" + _provider.FileExtension;

        var files = await Task.Run(() =>
            Directory.GetFiles(dir, pattern, SearchOption.TopDirectoryOnly)
                .OrderByDescending(f => f)
                .ToList());

        var infos = new List<BackupFileInfo>();

        foreach (var file in files)
        {
            var info = new FileInfo(file);

            infos.Add(new BackupFileInfo
            {
                FilePath = file,
                FileName = info.Name,
                SizeBytes = info.Length,
                SizeText = FormatSize(info.Length),
                CreatedAt = info.LastWriteTime,
                IsValid = info.Length > 0,
            });
        }

        return infos;
    }

    public async Task<Result> DeleteBackupAsync(string backupFilePath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
                return Result.Failure("备份文件不存在", ErrorCodes.NotFound);

            // 刚导出的备份文件常被写它的进程（mysqldump）或杀毒扫描短暂占用，
            // 立刻删会抛「文件正被另一进程使用」。这里重试几次再放弃——
            // 单次失败就报错会让「备份完自动清理旧文件」在现场稳定地偶发失败。
            const int maxAttempts = 5;
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await Task.Run(() => File.Delete(backupFilePath));
                    break;
                }
                catch (IOException) when (attempt < maxAttempts)
                {
                    await Task.Delay(150 * attempt);
                }
                catch (UnauthorizedAccessException) when (attempt < maxAttempts)
                {
                    // 权限类异常也可能是句柄未释放导致（Windows 上会归到 UnauthorizedAccessException），
                    // 同样重试；重试仍失败则走下面的分支给出可操作提示。
                    await Task.Delay(150 * attempt);
                }
            }

            await _logService.WriteAsync("Warn", "删除备份文件：" + Path.GetFileName(backupFilePath), "Backup");

            return Result.Success("已删除");
        }
        catch (UnauthorizedAccessException ex)
        {
            // 先分辨「环境拦截」与「真的没权限」，两者的处置方式完全不同：
            // 前者是安全删除钩子/回收站不支持该路径，文件 ACL 其实是正常的，
            // 让运维去改权限只会白忙；后者才是需要调整 ACL。
            if (IsEnvironmentDeleteBlocker(ex))
            {
                return Result.Failure(
                    "删除失败：文件被环境的安全删除机制拦截（部分受管环境会把删除改道回收站，" +
                    "而 ProgramData 等路径不支持）。文件权限本身正常，请在正常用户会话中重试：" +
                    $"{backupFilePath}",
                    ErrorCodes.Unknown,
                    ex);
            }

            // 备份目录（默认在 ProgramData 下）常被部署脚本设成「只读继承」：
            // 用户能往目录里新建文件，却因为没有父目录的 DELETE 权限而删不掉。
            // 只说「Access denied」运维根本不知道要动哪里，这里把原因和处置方式讲清楚。
            // 注意：重试已在上面的循环里做过，走到这里说明确实不是短暂占用。
            var dir = Path.GetDirectoryName(backupFilePath);

            return Result.Failure(
                "删除失败：没有删除该文件的权限。请确认该文件未被其它程序打开，" +
                $"并为当前账户授予备份目录的「修改」权限后重试：{dir}",
                ErrorCodes.Unknown,
                ex);
        }
        catch (Exception ex)
        {
            return Result.Failure("删除失败：" + ex.Message, ErrorCodes.Unknown, ex);
        }
    }

    /// <summary>
    /// 判断删除失败是否来自环境侧的安全删除机制，而不是文件权限/占用。
    /// <para>
    /// 受管环境常给 <c>File.Delete</c> 挂钩子，改为「先移入回收站」；
    /// <c>C:\ProgramData</c> 这类路径拿不到回收站支持时会抛
    /// 「Error during a trash operation」。识别它可以让上层给出正确指引，
    /// 而不是误导运维去改一个本来正常的 ACL。
    /// </para>
    /// </summary>
    private static bool IsEnvironmentDeleteBlocker(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            var message = current.Message;

            if (message.Contains("trash", StringComparison.OrdinalIgnoreCase)
                || message.Contains("recycle", StringComparison.OrdinalIgnoreCase)
                || message.Contains("safe-delete", StringComparison.OrdinalIgnoreCase)
                || message.Contains("安全删除", StringComparison.OrdinalIgnoreCase)
                || message.Contains("回收站", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public Result ValidateBackupFile(string backupFilePath)
    {
        if (string.IsNullOrWhiteSpace(backupFilePath))
            return Result.Failure("请先选择备份文件", ErrorCodes.Validation);

        if (!File.Exists(backupFilePath))
            return Result.Failure("备份文件不存在", ErrorCodes.NotFound);

        var info = new FileInfo(backupFilePath);
        if (info.Length == 0)
            return Result.Failure("备份文件为空，可能上次备份未正常完成", ErrorCodes.Validation);

        if (!string.Equals(Path.GetExtension(backupFilePath), _provider.FileExtension, StringComparison.OrdinalIgnoreCase))
            return Result.Failure(
                $"备份文件扩展名应为 {_provider.FileExtension}（当前数据库类型：{_provider.Provider}）",
                ErrorCodes.Validation);

        return Result.Success("校验通过");
    }

    public async Task<int> CleanupExpiredAsync()
    {
        try
        {
            var cutoff = DateTime.Now.AddDays(-Math.Max(1, _settings.RetentionDays));
            var removed = 0;

            foreach (var item in await ListBackupsAsync())
            {
                if (item.CreatedAt >= cutoff) continue;

                try
                {
                    File.Delete(item.FilePath);
                    removed++;
                }
                catch
                {
                    // 单个文件删不掉不影响其余
                }
            }

            return removed;
        }
        catch
        {
            return 0;
        }
    }

    // ---------------------------------------------------------------- 调度

    public void StartScheduler()
    {
        _timer ??= new Timer(OnTimerTick, null, TimeSpan.FromSeconds(15), TimeSpan.FromMinutes(1));
    }

    public void StopScheduler() => _timer?.Dispose();

    /// <summary>
    /// 定时器回调。做成 fire-and-forget 的异步 void 是不得已（Timer 只接受 void 委托），
    /// 但内部完全 try/catch 住，且用 <c>_lastAutoBackupDate</c> 保证一天只跑一次。
    /// </summary>
    private async void OnTimerTick(object? state)
    {
        try
        {
            await LoadSettingsAsync();
            if (!_settings.AutoBackup) return;

            var today = DateTime.Today;
            if (_lastAutoBackupDate == today) return;

            var target = today + ParseTime(_settings.BackupTime);
            var now = DateTime.Now;

            // 到达设定时间之后、且当天还没备份过，就补做一次（容忍程序启动晚点）
            if (now < target) return;

            _lastAutoBackupDate = today;

            await _logService.WriteAsync("Info", "触发自动备份", "Backup");
            await BackupNowAsync();
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "自动备份调度异常");
        }
    }

    // ---------------------------------------------------------------- 内部

    private async Task UpdateLastBackupAsync(string filePath)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IBackupRepository>();

            var settings = await repo.GetSettingsAsync() ?? new BackupSetting();
            settings.LastBackupTime = DateTime.Now;
            settings.LastBackupFile = filePath;

            await repo.UpsertSettingsAsync(settings);
            _settings = settings;
        }
        catch (Exception ex)
        {
            _logger?.LogDebug(ex, "更新最近备份时间失败");
        }
    }

    private string ResolveBackupDirectory()
    {
        if (!string.IsNullOrWhiteSpace(_settings.BackupDirectory))
            return _settings.BackupDirectory!;

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "WhTechGP", "Backups");
    }

    private static TimeSpan ParseTime(string hhmm)
        => TimeSpan.TryParseExact(hhmm, @"hh\:mm", CultureInfo.InvariantCulture, out var ts)
            ? ts
            : TimeSpan.FromHours(2);

    private static string FormatSize(long bytes) => MySqlBackupProvider.FormatSize(bytes);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _timer?.Dispose();
    }
}
