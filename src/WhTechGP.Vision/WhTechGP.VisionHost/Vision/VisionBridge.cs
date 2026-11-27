using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Dapper;
using EventMgrLib;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using WhTechGP.Application.Plugins;
using WhTechGP.Application.Services;
using WhTechGP.Core.Messaging;
using WhTechGP.Infrastructure.Data;
using VM.Start.Common.Enums;
using VM.Start.Common.Provide;
using VM.Start.Services;
using VM.Start.Views.Dashboard;

namespace VM.Start.Vision
{
    /// <summary>
    /// 视觉统计记录（对应 GP 数据库 vision_run_records 表）。
    /// </summary>
    public class VisionRunRecord
    {
        public long Id { get; set; }
        public int ProjectId { get; set; }
        public string ProjectName { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public long ElapsedMs { get; set; }
        public bool IsOk { get; set; }
        public int ModuleCount { get; set; }
        public int FailedModules { get; set; }
        public string Source { get; set; } = "Vision";
        public DateTime CreatedAt { get; set; }

        /// <summary>看板显示用结果列（OK / NG）。</summary>
        public string ResultText => IsOk ? "OK" : "NG";
    }

    /// <summary>
    /// VisionBridge：视觉域 ↔ WhTechGP 平台的六通道翻译层。
    /// <para>
    /// 1 告警：MV Logger 的 Error/Alarm 日志 → GP IAlarmService；
    /// 2 审计：方案打开/保存/新建、运行操作 → GP IAuditService；
    /// 3 调度：视觉方案定时执行 → GP IJobScheduler（默认停用，监控页可启用）；
    /// 4 数据：ProjectCycleHook 周期统计 → GP 数据库 vision_run_records（三方言）；
    /// 5 权限：GP 登录角色 → MV RightControl 功能开关；
    /// 6 多语言：GP 语言切换 → WPFLocalizeExtension 文化跟随。
    /// 7 主题：GP 一键换肤 → 视觉 Accent 画刷跟随。
    /// MV 流程引擎（PluginService/Project/LogicMethod）完全不感知 GP——桥是单向解耦的。
    /// </para>
    /// </summary>
    public sealed class VisionBridge : IDisposable
    {
        public static VisionBridge? Current { get; private set; }

        private readonly IServiceProvider _services;
        private readonly ILogger _logger;
        private readonly List<IDisposable> _subscriptions = new();

        /// <summary>当前方案文件路径（GP 菜单「保存方案」的另存语义）。</summary>
        public static string? CurrentSolutionPath { get; set; }

        /// <summary>已落库统计但尚未推送到看板的记录数（看板页刷新用）。</summary>
        public static event Action? RunRecordAdded;

        /// <summary>GP 语言切换后的 UI 刷新通知（视觉域页面订阅）。</summary>
        public static event Action? LanguageChangedForUi;

        private static WhTechGP.Application.Services.ILanguageService? _languageService;

        /// <summary>按资源键取 GP 词条（8 语种）。未接通或键缺失返回 null，调用方用中文兜底。</summary>
        public static string? GetString(string key)
            => _languageService?.GetStringOrNull(key);

        public VisionBridge(IServiceProvider services, ILogger? logger)
        {
            _services = services;
            _logger = logger ?? NullLogger.Instance;
            Current = this;
        }

        // ------------------------------------------------------------ 1 告警

        private void HookAlarm()
        {
            Logger.LogAdded += OnVisionLog;
        }

        private void OnVisionLog(string message, eMsgType msgType)
        {
            if (msgType != eMsgType.Error && msgType != eMsgType.Alarm) return;
            if (_services.GetService<IAlarmService>() is not { } alarm) return;

            // GP 告警服务自身兜异常；这里再做一层，保证绝不反向影响视觉流程
            try
            {
                var level = msgType == eMsgType.Alarm ? "Critical" : "Error";
                _ = alarm.RaiseAsync("VISION_LOG", "机器视觉", level, message);
            }
            catch
            {
            }
        }

        // ------------------------------------------------------------ 2 审计

