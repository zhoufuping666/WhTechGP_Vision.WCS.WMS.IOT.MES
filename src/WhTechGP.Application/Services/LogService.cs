using System.Globalization;
using System.IO;
using System.Text;
using WhTechGP.Core;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Application.Services;

/// <summary>
/// 通用日志服务：带用户上下文的写入 + 多条件分页查询 + 导出 + 清理策略。
/// </summary>
public interface ILogService
{
    /// <summary>写入一条日志（自动附带当前会话用户上下文）。</summary>
    Task WriteAsync(string level, string message, string? source = null, Exception? exception = null);

    /// <summary>多条件分页查询。</summary>
    Task<PagedResult<LogEntry>> QueryAsync(LogQuery query, CancellationToken cancellationToken = default);

    /// <summary>按级别统计（用于统计卡片）。</summary>
    Task<IReadOnlyList<(string Level, long Count)>> CountByLevelAsync(DateTime? from, DateTime? to);

    /// <summary>总数与最早时间。</summary>
    Task<(long Total, DateTime? Oldest)> GetStatsAsync();

    /// <summary>导出为 CSV（含 BOM，Excel 直接打开不乱码）。</summary>
    Task<Result<string>> ExportCsvAsync(LogQuery query, string filePath);

    /// <summary>清理指定时间之前的日志。</summary>
    Task<int> CleanupAsync(DateTime before);

    /// <summary>日志保留天数（存库配置，默认 30 天）。</summary>
    Task<int> GetRetentionDaysAsync();

    Task SetRetentionDaysAsync(int days);
}

/// <summary>日志级别常量（避免各处拼字符串写错）。</summary>
public static class LogLevels
{
    public const string Trace = "Trace";
    public const string Debug = "Debug";
    public const string Info = "Info";
    public const string Warn = "Warn";
    public const string Error = "Error";
    public const string Fatal = "Fatal";

    public static readonly IReadOnlyList<string> All = new[] { Trace, Debug, Info, Warn, Error, Fatal };
}

public class LogService : ILogService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IAuthService _authService;
    private readonly ISettingService? _settings;

    public LogService(
        IServiceScopeFactory scopeFactory,
        IAuthService authService,
        ISettingService? settings = null)
    {
        _scopeFactory = scopeFactory;
        _authService = authService;
        _settings = settings;
    }

    public async Task WriteAsync(string level, string message, string? source = null, Exception? exception = null)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<ILogRepository>();

            var user = _authService.Session.CurrentUser;

            await repo.InsertAsync(new LogEntry
            {
                Level = string.IsNullOrWhiteSpace(level) ? LogLevels.Info : level,
                Message = message ?? string.Empty,
                ExceptionText = exception?.ToString(),
                Source = source,
                UserId = user?.Id,
                UserName = user?.UserName,
                CreatedAt = DateTime.Now,
            });
        }
        catch
        {
            // 日志写入失败绝不能影响业务主流程；文件日志由 FileLoggerProvider 兜底
        }
    }

    public async Task<PagedResult<LogEntry>> QueryAsync(LogQuery query, CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<ILogRepository>();
        return await repo.QueryAsync(query, cancellationToken);
    }

    public async Task<IReadOnlyList<(string Level, long Count)>> CountByLevelAsync(DateTime? from, DateTime? to)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<ILogRepository>();
        return await repo.CountByLevelAsync(from, to);
    }

    public async Task<(long Total, DateTime? Oldest)> GetStatsAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<ILogRepository>();
        return await repo.GetStatsAsync();
    }

    public async Task<Result<string>> ExportCsvAsync(LogQuery query, string filePath)
    {
        try
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            // 导出不限分页：临时把页大小放大到上限
            var exportQuery = new LogQuery
            {
                Levels = query.Levels,
                Keyword = query.Keyword,
                Source = query.Source,
                From = query.From,
                To = query.To,
                Page = new PagedRequest { PageIndex = 1, PageSize = 100_000 },
            };

            var page = await QueryAsync(exportQuery);

            var sb = new StringBuilder();

            // UTF-8 BOM：Excel 双击打开中文不乱码
            sb.Append('\uFEFF');
            sb.AppendLine("Id,Level,Time,User,Source,Message,Exception");

            foreach (var item in page.Items)
            {
                sb.Append(item.Id).Append(',');
                sb.Append(Escape(item.Level)).Append(',');
                sb.Append(item.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',');
                sb.Append(Escape(item.UserName)).Append(',');
                sb.Append(Escape(item.Source)).Append(',');
                sb.Append(Escape(item.Message)).Append(',');
                sb.Append(Escape(item.ExceptionText));
                sb.AppendLine();
            }

            await File.WriteAllTextAsync(filePath, sb.ToString(), new UTF8Encoding(true));
            return Result.Success(filePath, $"已导出 {page.Items.Count} 条日志");
        }
        catch (Exception ex)
        {
            return Result.Failure<string>($"导出失败：{ex.Message}", ErrorCodes.Unknown, ex);
        }
    }

    public async Task<int> CleanupAsync(DateTime before)
    {
        using var scope = _scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<ILogRepository>();
        return await repo.DeleteOlderThanAsync(before);
    }

    public async Task<int> GetRetentionDaysAsync()
    {
        if (_settings is null) return 30;

        try
        {
            return await _settings.GetAsync("LogRetentionDays", 30, "Logging");
        }
        catch
        {
            return 30;
        }
    }

    public async Task SetRetentionDaysAsync(int days)
    {
        if (_settings is null) return;

        days = Math.Clamp(days, 1, 3650);
        await _settings.SetAsync("LogRetentionDays", days.ToString(CultureInfo.InvariantCulture), "Logging", "日志保留天数");
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        var text = value.Replace("\r", " ").Replace("\n", " ");
        return text.Contains(',') || text.Contains('"')
            ? $"\"{text.Replace("\"", "\"\"")}\""
            : text;
    }
}