        public void Audit(string action, string description)
        {
            try
            {
                if (_services.GetService<IAuditService>() is { } audit)
                    _ = audit.LogAsync(action, "VisionSolution", null, description);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "视觉审计写入失败：{Action}", action);
            }
        }

        // ------------------------------------------------------------ 3 调度

        private void RegisterJob(IConfiguration? configuration)
        {
            if (_services.GetService<IJobScheduler>() is not { } scheduler) return;

            var intervalSeconds = configuration?["Vision:AutoRunIntervalSeconds"];
            var enabled = string.Equals(configuration?["Vision:AutoRunEnabled"], "true", StringComparison.OrdinalIgnoreCase);

            scheduler.Register(new JobDefinition
            {
                Id = "Vision.SolutionRun",
                Name = "视觉方案定时执行",
                Description = "按固定间隔触发视觉方案运行一次（ExecuteOnce）。默认停用，可在系统监控中启用。",
                Interval = TimeSpan.FromSeconds(TryParseInt(intervalSeconds, 30)),
                Enabled = enabled,
                StartDelay = TimeSpan.FromSeconds(10),
                Timeout = TimeSpan.FromMinutes(5),
                Execute = (sp, ct) =>
                {
                    Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            VM.Start.Services.Solution.Ins.ExecuteOnce();
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "视觉方案定时执行失败");
                        }
                    }));
                    return Task.CompletedTask;
                },
            });
        }

        private static int TryParseInt(string? value, int fallback)
            => int.TryParse(value, out var v) && v > 0 ? v : fallback;

        // ------------------------------------------------------------ 4 数据落库

        private void HookStatistics()
        {
            ProjectCycleHook.CycleCompleted += OnCycleCompleted;
        }

        private void OnCycleCompleted(int projectId, string projectName, long elapsedMs, int moduleCount, int failedCount)
        {
            try
            {
                if (_services.GetService<IConnectionFactory>() is not { } factory) return;

                var record = new VisionRunRecord
                {
                    ProjectId = projectId,
                    ProjectName = projectName,
                    StartedAt = DateTime.Now.AddMilliseconds(-elapsedMs),
                    ElapsedMs = elapsedMs,
                    IsOk = failedCount == 0,
                    ModuleCount = moduleCount,
                    FailedModules = failedCount,
                    Source = "Vision",
                    CreatedAt = DateTime.Now,
                };

                using var conn = factory.CreateConnection();
                conn.Open();
                var q = (Func<string, string>)factory.Dialect.Quote;
                var columns = new[] { "ProjectId", "ProjectName", "StartedAt", "ElapsedMs", "IsOk",
                                      "ModuleCount", "FailedModules", "Source", "CreatedAt" };
                conn.Execute(
                    "INSERT INTO " + q("vision_run_records") + " (" +
                    string.Join(", ", columns.Select(q)) + ") VALUES (" +
                    string.Join(", ", columns.Select(c => factory.Dialect.ParameterPrefix + c)) + ")",
                    record);

                RunRecordAdded?.Invoke();
            }
            catch (Exception ex)
            {
                // 统计落库失败不重试、不打扰流程（旁路能力）
                _logger.LogDebug(ex, "视觉统计落库失败");
            }
        }

        /// <summary>查询最近的运行记录（统计看板数据源）。分页语法按当前方言生成（三库兼容）。</summary>
        public List<VisionRunRecord> QueryRecentRecords(int limit = 500)
        {
            var factory = _services.GetService<IConnectionFactory>();
            if (factory is null) return new List<VisionRunRecord>();

            using var conn = factory.CreateConnection();
            conn.Open();

            // 统一走平台方言层：SQL Server 用 TOP(n)，MySQL/SQLite 用尾部 LIMIT n。
            // 标识符按方言加引号，limit 经 EnsurePositive 校验，杜绝拼接注入。
            var dialect = factory.Dialect;
            var q = (Func<string, string>)dialect.Quote;
            var isSqlServer = dialect.Provider == DatabaseProvider.SqlServer;
            var safeLimit = Math.Max(1, limit);
            var topOrLimit = dialect.Limit(safeLimit);
            var sql =
                "SELECT " + (isSqlServer ? topOrLimit + " " : string.Empty) +
                string.Join(", ", new[] { "Id", "ProjectId", "ProjectName", "StartedAt", "ElapsedMs",
                                          "IsOk", "ModuleCount", "FailedModules", "Source", "CreatedAt" }.Select(q)) +
                " FROM " + q("vision_run_records") + " ORDER BY " + q("Id") + " DESC" +
                (isSqlServer ? string.Empty : " " + topOrLimit);
            return conn.Query<VisionRunRecord>(sql).ToList();
        }

        // ------------------------------------------------------------ 5 权限

        // ------------------------------------------------------------ 6 多语言

        private void HookLanguage(ILanguageService? language)
        {
            if (language is null) return;

            _languageService = language;
            ApplyCulture(language);
            language.LanguageChanged += OnLanguageChanged;
        }

        private void OnLanguageChanged(object? sender, EventArgs e)
        {
            if (_services.GetService<ILanguageService>() is { } language) ApplyCulture(language);
            try
            {
                LanguageChangedForUi?.Invoke();
            }
            catch
            {
            }
        }

        private void ApplyCulture(ILanguageService language)
        {
            try
            {
                var code = language.CurrentLanguage?.Code;
                if (string.IsNullOrWhiteSpace(code)) return;
                WPFLocalizeExtension.Engine.LocalizeDictionary.Instance.Culture =
                    new System.Globalization.CultureInfo(code);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "视觉域语言跟随失败");
            }
        }

        // ------------------------------------------------------------ 7 主题

        private void HookTheme(IThemeService? theme)
        {
            if (theme is null) return;
            VisionThemeService.Apply(theme.CurrentTheme);
            theme.ThemeChanged += OnThemeChanged;
        }

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            try
            {
                if (_services.GetService<IThemeService>() is { } theme)
                    VisionThemeService.Apply(theme.CurrentTheme);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "视觉域主题跟随失败");
            }
        }

        // ------------------------------------------------------------ 组装

        /// <summary>启动全部通道（GP 插件 InitializeAsync 调用，各通道独立兜异常）。</summary>
        public void Start(IConfiguration? configuration)
        {
            TryRun("告警通道", HookAlarm);
            TryRun("调度通道", () => RegisterJob(configuration));
            TryRun("统计通道", HookStatistics);
            TryRun("统计看板", () =>
            {
                // DockView 在 VisionHostRuntime.Initialize() 中先于本 Bridge 构造，
                // 共享 VM 那会儿拿不到 Current 而漏订阅；这里补订阅并立即回读一次，
                // 让启动前已落库的历史周期也能立刻显示在统计条上。
                var shared = VisionDashboardViewModel.Shared;
                shared.EnsureSubscribed();
                _ = shared.RefreshAsync();
            });
            TryRun("语言通道", () =>
            {
                HookLanguage(_services.GetService<ILanguageService>());
            });
            TryRun("主题通道", () =>
            {
                HookTheme(_services.GetService<IThemeService>());
            });

            // 权限通道：**不再**在这里按「未授权」兜底下发一次。
            // 插件初始化早于登录，此处下发的是 false，而且走 Dispatcher.BeginInvoke 异步生效——
            // 它可能晚于登录后的正式下发执行，把刚打开的权限又改回全禁用
            // （用户表现：全局变量页的新建/保存/删除配方按钮一直灰着，点了没反应）。
            // 正确时机由 VisionPlugin 负责：登录后第一次激活 + 每次打开视觉面板时各刷一次。
        }

        private void TryRun(string channel, Action action)
        {
            try
            {
                action();
                _logger.LogInformation("VisionBridge {Channel} 已接通", channel);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "VisionBridge {Channel} 接通失败（不影响视觉功能）", channel);
            }
        }

        public void Dispose()
        {
            Logger.LogAdded -= OnVisionLog;
            ProjectCycleHook.CycleCompleted -= OnCycleCompleted;
            if (_services.GetService<ILanguageService>() is { } language)
                language.LanguageChanged -= OnLanguageChanged;
            if (_services.GetService<IThemeService>() is { } theme)
                theme.ThemeChanged -= OnThemeChanged;
            RunRecordAdded = null;
            if (ReferenceEquals(Current, this)) Current = null;
        }
    }
}
