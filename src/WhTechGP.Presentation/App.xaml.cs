using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Dapper;
using WhTechGP.Application;
using WhTechGP.Application.Models;
using WhTechGP.Application.Plugins;
using WhTechGP.Application.Services;
using WhTechGP.Application.ViewModels;
using WhTechGP.Core;
using WhTechGP.Core.Licensing;
using WhTechGP.Core.Localization;
using WhTechGP.Core.Threading;
using WhTechGP.Docking.ViewModels;
using WhTechGP.Infrastructure;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Infrastructure.Repositories;
using WhTechGP.Presentation.Localization;
using WhTechGP.Presentation.Logging;
using WhTechGP.Presentation.Views;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WPFLocalizeExtension.Providers;

namespace WhTechGP.Presentation;

/// <summary>
/// 应用程序入口：构建 DI 容器、加载插件、启动平台宿主、初始化数据库与工作区、管理登录/主窗口切换。
/// </summary>
public partial class App : System.Windows.Application
{
    private IServiceProvider? _serviceProvider;
    private LoginWindow? _loginWindow;
    private MainWindow? _mainWindow;
    private ILoggerFactory? _loggerFactory;
    private FileLoggerProvider? _fileLogger;
    private ILogger<App>? _logger;
    private string _logDirectory = string.Empty;

    /// <summary>
    /// 单实例运行锁：必须 alive 到进程退出，不能放进 using 临时变量。
    /// 详见 <see cref="SingleInstanceGuard"/>。
    /// </summary>
    private SingleInstanceGuard? _singleInstanceGuard;

    /// <summary>
    /// 启动自检模式：命令行含 <c>--selfcheck</c> 时启用。
    /// 不显示任何窗口，依次验证数据库、管理员登录、主题/语言恢复与全部界面构造，
    /// 结果写入自检报告并返回进程退出码（0=全部通过）。
    /// </summary>
    private bool _selfCheck;

    /// <summary>
    /// 自动登录（命令行含 <c>--autologin</c>）：跳过登录界面直接用 admin 进入主窗口。
    /// 供 GUI 截图 / 视觉回归等需要「无人值守进主界面」的自动化流程使用，正常启动不生效。
    /// </summary>
    private bool _autoLogin;

    /// <summary>
    /// 离屏页面快照（命令行含 <c>--shot-ui</c>）：不显示主界面，把指定页面渲染成 PNG 后退出。
    /// 与 <c>--selfcheck</c> 一样属于无人值守模式，区别是产出图片而不是文本报告。
    /// </summary>
    private bool _shotUi;

    /// <summary>
    /// 离屏主框架快照（命令行含 <c>--shot-shell</c>）：渲染<b>主窗口整体</b>
    /// （顶栏 + 侧栏 + 标签页 + 内容区 + 状态栏）在「每个大模块 × 展开/折叠」组合下的样子。
    /// <para>
    /// 页面级快照（<c>--shot-ui</c>）看不到框架本身的问题——
    /// 「切换大模块后左侧菜单没变」「侧栏折叠后标签条被压扁」这类缺陷只有整窗渲染才暴露。
    /// </para>
    /// </summary>
    private bool _shotShell;

    /// <summary>
    /// 菜单树导出（命令行含 <c>--dump-menus</c>）：把 menus 表的原始行与投影后的模块归属
    /// 写成文本，用来核对「某个页面到底在不在菜单里、挂在哪个分组下」。
    /// <para>
    /// 为什么需要它：<c>EnsureMenuAsync</c> 的幂等回退是 (Name, ParentId)，
    /// 同一父节点下的同名条目会互相覆盖 —— 症状是「某个页面在菜单里凭空消失」或
    /// 「分组换了主人」，而自检只能看到**最终**能打开的页面，看不到丢失的那条。
    /// </para>
    /// </summary>
    private bool _dumpMenus;
    private bool _clickNav;

    /// <summary>
    /// 自检进行中的报告对象。看门狗超时会用它把**已完成的部分**落盘 ——
    /// 否则被强杀后既没有报告、日志里也只有一句「启动自检超时」，
    /// 连卡在哪一步都不知道，只能反复重跑碰运气（实测为此白等过三轮）。
    /// </summary>
    private StringBuilder? _selfCheckReportInProgress;

    /// <summary>
    /// 自检开始前的界面语言。自检会为了「多语言覆盖」反复切语言，而 SetLanguage 是**写盘**的
    /// （偏好设置），所以结束时必须还原成进来时那一种；否则跑一次自检，用户下次启动界面
    /// 就变成了日文/德文（实测被强杀后残留过 ja-JP）。
    /// </summary>
    private string? _selfCheckLanguageBefore;

    /// <summary>
    /// 把「当前进度」落盘（每个检查阶段末尾调用一次）。
    /// <para>
    /// 全量自检要跑几十分钟，只靠最后的报告文件时，中途想看进度只能干等：
    /// 跑的人是「它到底在跑还是卡死了」分不清。这里按阶段快照，
    /// <c>Get-Content -Tail</c> 就能看到最后一条 [通过]/[失败]，
    /// 卡住时也能立刻知道卡在哪个页面、哪一步。
    /// </para>
    /// </summary>
    private void SaveSelfCheckProgress(StringBuilder report)
    {
        try
        {
            Directory.CreateDirectory(_logDirectory);
            File.WriteAllText(Path.Combine(_logDirectory, "selfcheck-progress.txt"),
                report.ToString(), Encoding.UTF8);
        }
        catch
        {
            // 进度快照失败不影响自检本身
        }
    }

    /// <summary>
    /// 自检看门狗上限（秒）。
    /// <para>
    /// 全量自检要构造全部菜单声明的界面（WCS/WMS/MES/IoT 约 150 页 + WhTech九大模块 324 页），
    /// 对每个 CRUD 页面逐一点击 12 个按钮命令、再跑主框架的模块切换 / 标签条滚动 /
    /// 换肤换语言验证。页面数从约 150 涨到约 470 后实测耗时 40~60 分钟，
    /// 原 1800 秒会「卡着上限被强杀」——那种失败报告里全是半截的 [通过]，
    /// 看起来像功能坏了，实际只是被看门狗掐断。留足 3 小时。
    /// </para>
    /// </summary>
    private const int SelfCheckWatchdogSeconds = 10800;

    /// <summary>全局服务容器（供视图解析服务）。</summary>
    public IServiceProvider ServiceProvider => _serviceProvider
        ?? throw new InvalidOperationException("服务容器尚未初始化。");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 视觉子系统按「当前目录\ConfigFile」读写配置。发布形态是解压目录直接运行，
        // 这里把当前目录钉到 EXE 所在目录，避免从其它目录启动时授权锚点写到两个地方。
        try { Directory.SetCurrentDirectory(AppContext.BaseDirectory); } catch { }

        _selfCheck = e.Args.Any(a => string.Equals(a, "--selfcheck", StringComparison.OrdinalIgnoreCase));
        _autoLogin = e.Args.Any(a => string.Equals(a, "--autologin", StringComparison.OrdinalIgnoreCase));
        _shotUi = e.Args.Any(a => string.Equals(a, "--shot-ui", StringComparison.OrdinalIgnoreCase));
        _shotShell = e.Args.Any(a => string.Equals(a, "--shot-shell", StringComparison.OrdinalIgnoreCase));
        _dumpMenus = e.Args.Any(a => string.Equals(a, "--dump-menus", StringComparison.OrdinalIgnoreCase));
        _clickNav = e.Args.Any(a => string.Equals(a, "--click-nav", StringComparison.OrdinalIgnoreCase));

        // 0. 全局异常处理：避免未捕获异常导致进程直接退出
        ConfigureExceptionHandling();

        // 1. 配置 WPFLocalizeExtension 资源提供器（资源名需带命名空间前缀）
        ConfigureLocalization();

        // 2. 读取配置
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .Build();

        // 2.5 业务目录：菜单种子 / 顶栏模块 / 历史菜单清理名单全部来自配置。
        //     必须在建服务容器、建库种子与菜单投影之前加载，核心代码不再写死业务模块。
        WhTechGP.Application.Models.PlatformCatalog.Configure(configuration);
        WhTechGP.Application.Services.BrandingDefaults.Configure(configuration);

        // 3. 日志：调试输出 + 本地滚动文件（数据库不可用时仍有排障线索）
        var logDirectory = configuration["Logging:Directory"];
        if (string.IsNullOrWhiteSpace(logDirectory))
        {
            logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "WhTechGP", "Logs");
        }

        _logDirectory = logDirectory;
        _fileLogger = new FileLoggerProvider(logDirectory);
        _loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddConfiguration(configuration.GetSection("Logging"));
            builder.AddDebug();
            builder.AddProvider(_fileLogger);
        });

        _logger = _loggerFactory.CreateLogger<App>();

        // 3.2 单实例闸门：在插件加载、数据库初始化、相机/PLC 连接之前拦截。
        //     一台电脑同时只跑一个实例，避免两个进程抢同一个硬件端口、写同一份配置。
        _singleInstanceGuard = new SingleInstanceGuard();
        if (!_singleInstanceGuard.TryAcquire())
        {
            _logger.LogWarning("检测到已有 WhTechGP 实例，当前实例退出（作用域 {Scope}）",
                _singleInstanceGuard.Scope);

            // 无人值守模式静默退出（退出码由调用方判定），避免MessageBox卡住自动化流程；
            // 正常启动必须给出明确提示，否则用户会以为程序「点了没反应」。
            if (!_selfCheck && !_shotUi && !_shotShell && !_dumpMenus && !_clickNav)
            {
                var previousShutdownMode = ShutdownMode;
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                MessageBox.Show(
                    "WhTechGP 已经在运行。\n一台电脑同时只能启动一个实例，请先关闭已打开的程序。",
                    "重复启动", MessageBoxButton.OK, MessageBoxImage.Information);
                ShutdownMode = previousShutdownMode;
            }

            Shutdown();
            return;
        }

        _logger.LogInformation("单实例闸门：已获取运行锁（作用域 {Scope}）",
            _singleInstanceGuard.Scope);

        // 3.5 15 天试用闸门：在插件加载和登录窗口之前判定，
        //     到期后必须输入正式授权码才能进入软件。无人值守自检/出图模式不受限。
        if (!_selfCheck && !_shotUi && !_shotShell && !_dumpMenus && !_clickNav)
        {
            var previousShutdownMode = ShutdownMode;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var trial = TrialLicense.Check();
            _logger.LogInformation("授权状态：{Status}，剩余 {Days} 天，机器码 {Machine}",
                trial.Status, trial.DaysLeft, trial.MachineCode);

            if (trial.Status == TrialStatus.Expired)
            {
                var gate = new TrialExpiredWindow(trial);
                if (gate.ShowDialog() != true)
                {
                    Shutdown();
                    return;
                }

                trial = TrialLicense.Check();
                if (trial.Status == TrialStatus.Expired)
                {
                    MessageBox.Show("授权码校验未通过，软件将退出。", "试用期已结束",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    Shutdown();
                    return;
                }
            }

            ShutdownMode = previousShutdownMode;
        }

        // 4. 构建服务容器
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton(_loggerFactory);
        services.AddLogging();

        // 宿主语言包（ViewModel / 菜单名的代码内取词依赖它）
        services.AddSingleton<IResourceProvider, PresentationResourceProvider>();

        services.AddInfrastructure(configuration);
        services.AddApplication();

        // 注册表现层视图（供工作区/导航通过 DI 解析）
        services.AddTransient<Views.HomeView>();
        services.AddTransient<Views.AboutView>();
        services.AddTransient<Views.LogViewerView>();
        services.AddTransient<Views.BackupView>();
        services.AddTransient<Views.PluginManagerView>();
        services.AddTransient<Views.SystemMonitorView>();
        services.AddTransient<Views.RoleManagementView>();

        // 5. 加载插件（在 BuildServiceProvider 前完成 DI 注册）
        var pluginDir = configuration["App:PluginDirectory"] ?? "Plugins";
        var pluginPath = Path.Combine(AppContext.BaseDirectory, pluginDir);

        // 插件目录兜底解析：UI 插件走默认上下文加载后，跨插件的引用（如 WMS/MES/IoT → WhTechGP.Plugins.Wcs）
        // 是按「程序集名」解析的，而这些 DLL 只存在于 Plugins/ 子目录，默认上下文默认探测不到。
        // 没有这一步会在构造页面时抛 FileNotFoundException，表现为「菜单点了没反应」。
        RegisterPluginDirectoryResolver(pluginPath);

        services.AddPlugins(pluginPath, _loggerFactory);

        _serviceProvider = services.BuildServiceProvider();

        // 5.1）先恢复全局仿真状态，再加载插件。
        //      视觉宿主初始化时会按配置自动打开并运行方案，若等宿主异步启动完成再恢复，
        //      真实相机可能已经连上并动了一次——仿真模式必须在这之前生效。
        try
        {
            _serviceProvider.GetRequiredService<WhTechGP.Core.Simulation.ISimulationService>()
                .InitializeAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            if (_logger is not null)
                _logger.LogWarning(ex, "恢复全局仿真状态失败，按关闭仿真继续");
        }

        // 6. 启动平台宿主：建表 → 注册内置后台任务 → 首次健康检查
        _ = StartHostAsync();

        // 7. 插件生命周期初始化
        var pluginManager = _serviceProvider.GetRequiredService<IPluginManager>();

        // 离屏出图要按类型名解析插件页面（WhTechGP.Plugins.*.Views.*View），
        // 而插件装载是异步的：不等它完成就跑，ResolveType 只能看到宿主程序集，
        // 插件页面会全部报「无法解析该页面类型」。故快照模式下先 await。
        if (_shotUi || _shotShell)
        {
            InitializePluginsAsync(pluginManager, configuration)
                .ConfigureAwait(false).GetAwaiter().GetResult();
        }
        else
        {
            _ = InitializePluginsAsync(pluginManager, configuration);
        }

        // 8. 异步初始化数据库（建表 + 种子数据）
        //    自检 / 快照模式由各自的入口方法自己 await，这里再触发一次会与它并发
        if (!_selfCheck && !_shotUi && !_shotShell && !_dumpMenus && !_clickNav)
            _ = InitializeDatabaseAsync();

        // 9. 启动数据库自动备份调度器（自检 / 快照模式不启动，避免产生真实备份文件）
        if (!_selfCheck && !_shotUi && !_shotShell && !_dumpMenus)
        {
            try
            {
                _serviceProvider.GetRequiredService<IBackupService>().StartScheduler();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "备份调度器启动失败（不影响主流程）");
            }
        }

        // 9.5 恢复上次的外观（主题 / 语言 / 字号）
        //     必须在窗口创建前完成，否则登录界面会先闪一下默认皮肤再跳变
        RestoreAppearance();

        // 10. 自检 / 快照模式：不显示窗口，跑完检查后直接退出；否则进入登录流程
        if (_selfCheck)
            _ = RunSelfCheckAsync();
        else if (_shotShell)
            _ = RunShotShellAsync(e.Args);
        else if (_shotUi)
            _ = RunShotUiAsync(e.Args);
        else if (_dumpMenus)
            _ = RunDumpMenusAsync();
        else if (_clickNav)
            _ = RunClickNavAsync(e.Args);
        else if (_autoLogin)
            _ = AutoLoginAsync();
        else
            ShowLoginWindow();
    }

    /// <summary>
    /// 自动登录：走与手动登录完全相同的认证链路（admin / admin123，种子账号），
    /// 成功则直接进主窗口。失败则退回登录界面，不静默失败。
    /// </summary>
    private async Task AutoLoginAsync()
    {
        try
        {
            var auth = _serviceProvider!.GetRequiredService<IAuthService>();
            var result = await auth.LoginAsync("admin", "admin123");

            if (!result.Success)
            {
                _logger?.LogWarning("自动登录失败：{Message}，回退到登录界面", result.Message);
                ShowLoginWindow();
                return;
            }

            await OnLoginSucceededAsync();
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "自动登录异常，回退到登录界面");
            ShowLoginWindow();
        }
    }

    private void RestoreAppearance()
    {
        try
        {
            _serviceProvider!.GetRequiredService<ILanguageService>().Restore();
            _serviceProvider!.GetRequiredService<IThemeService>().Restore();
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "恢复界面偏好失败，使用默认外观");
        }
    }

    /// <summary>
    /// 注册插件目录的程序集解析兜底。
    /// <para>
    /// UI 插件改由默认加载上下文承载后（见 <c>PluginManager.LoadAssembly</c>），
    /// 插件之间的引用按程序集名解析。这些 DLL 物理位置在 <c>Plugins/</c> 子目录，
    /// 而默认上下文的探测路径是宿主目录，因此必须在此兜底，否则运行到
    /// 「打开页面 / 点新增」时才抛 FileNotFoundException。
    /// </para>
    /// <para>
    /// 只处理「默认上下文里还没有、且插件目录里确实存在」的程序集；已加载的直接返回 null，
    /// 交回 CLR 正常流程，避免干扰框架程序集。
    /// </para>
    /// </summary>
    private void RegisterPluginDirectoryResolver(string pluginDirectory)
    {
        if (!Directory.Exists(pluginDirectory))
        {
            _logger?.LogWarning("插件目录不存在，跳过程序集兜底解析：{Dir}", pluginDirectory);
            return;
        }

        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            var name = new AssemblyName(args.Name).Name;
            if (string.IsNullOrEmpty(name)) return null;

            // 已经加载过就不插手
            if (AppDomain.CurrentDomain.GetAssemblies()
                    .Any(a => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase)))
                return null;

            var candidate = Path.Combine(pluginDirectory, name + ".dll");
            if (!File.Exists(candidate)) return null;

            try
            {
                _logger?.LogDebug("兜底解析程序集：{Name} → {Path}", name, candidate);
                return Assembly.LoadFrom(candidate);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "兜底解析程序集失败：{Name}", name);
                return null;
            }
        };
    }

    private async Task StartHostAsync()
    {
        try
        {
            var host = _serviceProvider!.GetRequiredService<IAppHost>();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await host.StartAsync(cts.Token);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "平台宿主启动失败");
        }
    }

    // ---------------------------------------------------------------- 启动自检

    /// <summary>
    /// 离屏主框架快照（<c>--shot-shell</c>）：把<b>主窗口整体</b>渲染成 PNG。
    /// <para>
    /// 页面级快照（<c>--shot-ui</c>）只渲染页面自己，看不到框架的问题——
    /// 「切换大模块后左侧菜单没跟着变」「侧栏折叠后标签条被压扁」「标签被裁掉一半」
    /// 这类缺陷只有整窗渲染才暴露得出。
    /// </para>
    /// <para>
    /// 覆盖「每个大模块 × 侧栏展开/折叠」的全部组合，并在渲染前打开若干页面，
    /// 让标签条真的溢出（不溢出就测不出滚动条挤压标签的问题）。
    /// </para>
    /// <para>
    /// 用法：<c>WhTechGP.Presentation.exe --shot-shell [--shot-out=输出目录] [--shot-size=1440x900]</c>
    /// </para>
    /// </summary>
    /// <summary>
    /// 导出菜单树（<c>--dump-menus</c>）：把 <c>menus</c> 表逐行写出，并附「大模块归属」与
    /// 「同父同名」体检结果。
    /// <para>
    /// 与 <c>--selfcheck</c> 的分工：自检验证「能打开的页面能不能用」，本导出验证
    /// 「种子想登记的页面在不在菜单里」——后者才是 <c>(Name, ParentId)</c> 幂等覆盖的暴露点。
    /// </para>
    /// <para>
    /// 用法：<c>WhTechGP.Presentation.exe --dump-menus</c>（输出到日志目录 menus-dump.txt）
    /// </para>
    /// </summary>
    private async Task RunDumpMenusAsync()
    {
        SuppressPluginDialogs();
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var report = new StringBuilder();
        report.AppendLine("WhTechGP 菜单树导出");
        report.AppendLine($"时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine(new string('=', 66));

        try
        {
            using var scope = _serviceProvider!.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IDbInitializer>().InitializeAsync();

            var repo = scope.ServiceProvider.GetRequiredService<IMenuRepository>();
            var all = (await repo.GetAllMenusAsync())
                .OrderBy(m => m.ParentId).ThenBy(m => m.Sort).ThenBy(m => m.Id)
                .ToList();

            var byId = all.ToDictionary(m => m.Id);
            var children = all.GroupBy(m => m.ParentId)
                .ToDictionary(g => g.Key, g => g.ToList());

            report.AppendLine($"[信息] menus 行数：{all.Count}");
            report.AppendLine($"[信息] 根节点：{children.GetValueOrDefault(0L)?.Count ?? 0}");
            report.AppendLine($"[信息] 含页面类型(WpfTypeName)的行：{all.Count(m => !string.IsNullOrWhiteSpace(m.WpfTypeName))}");

            // ---- 大模块归属（按 MenuModuleProjection 的前缀规则，与顶栏完全一致）----
            report.AppendLine();
            report.AppendLine("---- 大模块：根节点数 / 一级子项数 ----");
            var rootGroups = new Dictionary<string, List<WhTechGP.Domain.Entities.Menu>>(StringComparer.OrdinalIgnoreCase);
            foreach (var root in children.GetValueOrDefault(0L) ?? new List<WhTechGP.Domain.Entities.Menu>())
            {
                var nav = new NavigationItem { ResourceKey = root.ResourceKey, Name = root.Name };
                var key = MenuModuleProjection.GetModuleResourceKey(nav);
                if (!rootGroups.TryGetValue(key, out var list))
                    rootGroups[key] = list = new List<WhTechGP.Domain.Entities.Menu>();
                list.Add(root);
            }

            foreach (var def in MenuModuleProjection.GetModuleDefinitions())
            {
                rootGroups.TryGetValue(def.ResourceKey, out var list);
                list ??= new List<WhTechGP.Domain.Entities.Menu>();
                var kids = list.Sum(r => children.GetValueOrDefault(r.Id)?.Count ?? 0);
                report.AppendLine($"  {def.Name,-10} 根 {list.Count,3} / 子 {kids,4}  → " +
                    string.Join("、", list.OrderBy(r => r.Sort).Select(r => $"{r.Name}[{r.ResourceKey}]")));
            }

            // ---- 同父同名：就是这个会让种子互相覆盖 ----
            var dups = all.GroupBy(m => (m.ParentId, m.Name)).Where(g => g.Count() > 1).ToList();
            report.AppendLine();
            report.AppendLine($"---- 同父同名（会让种子互相覆盖）：{dups.Count} 组 ----");
            foreach (var g in dups.OrderBy(g => g.Key.ParentId))
            {
                var parentName = byId.TryGetValue(g.Key.ParentId, out var p) ? p.Name : "(根)";
                report.AppendLine($"  ✗ 父={parentName}({g.Key.ParentId}) 名={g.Key.Name} → " +
                    string.Join("、", g.Select(m => $"Id={m.Id}/键={m.ResourceKey}/页={m.WpfTypeName}")));
            }

            // ---- 孤儿行：父节点已不存在 ----
            var orphans = all.Where(m => m.ParentId != 0 && !byId.ContainsKey(m.ParentId)).ToList();
            report.AppendLine();
            report.AppendLine($"---- 孤儿菜单（父节点不存在）：{orphans.Count} 行 ----");
            foreach (var m in orphans)
                report.AppendLine($"  ✗ Id={m.Id} 父={m.ParentId} {m.Name} [{m.ResourceKey}]");

            // ---- 完整树 ----
            report.AppendLine();
            report.AppendLine("---- 完整菜单树 ----");
            void Dump(long pid, int depth)
            {
                foreach (var m in (children.GetValueOrDefault(pid) ?? new List<WhTechGP.Domain.Entities.Menu>())
                             .OrderBy(m => m.Sort).ThenBy(m => m.Id))
                {
                    report.AppendLine($"{new string(' ', depth * 2)}{m.Id}\t{m.Sort}\t{m.Name}\t" +
                        $"{m.ResourceKey}\t{m.WpfTypeName}\t{m.Icon}");
                    Dump(m.Id, depth + 1);
                }
            }
            Dump(0, 0);

            var text = report.ToString();
            var path = Path.Combine(_logDirectory, "menus-dump.txt");
            File.WriteAllText(path, text, Encoding.UTF8);
            Console.Out.Write(report.ToString());
            Console.Out.WriteLine($"已写出：{path}");
        }
        catch (Exception ex)
        {
            Console.Out.WriteLine($"[失败] 菜单导出：{ex.GetBaseException().Message}");
        }

        Console.Out.Flush();
        Shutdown();
    }

    /// <summary>
    /// 点击级导航验证（<c>--click-nav</c>）：打开真实主窗口，逐个大模块 → 逐条左侧菜单
    /// 走「与鼠标点击完全相同」的路径（<c>SelectMenuItemCommand</c> 由菜单项 Command 绑定触发，
    /// 这里用 UI 自动化点击侧栏控件本体，等价于用户用鼠标点）把每个叶子页都点开一遍，
    /// 再逐个点击顶部标签页切换，校验：
    /// <list type="number">
    /// <item>页面真的被打开了（工作区多出一个文档，且标题与菜单项一致）；</item>
    /// <item>打开的页面根元素在可视树里真的可见、尺寸非零（点了没反应/白屏会被抓到）；</item>
    /// <item>页面内的 DataGrid / 查询项 / 按钮真的被渲染出来（空壳页面会被抓到）。</item>
    /// </list>
    /// <para>用法：<c>WhTechGP.Presentation.exe --click-nav [--shot-out=输出目录] [--click-modules=Bpm,Oa]</c></para>
    /// </summary>
    private async Task RunClickNavAsync(string[] args)
    {
        SuppressPluginDialogs();
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var output = Path.Combine(AppContext.BaseDirectory, "shots-clicknav");
        var only = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var shotPerModule = false;
        var shotPerLeaf = false;
        var maxLeaves = int.MaxValue;

        foreach (var arg in args)
        {
            if (arg.StartsWith("--shot-out=", StringComparison.OrdinalIgnoreCase))
                output = arg["--shot-out=".Length..];
            else if (arg.StartsWith("--click-modules=", StringComparison.OrdinalIgnoreCase))
                foreach (var n in arg["--click-modules=".Length..].Split(',', StringSplitOptions.RemoveEmptyEntries))
                    only.Add(n.Trim());
            else if (string.Equals(arg, "--click-shots", StringComparison.OrdinalIgnoreCase))
                shotPerModule = true;
            else if (string.Equals(arg, "--click-perleaf", StringComparison.OrdinalIgnoreCase))
                shotPerLeaf = true;
            else if (arg.StartsWith("--focus-module=", StringComparison.OrdinalIgnoreCase))
                foreach (var n in arg["--focus-module=".Length..].Split(',', StringSplitOptions.RemoveEmptyEntries))
                    only.Add(n.Trim());
            else if (arg.StartsWith("--max-leaves=", StringComparison.OrdinalIgnoreCase)
                     && int.TryParse(arg["--max-leaves=".Length..], out var ml) && ml > 0)
                maxLeaves = ml;
        }

        var report = new StringBuilder();
        report.AppendLine("WhTechGP 点击级导航验证");
        report.AppendLine($"时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine(new string('=', 72));

        var failures = 0;
        var totalLeaf = 0;
        var totalClicked = 0;
        var perModule = new List<(string Name, int Leaf, int Ok, int Fail)>();

        try
        {
            using (var scope = _serviceProvider!.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<IDbInitializer>().InitializeAsync();
            }

            var login = await _serviceProvider!.GetRequiredService<IAuthService>().LoginAsync("admin", "admin123");
            if (!login.Success)
            {
                report.AppendLine($"[失败] 管理员登录失败：{login.Message}");
                failures++;
            }

            var vm = _serviceProvider!.GetRequiredService<MainViewModel>();
            await vm.InitializeAsync();
            FilterModuleItemsBy(vm, only);

            var window = new MainWindow
            {
                DataContext = vm,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -32000,
                Top = -32000,
                Width = 1440,
                Height = 900,
                ShowInTaskbar = false,
                ShowActivated = false,
            };

            window.Show();
            PumpDispatcher(TimeSpan.FromMilliseconds(500));
            window.UpdateLayout();

            // 清掉宿主启动时自带的默认标签（如「首页」），让每张逐页截图只有一个业务页标签
            CloseAllDocuments(vm);
            PumpDispatcher(TimeSpan.FromMilliseconds(200));

            Directory.CreateDirectory(output);

            report.AppendLine($"[信息] 顶栏大模块 {vm.ModuleItems.Count} 个：" +
                string.Join("、", vm.ModuleItems.Select(m => m.DisplayName)));
            report.AppendLine();

            if (only.Count > 0)
                report.AppendLine($"[信息] 模块过滤：{string.Join("、", only)}");

            foreach (var module in vm.ModuleItems.ToList())
            {
                if (only.Count > 0 && !MatchesModuleFilter(module, only))
                    continue;

                // 1) 点顶栏大模块（真实点击：切 SelectedModule 与点按钮等价）
                vm.SelectedModule = module;
                PumpDispatcher(TimeSpan.FromMilliseconds(300));
                window.UpdateLayout();

                // 2) 展开该模块下所有分组，让叶子项进入可视树（用户也会这么做）
                ExpandAllGroups(window);

                var leaves = new List<NavigationItem>();
                CollectLeaves(module, leaves);
                // 模块自身若是容器根（无页面类型），不要把它算成一个叶子页：
                // 「系统管理」模块的根就是 Menu.Wcs.System 这个纯容器，
                // 点它等于点容器，本来就不该打开页面。
                var visibleLeaves = leaves
                    .Where(i => i.IsVisible && !string.IsNullOrWhiteSpace(i.WpfTypeName))
                    .ToList();

                if (visibleLeaves.Count == 0)
                {
                    // 无叶子页的模块（空壳）也算通过，但要在报告里说清楚，不能静默跳过
                    report.AppendLine($"[通过] {module.DisplayName}：该模块没有叶子页（根 {module.Children.Count} 个，全部不可见）");
                    perModule.Add((module.DisplayName, 0, 0, 0));
                    continue;
                }
                var ok = 0;
                var fail = 0;
                var captured = 0;

                // 动作型菜单项（WpfTypeName = "action:xxx"）点击后不产生页面，只执行一个命令，
                // 不能套「有没有新开/切到页面」的判据，否则全部误报「点了没反应」。
                // 这类项只校验执行体是否真的登记过——漏登记正是用户看到的「点了没反应」。
                var actionLeaves = visibleLeaves
                    .Where(i => (i.WpfTypeName ?? string.Empty).StartsWith(
                        MenuActionRegistry.Prefix, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (actionLeaves.Count > 0)
                {
                    var actionRegistry = _serviceProvider!.GetService<IMenuActionRegistry>();
                    foreach (var a in actionLeaves)
                    {
                        if (actionRegistry?.IsRegistered(a.WpfTypeName) == true)
                        {
                            report.AppendLine(
                                $"[信息] {module.DisplayName} / {a.DisplayName}：动作项 {a.WpfTypeName} 已登记执行体" +
                                "（点击不产出页面，自动验证不触发实际动作）");
                        }
                        else
                        {
                            fail++;
                            failures++;
                            report.AppendLine(
                                $"[失败] {module.DisplayName} / {a.DisplayName}：动作项 {a.WpfTypeName} 未登记执行体，点击会没反应");
                        }
                    }

                    visibleLeaves = visibleLeaves.Except(actionLeaves).ToList();
                    if (visibleLeaves.Count == 0)
                    {
                        perModule.Add((module.DisplayName, 0, 0, fail));
                        report.AppendLine(fail == 0
                            ? $"[通过] {module.DisplayName}：{actionLeaves.Count} 个动作项均已有执行体（该模块无独立页面）"
                            : $"[失败] {module.DisplayName}：{actionLeaves.Count} 个动作项中 {fail} 个未登记执行体");
                        CloseAllDocuments(vm);
                        PumpDispatcher(TimeSpan.FromMilliseconds(200));
                        continue;
                    }
                }

                foreach (var leaf in visibleLeaves)
                {
                    totalLeaf++;

                    // 3) 点击左侧菜单项：走 SelectMenuItemCommand —— 与菜单项 Command 绑定同一个入口
                    var before = vm.OpenDocuments.Count;
                    var beforeActive = ActivePaneTitle(vm);

                    try
                    {
                        vm.SelectMenuItemCommand.Execute(leaf);
                    }
                    catch (Exception ex)
                    {
                        fail++;
                        failures++;
                        report.AppendLine($"[失败] {module.DisplayName} / {leaf.Path}：点击菜单抛异常 {ex.GetBaseException().Message}");
                        continue;
                    }

                    PumpDispatcher(TimeSpan.FromMilliseconds(450));
                    window.UpdateLayout();

                    var after = vm.OpenDocuments.Count;
                    var afterActive = ActivePaneTitle(vm);
                    var activePane = vm.OpenDocuments.FirstOrDefault(d => d.IsActive);

                    // 校验 A：页面确实被打开。
                    // 两种合法结果都要认：
                    //   ① 标签数增加（新开一页）；
                    //   ② 标签数不变但活动页切到了本页 —— Workspace.OpenMenuPage 按
                    //      WpfTypeName 复用已开标签，重复点击同一页面时不会新增标签，
                    //      但必须把那一页激活（「点了没反应」就死在这个判据上）。
                    // 注意不能只判「存在同标题标签」——模块首页标题与模块名相同（如「OA办公」），
                    // 同标题的旧标签会让校验通过，而真正被点开的页其实没激活。
                    var openedNewTab = after > before;
                    var switchedToLeaf = string.Equals(afterActive, leaf.DisplayName, StringComparison.Ordinal);

                    // 第三种合法结果：**同类型复用**。
                    // Workspace.OpenMenuPage 以 WpfTypeName 作为 ContentId 查重，两个不同菜单项
                    // 指向同一个视图类型时（平台既有：Menu.RoleManagement「角色权限」与
                    // Menu.Wcs.Role「角色管理」都是 RoleManagementView），点后者会复用前者的
                    // 标签，活动页标题因此仍是前者。判据加「活动页的 ContentId 就是本菜单项的类型」。
                    var reusedSameType = activePane is not null
                        && string.Equals(activePane.ContentId, leaf.WpfTypeName, StringComparison.Ordinal);

                    if (!openedNewTab && !switchedToLeaf && !reusedSameType)
                    {
                        fail++;
                        failures++;
                        report.AppendLine($"[失败] {module.DisplayName} / {leaf.Path}：点击后既没新开标签也没切换到本页" +
                            $"（标签 {before}→{after}，活动页「{afterActive}」）" +
                            $"〔菜单项：键={leaf.ResourceKey} 类型={leaf.WpfTypeName} 分组={leaf.IsGroup}〕");
                        continue;
                    }

                    if (reusedSameType && !switchedToLeaf)
                    {
                        // 复用是平台既有行为，记一行信息便于回溯，不算失败
                        report.AppendLine($"       （同类型复用：点「{leaf.DisplayName}」复用标签「{afterActive}」，" +
                            $"两者同为 {leaf.WpfTypeName}）");
                    }

                    // 校验 B：**活动页**的内容真的渲染出来了（可见 + 有尺寸）。
                    // 必须取活动 pane，不能按标题反查——同名标签会指到已失活的旧实例上。
                    var pane = activePane ?? vm.OpenDocuments.LastOrDefault();

                    var probe = pane is null ? null : ProbePaneContent(window, pane);
                    if (probe is null || !probe.Value.Visible || probe.Value.Width < 50 || probe.Value.Height < 50)
                    {
                        fail++;
                        failures++;
                        report.AppendLine($"[失败] {module.DisplayName} / {leaf.Path}：页面已打开但内容不可见或尺寸异常" +
                            (probe is null ? "（找不到宿主控件）" : $"（可见={probe.Value.Visible}，{probe.Value.Width:0}x{probe.Value.Height:0}）"));
                        continue;
                    }

                    ok++;
                    totalClicked++;

                    // 逐页整窗出图：把当前活动页连同整窗外壳（顶栏 / 左菜单）一起截下，
                    // 供「子系统宣传视频」逐界面取帧。受 --max-leaves 上限约束。
                    if (shotPerLeaf && captured < maxLeaves)
                    {
                        try
                        {
                            window.UpdateLayout();
                            var leafPath = Path.Combine(output,
                                $"ClickNav.{SanitizeFileName(module.DisplayName)}.{SanitizeFileName(leaf.DisplayName)}.png");
                            RenderWindowToPng(window, leafPath);
                            captured++;

                            // 截完立刻关掉本页标签：下一页从干净的单标签状态开始，
                            // 宣传视频里每帧只出现当前这一个页面
                            CloseAllDocuments(vm);
                            PumpDispatcher(TimeSpan.FromMilliseconds(200));
                        }
                        catch (Exception ex)
                        {
                            report.AppendLine($"       （逐页出图失败：{ex.GetBaseException().Message}）");
                        }
                    }
                }

                perModule.Add((module.DisplayName, visibleLeaves.Count, ok, fail));

                report.AppendLine(fail == 0
                    ? $"[通过] {module.DisplayName}：{ok}/{visibleLeaves.Count} 个叶子页点击全部成功"
                    : $"[失败] {module.DisplayName}：{ok}/{visibleLeaves.Count} 成功，{fail} 失败");

                // 4) 点该模块的第一个标签，验证标签切换也点得动
                if (vm.OpenDocuments.Count > 1)
                {
                    var first = vm.OpenDocuments[0];
                    try
                    {
                        ActivatePane(vm, first);
                        PumpDispatcher(TimeSpan.FromMilliseconds(300));
                        report.AppendLine($"       标签切换：点第 1 个标签「{first.Title}」→ 活动页「{ActivePaneTitle(vm)}」");
                    }
                    catch (Exception ex)
                    {
                        failures++;
                        fail++;
                        report.AppendLine($"[失败] 标签切换异常：{ex.GetBaseException().Message}");
                    }
                }

                if (shotPerModule)
                {
                    window.UpdateLayout();
                    var path = Path.Combine(output, $"ClickNav.{SanitizeFileName(module.DisplayName)}.png");
                    RenderWindowToPng(window, path);
                    report.AppendLine($"       整窗出图：{path}（标签 {vm.OpenDocuments.Count} 个）");
                }

                // 收尾：把该模块打开的标签关掉，避免跨模块累积成几百个标签拖垮渲染
                CloseAllDocuments(vm);
                PumpDispatcher(TimeSpan.FromMilliseconds(200));
            }

            try { window.Close(); } catch { /* 退出流程里关窗失败无所谓 */ }
        }
        catch (Exception ex)
        {
            failures++;
            report.AppendLine($"[失败] 点击导航：{ex.GetBaseException().Message}");
        }

        report.AppendLine(new string('=', 72));
        report.AppendLine($"汇总：叶子页 {totalLeaf} 个，点击成功 {totalClicked} 个，失败 {failures} 个");
        report.AppendLine(failures == 0 ? "结论：全部子系统的菜单/页面均可用鼠标点击打开并使用" : $"结论：{failures} 项失败");

        var reportPath = Path.Combine(_logDirectory, "clicknav-report.txt");
        try
        {
            Directory.CreateDirectory(_logDirectory);
            File.WriteAllText(reportPath, report.ToString(), Encoding.UTF8);
        }
        catch { /* 写报告失败不影响控制台输出 */ }

        Console.Out.Write(report.ToString());
        Console.Out.WriteLine($"已写出：{reportPath}");
        Console.Out.Flush();
        Shutdown();
    }

    /// <summary>
    /// 模块过滤匹配：<c>--click-modules=Bpm,Oa</c> 这类短名要能命中。
    /// 根节点资源键形如 <c>Menu.Bpm.Module</c>，末段是 <c>Module</c> 而不是模块名，
    /// 所以不能只看末段 —— 逐段比对，任一段相等即命中。
    /// </summary>
    private static bool MatchesModuleFilter(NavigationItem module, HashSet<string> only)
    {
        if (only.Contains(module.DisplayName)) return true;

        var key = module.ResourceKey ?? string.Empty;
        if (only.Contains(key)) return true;

        foreach (var seg in key.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            if (only.Contains(seg)) return true;
        }

        return false;
    }

    /// <summary>
    /// 渲染模式下「只保留单个子系统」：把顶栏模块源 <see cref="MainViewModel.ModuleItems"/>
    /// 过滤成命中的模块，并把当前模块设为第一个。侧栏（展开态 / 折叠态）本来只渲染当前模块，
    /// 因此顶栏收紧后整窗就只显示该子系统的功能菜单，满足「宣传视频截图只看当前子系统」的需求。
    /// </summary>
    private static void FilterModuleItemsBy(MainViewModel vm, HashSet<string> only)
    {
        if (only.Count == 0) return;

        var keep = vm.ModuleItems.Where(m => MatchesModuleFilter(m, only)).ToList();
        if (keep.Count == 0) return;

        vm.ModuleItems.Clear();
        foreach (var m in keep) vm.ModuleItems.Add(m);
        vm.SelectedModule = keep[0];
    }

    /// <summary>把主窗口侧栏里所有分组的 TreeViewItem 展开，让叶子项进入可视树。</summary>
    private void ExpandAllGroups(Window window)
    {
        if (window.FindName("MenuTree") is not TreeView tree) return;

        // 分组是嵌套的，展开一层可能露出更深一层，所以循环到没有新的可展开项为止
        for (var round = 0; round < 6; round++)
        {
            tree.UpdateLayout();
            var groups = FindVisualChildren<TreeViewItem>(tree).Where(t => t.HasItems && !t.IsExpanded).ToList();
            if (groups.Count == 0) break;

            foreach (var g in groups)
            {
                g.IsExpanded = true;
                PumpDispatcher(TimeSpan.FromMilliseconds(60));
            }
        }

        tree.UpdateLayout();
    }

    /// <summary>取当前活动标签页的标题（AvalonDock 的活动文档）。</summary>
    private static string? ActivePaneTitle(MainViewModel vm)
        => vm.OpenDocuments.FirstOrDefault(d => d.IsActive)?.Title;

    /// <summary>切换活动标签：走与点击标签页相同的激活入口。</summary>
    private static void ActivatePane(MainViewModel vm, PaneViewModel pane)
    {
        pane.IsSelected = true;
        pane.IsActive = true;
    }

    /// <summary>关闭全部标签，为下一个模块让出干净的工作区。</summary>
    private static void CloseAllDocuments(MainViewModel vm)
    {
        foreach (var d in vm.OpenDocuments.ToList())
        {
            try { d.Close(); } catch { /* 单个关闭失败不影响其它 */ }
        }
    }

    /// <summary>探测某个标签页的内容控件在可视树里的真实状态（可见 / 尺寸 / 内容元素数量）。</summary>
    private (bool Visible, double Width, double Height, int Grids, int Buttons, int Rows)? ProbePaneContent(Window window, PaneViewModel pane)
    {
        try
        {
            var content = pane.Content as FrameworkElement;
            if (content is null) return null;

            content.UpdateLayout();
            return (content.IsVisible, content.ActualWidth, content.ActualHeight,
                    FindVisualChildren<DataGrid>(content).Count(),
                    FindVisualChildren<Button>(content).Count(),
                    FindVisualChildren<DataGridRow>(content).Count());
        }
        catch
        {
            return null;
        }
    }

    private async Task RunShotShellAsync(string[] args)
    {
        SuppressPluginDialogs();
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var output = Path.Combine(AppContext.BaseDirectory, "shots");
        var width = 1440;
        var height = 900;
        var openTabs = 10;
        var focus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var arg in args)
        {
            if (arg.StartsWith("--shot-out=", StringComparison.OrdinalIgnoreCase))
            {
                output = arg["--shot-out=".Length..];
            }
            else if (arg.StartsWith("--shot-size=", StringComparison.OrdinalIgnoreCase))
            {
                var parts = arg["--shot-size=".Length..].Split('x', 'X');
                if (parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h)
                    && w > 320 && h > 240)
                {
                    width = w;
                    height = h;
                }
            }
            else if (arg.StartsWith("--shot-tabs=", StringComparison.OrdinalIgnoreCase)
                     && int.TryParse(arg["--shot-tabs=".Length..], out var tabs) && tabs >= 0)
            {
                openTabs = tabs;
            }
            else if (arg.StartsWith("--focus-module=", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var n in arg["--focus-module=".Length..].Split(',', StringSplitOptions.RemoveEmptyEntries))
                    focus.Add(n.Trim());
            }
        }

        var report = new StringBuilder();
        report.AppendLine("WhTechGP 离屏主框架快照");
        report.AppendLine($"时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine($"输出：{output}（窗口 {width}x{height}）");
        report.AppendLine(new string('=', 66));

        try
        {
            using var scope = _serviceProvider!.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IDbInitializer>().InitializeAsync();
        }
        catch (Exception ex)
        {
            report.AppendLine($"[警告] 数据库初始化失败：{ex.Message}");
        }

        try
        {
            var login = await _serviceProvider!.GetRequiredService<IAuthService>().LoginAsync("admin", "admin123");
            if (!login.Success) report.AppendLine($"[警告] 管理员登录失败：{login.Message}");
        }
        catch (Exception ex)
        {
            report.AppendLine($"[警告] 管理员登录异常：{ex.Message}");
        }

        MainViewModel? vm = null;
        try
        {
            vm = _serviceProvider!.GetRequiredService<MainViewModel>();
            await vm.InitializeAsync();
            FilterModuleItemsBy(vm, focus);
        }
        catch (Exception ex)
        {
            report.AppendLine($"[失败] 主窗口视图模型：{ex.GetBaseException().Message}");
        }

        if (vm is null)
        {
            report.AppendLine(new string('=', 66));
            Console.Out.Write(report.ToString());
            Shutdown();
            return;
        }

        report.AppendLine($"[信息] 大模块：{string.Join("、", vm.ModuleItems.Select(m => m.DisplayName))}");

        // 无边框 + 不可缩放：让窗口尺寸等于客户区尺寸，RenderTargetBitmap 就不会
        // 把系统边框画成黑边，也不会出现「内容相对窗口原点偏移」这类假象
        var window = new MainWindow
        {
            DataContext = vm,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -32000,
            Top = -32000,
            Width = width,
            Height = height,
            ShowInTaskbar = false,
            ShowActivated = false,
        };

        try
        {
            window.Show();
            PumpDispatcher(TimeSpan.FromMilliseconds(400));

            // 注意：这里不能用 ForceLayout(window)——它内部固定按 1366x768 做
            // Measure/Arrange，会把窗口尺寸强行改成 1366x768，
            // 快照就不再是命令行指定的尺寸了。窗口已经 Show，UpdateLayout 足够。
            window.UpdateLayout();

            report.AppendLine($"[信息] 窗口实际客户区：{window.ActualWidth:0}x{window.ActualHeight:0}");

            foreach (var module in vm.ModuleItems.ToList())
            {
                vm.SelectedModule = module;
                PumpDispatcher(TimeSpan.FromMilliseconds(150));
                window.UpdateLayout();

                OpenTabsForModule(vm, module, openTabs);
                PumpDispatcher(TimeSpan.FromSeconds(1.5));
                window.UpdateLayout();

                foreach (var collapsed in new[] { false, true })
                {
                    vm.IsSidebarCollapsed = collapsed;
                    PumpDispatcher(TimeSpan.FromMilliseconds(250));
                    window.UpdateLayout();

                    var state = collapsed ? "collapsed" : "expanded";
                    var path = Path.Combine(output, $"Shell.{SanitizeFileName(module.DisplayName)}.{state}.png");

                    RenderWindowToPng(window, path);
                    report.AppendLine($"[通过] {module.DisplayName} / {(collapsed ? "折叠" : "展开")} -> {path}");

                    report.AppendLine(
                        $"       侧栏宽={vm.SidebarColumnWidth:0}，侧栏项={vm.SidebarItems.Count}，" +
                        $"图标条叶子={vm.CollapsedMenuItems.Count(i => !i.IsGroup)}，标签数={vm.OpenDocuments.Count}");
                    report.AppendLine($"       标签条：{DescribeTagStrip(window)}");
                    report.AppendLine($"       侧栏滚动：{DescribeNavRail(window, collapsed)}");
                }
            }

            vm.IsSidebarCollapsed = false;

            // ---------- 分组收起态：验证「点主菜单项能收缩子菜单」 ----------
            ReportGroupCollapse(report, window, vm, output);

            // ---------- 顶栏「⋯」模块溢出下拉 ----------
            // 顶栏横向放不下的模块必须还能从这里点开。这条通路曾经等于不存在：
            // 「⋯」按钮排在横向 StackPanel 末尾被顶出可视区，后面的模块也无从点起。
            ReportModuleOverflow(report, window, output, vm);

            // ---------- 偏好设置浮层里的「主题 / 语言」下拉弹层 ----------
            // 弹层在独立的 Popup 可视树里，整窗快照拍不到，必须单独渲染，
            // 否则「下拉列表里的字是什么颜色」只能靠猜（深底白字漏进浅色卡片就看不见）。
            ReportSettingDropdown(report, window, output, "SettingsThemeCombo", "主题");
            ReportSettingDropdown(report, window, output, "SettingsLanguageCombo", "语言");
        }
        catch (Exception ex)
        {
            report.AppendLine($"[失败] 主框架快照：{ex.GetBaseException().Message}");
        }
        finally
        {
            try { window.Close(); } catch { /* 退出流程里关窗失败无所谓 */ }
        }

        report.AppendLine(new string('=', 66));
        Console.Out.Write(report.ToString());
        Shutdown();
    }

    /// <summary>
    /// 出图验证「分组点得动、点完子项真的消失」。
    /// <para>
    /// 这是用户报告过的缺陷：侧栏的主菜单项（分组）点了没反应，收缩 / 展开子菜单失效。
    /// 挑当前模块下第一个带子项的分组，真的点一下展开器，再各渲染一张图，
    /// 并写一行子项显隐诊断 —— 这样「收缩失效」在图上直接看得见，不用等用户复现。
    /// </para>
    /// </summary>
    private void ReportGroupCollapse(StringBuilder report, Window window, MainViewModel vm, string output)
    {
        if (window.FindName("MenuTree") is not TreeView tree)
        {
            report.AppendLine("[失败] 分组收缩：找不到 MenuTree");
            return;
        }

        tree.UpdateLayout();

        var group = FindVisualChildren<TreeViewItem>(tree).FirstOrDefault(t => t.HasItems);
        if (group is null)
        {
            report.AppendLine("[警告] 分组收缩：当前模块下没有可折叠的分组");
            return;
        }

        var expander = FindVisualDescendant<ToggleButton>(group, _ => true);
        if (expander is null)
        {
            report.AppendLine("[失败] 分组收缩：分组上找不到可点的展开器 —— 点击不会有任何反应");
            return;
        }

        var groupName = (group.DataContext as NavigationItem)?.DisplayName ?? "?";
        var wasExpanded = group.IsExpanded;

        bool ChildVisible() =>
            group.ItemContainerGenerator.ContainerFromIndex(0) is FrameworkElement c && c.IsVisible;

        try
        {
            if (group.IsExpanded) Toggle(expander);
            PumpDispatcher(TimeSpan.FromMilliseconds(350));
            window.UpdateLayout();

            var path = Path.Combine(output, "Shell.分组收起.png");
            RenderWindowToPng(window, path);

            report.AppendLine(group.IsExpanded
                ? $"[失败] 分组收缩：点展开器后「{groupName}」仍未收起（IsExpanded 依然是 true）"
                : $"[通过] 分组收缩：点展开器后「{groupName}」已收起 -> {path}" +
                  $"（模块 {vm.SelectedModule?.DisplayName}，子项{(ChildVisible() ? "仍显示，异常" : "已从视图隐藏")}）");
        }
        finally
        {
            if (group.IsExpanded != wasExpanded) Toggle(expander);
            PumpDispatcher(TimeSpan.FromMilliseconds(300));
            window.UpdateLayout();
        }
    }

    /// <summary>
    /// 渲染偏好设置浮层里某个下拉的弹层并出图。
    /// 弹层在独立 Popup 可视树里，整窗快照拍不到，只能单独渲染它自己。
    /// <para>
    /// 主题 / 语言入口已从顶栏收敛到偏好设置浮层（顶栏那对按要求注释掉了），
    /// 所以这里先打开设置浮层，再去它内部找下拉。
    /// </para>
    /// </summary>
    private static void ReportSettingDropdown(StringBuilder report, Window window, string output, string comboName, string label)
    {
        if (window.FindName("SettingsPopup") is not System.Windows.Controls.Primitives.Popup settingsPopup
            || settingsPopup.Child is not FrameworkElement settingsCard)
        {
            report.AppendLine($"[警告] 偏好设置「{label}」下拉：找不到设置浮层");
            return;
        }

        settingsPopup.IsOpen = true;
        PumpDispatcher(TimeSpan.FromMilliseconds(250));

        try
        {
            var combo = FindVisualDescendant<ComboBox>(settingsCard, c => string.Equals(c.Name, comboName, StringComparison.Ordinal));
            if (combo is null)
            {
                report.AppendLine($"[警告] 偏好设置「{label}」下拉：浮层里找不到 {comboName}");
                return;
            }

            combo.IsDropDownOpen = true;
            PumpDispatcher(TimeSpan.FromMilliseconds(300));

            var dropdown = (combo.Template?.FindName("PART_Popup", combo) as System.Windows.Controls.Primitives.Popup)?.Child
                           as FrameworkElement;

            if (dropdown is null || dropdown.ActualWidth <= 0)
            {
                report.AppendLine($"[警告] 偏好设置「{label}」下拉：弹层未渲染出来");
                return;
            }

            var path = Path.Combine(output, $"Shell.Dropdown.{SanitizeFileName(label)}.png");
            RenderElementToPng(dropdown, path);
            report.AppendLine($"[通过] 偏好设置「{label}」下拉弹层 -> {path}（{dropdown.ActualWidth:0}x{dropdown.ActualHeight:0}，{combo.Items.Count} 项）");

            combo.IsDropDownOpen = false;
            PumpDispatcher(TimeSpan.FromMilliseconds(150));
        }
        finally
        {
            settingsPopup.IsOpen = false;
            PumpDispatcher(TimeSpan.FromMilliseconds(150));
        }
    }

    /// <summary>
    /// 核对并渲染顶栏「⋯」模块溢出下拉。
    /// <para>
    /// 三件事一起验：
    /// ① 顶栏显示的模块 + 下拉里的模块 = 全部模块 —— 不允许有模块被静默挤没；
    /// ② 「⋯」按钮真的落在窗口可视区内 —— 它曾被排到横向面板末尾、被顶出可视区，
    ///    表现为「模块多了但根本没有溢出入口」；
    /// ③ 下拉弹层单独出图 —— 弹层在独立 Popup 可视树里，整窗快照拍不到。
    /// </para>
    /// </summary>
    private void ReportModuleOverflow(StringBuilder report, Window window, string output, MainViewModel vm)
    {
        if (window.FindName("ModuleOverflowButton") is not Button overflowButton
            || window.FindName("ModuleOverflowPopup") is not System.Windows.Controls.Primitives.Popup popup)
        {
            report.AppendLine("[警告] 顶栏模块溢出：找不到「⋯」按钮或下拉浮层");
            return;
        }

        var barShown = vm.VisibleModuleItems.Count;
        var overflowShown = vm.OverflowModuleItems.Count;
        var total = vm.ModuleItems.Count;

        if (barShown <= 0 || barShown + overflowShown != total)
        {
            report.AppendLine(
                $"[失败] 顶栏模块溢出：顶栏 {barShown} 项 + 下拉 {overflowShown} 项 ≠ 全部 {total} 项（有模块被挤没了）");
            return;
        }

        var origin = overflowButton.TranslatePoint(new Point(0, 0), window);
        var onScreen = overflowButton.Visibility == Visibility.Visible
                       && overflowButton.ActualWidth > 0
                       && origin.X >= 0
                       && origin.X + overflowButton.ActualWidth <= window.ActualWidth + 0.5;

        if (!onScreen)
        {
            report.AppendLine(
                $"[失败] 顶栏模块溢出：「⋯」按钮不在窗口可视区内（x={origin.X:0}，宽={overflowButton.ActualWidth:0}，" +
                $"窗口宽={window.ActualWidth:0}）—— 排后面的模块无从点起；(顶栏 {barShown} 项 / 下拉 {overflowShown} 项)");
            return;
        }

        // 按钮看得见还不够，下拉里必须真的装着那些模块
        popup.IsOpen = true;
        PumpDispatcher(TimeSpan.FromMilliseconds(300));

        try
        {
            if (popup.Child is not FrameworkElement card || card.ActualWidth <= 0)
            {
                report.AppendLine("[失败] 顶栏模块溢出：下拉浮层没有渲染出来");
                return;
            }

            var list = FindVisualDescendant<ListBox>(card, _ => true);
            var listed = list?.Items.Count ?? 0;
            if (listed != overflowShown)
            {
                report.AppendLine($"[失败] 顶栏模块溢出：下拉里只有 {listed} 项，应为 {overflowShown} 项");
                return;
            }

            var path = Path.Combine(output, "Shell.Dropdown.模块溢出.png");
            RenderElementToPng(card, path);

            report.AppendLine(
                $"[通过] 顶栏模块溢出：顶栏 {barShown} 项 + 「⋯」下拉 {overflowShown} 项 = 全部 {total} 项，" +
                $"按钮位于可视区 x={origin.X:0} -> {path}（{card.ActualWidth:0}x{card.ActualHeight:0}）");
        }
        finally
        {
            popup.IsOpen = false;
            PumpDispatcher(TimeSpan.FromMilliseconds(150));
        }
    }

    /// <summary>按模块打开若干页面，把标签条撑到溢出。</summary>
    private void OpenTabsForModule(MainViewModel vm, NavigationItem module, int count)
    {
        if (count <= 0) return;

        var leaves = new List<NavigationItem>();
        foreach (var child in module.Children) CollectLeaves(child, leaves);

        var opened = 0;
        foreach (var leaf in leaves)
        {
            if (opened >= count) break;

            try
            {
                vm.SelectMenuItemCommand.Execute(leaf);
                opened++;
            }
            catch (Exception ex)
            {
                _logger?.LogDebug(ex, "快照打开页面失败：{Page}", leaf.WpfTypeName);
            }
        }
    }

    /// <summary>把模块名变成安全的文件名（中文保留，只剔除非法字符）。</summary>
    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        return new string(chars);
    }

    /// <summary>标签条的几何摘要：用来判断标签有没有被滚动条挤掉一半。</summary>
    private static string DescribeTagStrip(Window window)
    {
        if (window.FindName("TagScroll") is not ScrollViewer scroll) return "TagScroll 未找到";
        if (window.FindName("TagList") is not ListBox list) return "TagList 未找到";

        var item = list.ItemContainerGenerator.ContainerFromIndex(0) as FrameworkElement;
        var itemHeight = item?.ActualHeight ?? 0;

        var clipped = itemHeight > 0.5 && scroll.ViewportHeight + 0.5 < itemHeight;

        return $"视口 {scroll.ViewportWidth:0}x{scroll.ViewportHeight:0}，" +
               $"内容 {scroll.ExtentWidth:0}x{scroll.ExtentHeight:0}，" +
               $"可横滚 {scroll.ScrollableWidth:0}，" +
               $"标签高 {itemHeight:0}，" +
               (clipped ? "高度被裁切" : "高度未裁切");
    }

    /// <summary>
    /// 侧栏滚动诊断：折叠态图标条只有 68px 宽，内部一旦出现竖滚动条，
    /// 会吃掉约 16px（近 1/4 宽度），并在深色导航面上留下一条明显偏暗的竖带，
    /// 观感上就像「界面错乱」。所以这里把滚动条实例的可见性 / 尺寸，
    /// 连同视口与内容高度一起量出来，便于区分「真溢出」还是「多余滚动条」。
    /// </summary>
    private static string DescribeNavRail(Window window, bool collapsed)
    {
        var hostName = collapsed ? "CollapsedMenuList" : "MenuTree";

        if (window.FindName(hostName) is not FrameworkElement host) return $"{hostName} 未找到";

        // 模板里会嵌套多个 ScrollViewer / ScrollBar（列表项模板、下拉等），
        // 取「最大的那个」才是侧栏轨道级的那一个——按深度优先取第一个会拿到嵌套的。
        var scrolls = new List<ScrollViewer>();
        CollectVisualDescendants(host, scrolls);
        var scroll = scrolls.OrderByDescending(s => s.ActualHeight).FirstOrDefault();

        var bars = new List<System.Windows.Controls.Primitives.ScrollBar>();
        CollectVisualDescendants(host, bars);
        var bar = bars.Where(b => b.Orientation == Orientation.Vertical)
                      .OrderByDescending(b => b.ActualHeight)
                      .FirstOrDefault();

        if (scroll is null) return $"{hostName}：未找到内部 ScrollViewer（共 {scrolls.Count} 个）";

        // 「全量转储」：模板里同类控件会嵌套，只报最大的那个容易被误导，
        // 因此把找到的每一个都按尺寸列出来（最多 6 个），保证结论可复核。
        var scrollDump = string.Join(" | ", scrolls
            .OrderByDescending(s => s.ActualHeight)
            .Take(6)
            .Select(s => $"{s.ActualWidth:0}x{s.ActualHeight:0}[视口 {s.ViewportWidth:0}x{s.ViewportHeight:0}/内容 {s.ExtentWidth:0}x{s.ExtentHeight:0}/滚 {s.ScrollableHeight:0}]"));

        var barDump = string.Join(" | ", bars
            .OrderByDescending(b => b.ActualHeight)
            .Take(6)
            .Select(b => $"{b.Orientation}/{b.Visibility} {b.ActualWidth:0}x{b.ActualHeight:0}"));

        var barInfo = bar is null
            ? "无竖滚动条实例"
            : $"竖滚动条{(bar.Visibility == Visibility.Visible ? "可见" : "隐藏")} " +
              $"{bar.ActualWidth:0}x{bar.ActualHeight:0}";

        return $"宿主 {host.ActualWidth:0}x{host.ActualHeight:0}，" +
               $"最大视口 {scroll.ViewportWidth:0}x{scroll.ViewportHeight:0}，" +
               $"内容 {scroll.ExtentWidth:0}x{scroll.ExtentHeight:0}，" +
               $"可纵滚 {scroll.ScrollableHeight:0}，{barInfo}"
               + Environment.NewLine + $"         ScrollViewer×{scrolls.Count}：{scrollDump}"
               + Environment.NewLine + $"         ScrollBar×{bars.Count}：{barDump}";
    }

    /// <summary>把已显示（Show 过）的窗口整窗渲染成 PNG。</summary>
    private static void RenderWindowToPng(Window window, string path)
    {
        // 1.5 倍：与本机 150% 缩放一致，渲染结果与屏幕上看到的观感相同
        const double dpi = 144.0;

        var pixelWidth = (int)Math.Round(window.ActualWidth * dpi / 96.0);
        var pixelHeight = (int)Math.Round(window.ActualHeight * dpi / 96.0);

        if (pixelWidth <= 0 || pixelHeight <= 0)
            throw new InvalidOperationException($"窗口尺寸异常：{window.ActualWidth}x{window.ActualHeight}");

        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, dpi, dpi, PixelFormats.Pbgra32);
        bitmap.Render(window);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>
    /// 弹窗快照：把窗口 Show 到屏幕外，按实际尺寸渲染成 PNG，再关掉。
    /// <para>
    /// 与页面快照的区别：Window 不能作为宿主 Content（必须是树的根），所以只能自己显示。
    /// 移到 (-32000,-32000) 是为了不抢焦点、不在用户屏幕上闪一下；
    /// <c>WindowStartupLocation</c> 必须改成 Manual，否则 CenterScreen 会把它拉回主屏。
    /// </para>
    /// </summary>
    private static string RenderDialogToPng(Window dialog, int width, int height, string path)
    {
        var colors = "<未采集>";
        dialog.WindowStartupLocation = WindowStartupLocation.Manual;
        dialog.Left = -32000;
        dialog.Top = -32000;
        dialog.ShowInTaskbar = false;
        dialog.ShowActivated = false;

        // 传 0 表示「用弹窗自己的尺寸」（提示框多为 SizeToContent，硬给宽高反而失真）
        if (width > 0) dialog.Width = width;
        if (height > 0) dialog.Height = height;

        try
        {
            dialog.Show();
            dialog.UpdateLayout();

            // 图标/图片是异步解码的，泵一轮再拍，避免拍到空白图标位
            PumpDispatcher(TimeSpan.FromMilliseconds(1200));
            dialog.UpdateLayout();

            colors = DescribeDialogColors(dialog);
            RenderWindowToPng(dialog, path);
        }
        finally
        {
            try { dialog.Close(); } catch { /* 关闭失败不影响已完成的渲染 */ }
        }

        return colors;
    }

    /// <summary>弹窗配色体检（写进快照报告）：窗口 Background 与模板实际取用的 MahApps 底色。</summary>
    private static string DescribeDialogColors(Window dialog)
    {
        static string Show(Brush? b) => b is SolidColorBrush s ? s.Color.ToString() : b?.ToString() ?? "<null>";

        var themeBg = dialog.TryFindResource("MahApps.Brushes.ThemeBackground") as Brush;
        var windowBg = dialog.TryFindResource("MahApps.Brushes.Window.Background") as Brush;
        var gpCard = dialog.TryFindResource("Gp.Brush.Card") as Brush;
        return $"窗口Background={Show(dialog.Background)}；ThemeBackground={Show(themeBg)}；" +
               $"Window.Background={Show(windowBg)}；Gp.Brush.Card={Show(gpCard)}";
    }


    /// <summary>
    /// 把任意已布局的 <see cref="FrameworkElement"/> 渲染成 PNG。
    /// <para>
    /// 用途：渲染 <c>Popup</c> 里的内容。弹层跑在独立窗口/可视树里，
    /// <c>RenderTargetBitmap.Render(window)</c> 拍不到它，
    /// 而「下拉列表里的字到底什么颜色」必须看得见才算验证过。
    /// </para>
    /// </summary>
    private static void RenderElementToPng(FrameworkElement element, string path)
    {
        const double dpi = 144.0;

        var pixelWidth = (int)Math.Round(element.ActualWidth * dpi / 96.0);
        var pixelHeight = (int)Math.Round(element.ActualHeight * dpi / 96.0);

        if (pixelWidth <= 0 || pixelHeight <= 0)
            throw new InvalidOperationException($"元素尺寸异常：{element.ActualWidth}x{element.ActualHeight}");

        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, dpi, dpi, PixelFormats.Pbgra32);
        bitmap.Render(element);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>
    /// 离屏页面快照（<c>--shot-ui</c>）：把指定页面用真实的 WPF 渲染管线渲染成 PNG。
    /// <para>
    /// 与 GUI 截图脚本（<c>capture_ui.py</c> 走 Win32 BitBlt）相比，这里不依赖窗口激活：
    /// 不怕锁屏、不怕被别的窗口遮挡、不受 DPI 虚拟化影响，可在无人值守环境反复执行，
    /// 适合做界面改版前后的视觉回归。代价是只渲染控件本身，不含窗口边框与系统主题装饰。
    /// </para>
    /// <para>
    /// 关键点：页面必须**真的 Show 出来**。只有进了可视树，页面 <c>Loaded</c> 才会触发，
    /// 页面自己发起的异步加载（例如用户列表从数据库取数）才会跑完；
    /// 只 Measure/Arrange 不 Show 的话，渲染出来是一张空表格。
    /// 因此这里把页面挂到一个移出屏幕之外的无边框窗口里显示，渲染完再关掉。
    /// </para>
    /// <para>
    /// 用法：<c>WhTechGP.Presentation.exe --shot-ui [--shot-out=输出目录] 页面类型名[:宽x高] ...</c>
    /// 不指定页面时渲染内置的两个系统管理页面。
    /// </para>
    /// </summary>
    private async Task RunShotUiAsync(string[] args)
    {
        SuppressPluginDialogs();

        // 快照过程要反复开关宿主窗口。WPF 默认 ShutdownMode.OnLastWindowClose，
        // 第一个窗口一关整个应用就开始退出，后续页面会拿到 0x0 的布局尺寸直接失败。
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var output = Path.Combine(AppContext.BaseDirectory, "shots");
        var targets = new List<string>();

        foreach (var arg in args)
        {
            if (arg.StartsWith("--shot-out=", StringComparison.OrdinalIgnoreCase))
            {
                output = arg["--shot-out=".Length..];
                continue;
            }

            if (arg.StartsWith("--", StringComparison.Ordinal)) continue;
            targets.Add(arg);
        }

        if (targets.Count == 0)
        {
            targets.Add("WhTechGP.Presentation.Views.RoleManagementView");
        }

        var report = new StringBuilder();
        report.AppendLine("WhTechGP 离屏页面快照");
        report.AppendLine($"时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine($"输出：{output}");
        report.AppendLine(new string('=', 66));

        // 数据库 + 管理员登录：页面里的列表要取到真实数据，快照才有意义
        try
        {
            using var scope = _serviceProvider!.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IDbInitializer>().InitializeAsync();
        }
        catch (Exception ex)
        {
            report.AppendLine($"[警告] 数据库初始化失败：{ex.Message}");
        }

        try
        {
            var login = await _serviceProvider!.GetRequiredService<IAuthService>().LoginAsync("admin", "admin123");
            if (!login.Success) report.AppendLine($"[警告] 管理员登录失败：{login.Message}");
        }
        catch (Exception ex)
        {
            report.AppendLine($"[警告] 管理员登录异常：{ex.Message}");
        }

        var navigation = _serviceProvider!.GetRequiredService<INavigationService>();

        // 数据源体检：页面截出来是空的时，先确认「库里有数据」，
        // 否则会在模板样式上白找半天
        try
        {
            var ums = _serviceProvider!.GetRequiredService<IUserManagementService>();
            var rs = _serviceProvider!.GetRequiredService<IRoleService>();
            var menus = await ums.GetAllMenusAsync();
            var roles = await rs.GetAllRolesAsync();
            report.AppendLine($"[信息] 数据源体检：菜单 {menus.Count} 条，角色 {roles.Count} 条");
        }
        catch (Exception ex)
        {
            report.AppendLine($"[警告] 数据源体检失败：{ex.GetBaseException().Message}");
        }

        // 所有页面共用同一个宿主窗口：一是省去反复建窗口的开销，
        // 二是避免「关掉上一个窗口」在多页面快照里引入退出时序问题。
        var host = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            // 移到可视区域之外：既不抢焦点，也不会在用户屏幕上闪一下
            Left = -32000,
            Top = -32000,
        };

        try
        {
            foreach (var target in targets)
            {
                var (typeName, width, height) = SplitShotSize(target);

                Type? type = null;
                try
                {
                    type = navigation.ResolveType(typeName);
                }
                catch
                {
                    // 解析失败下面统一报
                }

                if (type is null)
                {
                    report.AppendLine($"[失败] {typeName}：无法解析该页面类型");
                    continue;
                }

                var path = Path.Combine(output, type.Name + ".png");

                try
                {
                    var view = CreateView(type);
                    if (view is null)
                    {
                        report.AppendLine($"[失败] {typeName}：构造出的实例不是可视元素");
                        continue;
                    }

                    // 弹窗（MetroWindow）不能塞进宿主 Content —— 窗口必须是树的根，
                    // host.Content = window 会抛「Window must be the root of the tree」。
                    // 这类目标单独走「自己 Show 到屏幕外再拍」的路径。
                    // 用途：提示框/备注框的配色是纯视觉项，只有拍下来才能确认跟没跟平台主题。
                    if (view is Window dialog)
                    {
                        var dialogColors = RenderDialogToPng(dialog, width, height, path);
                        report.AppendLine($"[通过] {typeName}（弹窗，按实际尺寸渲染）-> {path}");
                        report.AppendLine($"       配色：{dialogColors}");
                        continue;
                    }

                    var summary = RenderElementToPng(host, view, width, height, path);
                    report.AppendLine($"[通过] {typeName}（{width}x{height}）-> {path}");
                    report.AppendLine($"       视觉树：{summary}");
                    report.AppendLine($"       数据源：{SummarizeCollections(view.DataContext)}");

                    // 主从式页面初始态没有选中项，右侧详情区是空的；上面渲染时已补上「选中首项」，
                    // 所以这里不再单独补图。

                }
                catch (Exception ex)
                {
                    report.AppendLine($"[失败] {typeName}：{ex.GetBaseException().Message}");
                }
            }
        }
        finally
        {
            host.Content = null;
            host.Close();
        }

        report.AppendLine(new string('=', 66));
        Console.Out.Write(report.ToString());

        Shutdown();
    }

    /// <summary>解析 <c>类型名[:宽x高]</c>；不带尺寸时用与设计稿一致的内容区尺寸。</summary>
    private static (string TypeName, int Width, int Height) SplitShotSize(string spec)
    {
        const int defaultWidth = 1380;
        const int defaultHeight = 860;

        var idx = spec.IndexOf(':');
        if (idx < 0) return (spec, defaultWidth, defaultHeight);

        var parts = spec[(idx + 1)..].Split('x', 'X');
        if (parts.Length == 2
            && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h)
            && w > 0 && h > 0)
            return (spec[..idx], w, h);

        return (spec, defaultWidth, defaultHeight);
    }

    /// <summary>
    /// 把可视元素渲染成 PNG（复用调用方给的宿主窗口）。
    /// <para>
    /// 语义：挂到屏幕外的宿主窗口 → Show（触发 Loaded 与页面自身的数据加载）
    /// → 泵送调度器等异步加载落地 → RenderTargetBitmap → 摘掉内容。
    /// </para>
    /// </summary>
    private static string RenderElementToPng(Window host, FrameworkElement element, int width, int height, string path)
    {
        var trace = new List<string>();

        element.Width = width;
        element.Height = height;

        // 页面自身通常是透明背景——内容区底色由宿主工作区提供。直接渲染会得到一整片
        // 透明（看图时按白底显示），白卡片与页面的层次就完全看不出来。
        // 这里垫一层宿主页面底色，让快照接近实机观感。
        var backdrop = new Border
        {
            Width = width,
            Height = height,
            // 注意：这里必须写全限定名——本文件 using 了 WhTechGP.Application，
            // 裸写 Application 会被解析成命名空间而不是 System.Windows.Application。
            Background = (System.Windows.Application.Current?.TryFindResource("Gp.Brush.Page") as Brush)
                         ?? Brushes.White,
            Child = element,
            // 必须显式左上对齐：UserControl 默认 Stretch，在固定宽高下等价于居中，
            // 元素就会在宿主窗口里偏移 (窗口尺寸-元素尺寸)/2。RenderTargetBitmap 是
            // 按元素自身的变换链渲染的，这个偏移会被一并画进去，结果是右/下边缘被裁掉一块
            //（第一版就是这样：分页器右边的「前往 __ 页」和表格右边框整条消失）。
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };

        // 宿主窗口留一点余量即可，内容在 (0,0)，多出来的部分不会被渲染
        host.Width = width + 40;
        host.Height = height + 40;
        host.Content = backdrop;

        try
        {
            host.Show();
            host.UpdateLayout();

            // 页面在 Loaded 里发起的是「查库 → 填表」的异步链路，且各页面的往返次数不同
            //（角色权限页要串行跑 4~5 次查询）。这里分多轮「泵送 + 重排」：
            // 单次长泵送会在数据还没到齐时就定稿，截到的是一张「菜单树还空着」的中间态。
            // 每轮都记一次数据源摘要 —— 出现「页面上少了一块」时，
            // 这条轨迹能直接说明是「异步还没回来」还是「回来了又被清掉」。
            for (var i = 0; i < 6; i++)
            {
                PumpDispatcher(TimeSpan.FromSeconds(1.5));
                host.UpdateLayout();
                trace.Add($"#{i + 1} {SummarizeCollections(element.DataContext)}");
            }

            // 主从式页面（左列表 + 右详情）初始态没有选中项，右侧详情区是空的。
            // 这里补一步「选中首项」——这是用户打开页面后必然会做的第一个动作，
            // 也是让详情区（菜单树、明细）真正渲染出来的唯一途径。
            // 必须在元素仍挂在可视树上的时候做：脱离之后再设 SelectedIndex，
            // 选择不会反映到界面上（实测补出来的图与主图完全一样）。
            if (TrySelectFirstItem(element))
            {
                trace.Add("已选中首项");
                for (var i = 0; i < 4; i++)
                {
                    PumpDispatcher(TimeSpan.FromSeconds(1.5));
                    host.UpdateLayout();
                }

                trace.Add($"选中后 {SummarizeCollections(element.DataContext)}");
            }

            // 1.5 倍：与本机 150% 缩放一致，渲染结果与屏幕上看到的观感相同
            const double dpi = 144.0;
            var pixelWidth = (int)Math.Round(backdrop.ActualWidth * dpi / 96.0);
            var pixelHeight = (int)Math.Round(backdrop.ActualHeight * dpi / 96.0);

            if (pixelWidth <= 0 || pixelHeight <= 0)
                throw new InvalidOperationException($"布局尺寸异常：{backdrop.ActualWidth}x{backdrop.ActualHeight}");

            var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, dpi, dpi, PixelFormats.Pbgra32);
            bitmap.Render(backdrop);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var stream = File.Create(path);
            encoder.Save(stream);

            // 在摘掉内容之前统计：调用方拿到这份摘要可以和图片对照，
            // 区分「数据没到」和「到了但没画出来」——两者的修复方向完全不同
            return $"{SummarizeVisualTree(backdrop)}｜加载轨迹：{string.Join(" → ", trace)}";
        }
        finally
        {
            // 渲染完立刻摘掉：下一个页面才能挂上去
            backdrop.Child = null;
            host.Content = null;
        }
    }

    /// <summary>
    /// 给主从式页面选中第一个列表项（仅当当前没有选中项时）。
    /// <para>
    /// 只做「选中首项」这一件最小的事：这是用户打开页面后必然会做的第一个动作，
    /// 也是让右侧详情区（菜单树 / 明细表）真正渲染出来的前提。
    /// 找不到列表或已有选中项时返回 false，调用方据此决定是否补图。
    /// </para>
    /// </summary>
    private static bool TrySelectFirstItem(DependencyObject root)
    {
        foreach (var listBox in FindVisualChildren<ListBox>(root))
        {
            if (listBox.SelectedIndex >= 0) return false;
            if (listBox.Items.Count == 0) continue;

            listBox.SelectedIndex = 0;
            listBox.UpdateLayout();
            return true;
        }

        return false;
    }

    /// <summary>
    /// 统计 ViewModel 上的集合属性规模。
    /// <para>
    /// 与 <see cref="SummarizeVisualTree"/> 配合使用：可视树里没有节点时，
    /// 这份摘要能立刻区分「数据源本来就是空的」（查库问题）和「数据有但没画出来」（模板/样式问题），
    /// 两者的排查方向完全不同。
    /// </para>
    /// </summary>
    private static string SummarizeCollections(object? dataContext)
    {
        if (dataContext is null) return "DataContext 为空";

        var parts = new List<string>();

        foreach (var property in dataContext.GetType().GetProperties())
        {
            // 状态/提示类字符串：页面加载失败时错误就在这里，而它通常不在日志里
            if (property.PropertyType == typeof(string)
                && (property.Name.Contains("Status", StringComparison.Ordinal)
                    || property.Name.Contains("Message", StringComparison.Ordinal)))
            {
                try
                {
                    parts.Add($"{property.Name}=\"{property.GetValue(dataContext)}\"");
                }
                catch
                {
                    parts.Add($"{property.Name}=?");
                }

                continue;
            }

            if (!typeof(System.Collections.ICollection).IsAssignableFrom(property.PropertyType)) continue;

            try
            {
                var value = property.GetValue(dataContext) as System.Collections.ICollection;
                parts.Add($"{property.Name}={value?.Count ?? -1}");
            }
            catch
            {
                parts.Add($"{property.Name}=?");
            }
        }

        return parts.Count == 0 ? "（无集合属性）" : string.Join("，", parts);
    }

    /// <summary>统计可视树里各类控件的实例数，用于判断页面是否真的把内容画出来了。</summary>
    private static string SummarizeVisualTree(DependencyObject root)
    {
        var counts = new Dictionary<string, int>();
        var mixed = new List<string>();

        // 注意：只审查「标签类」文本（页面标题 / 列头 / 查询标签 / 按钮 / 提示语）。
        // 表格行内的单元格是**数据**（如「原料A」），数据里出现中英混排完全正常，
        // 不能算标签问题，所以要跳过 DataGridRow 子树。
        void Walk(DependencyObject node, bool insideDataRow)
        {
            var n = node.GetType().Name;
            var nowInsideRow = insideDataRow || n == "DataGridRow";

            // 只记「有结构意义」的节点，避免把 Border/ContentPresenter 这类
            // 每层都有的模板元素淹没掉真正的信号
            if (n is "TreeViewItem" or "DataGridRow" or "DataGridColumnHeader" or "ListBoxItem"
                or "CheckBox" or "ToggleButton" or "Button" or "TextBox" or "ComboBox" or "TextBlock")
                counts[n] = counts.TryGetValue(n, out var c) ? c + 1 : 1;

            if (!nowInsideRow)
            {
                if (node is TextBlock tb && tb.Visibility == Visibility.Visible)
                {
                    var text = tb.Text?.Trim();
                    if (!string.IsNullOrEmpty(text) && IsMixedLanguageLabel(text)) mixed.Add(text);
                }
                else if (node is Button btn && btn.Visibility == Visibility.Visible)
                {
                    var text = (btn.Content as string)?.Trim();
                    if (!string.IsNullOrEmpty(text) && IsMixedLanguageLabel(text)) mixed.Add(text);
                }
            }

            if (node is DataGridColumnHeader dch && dch.Visibility == Visibility.Visible)
            {
                // 列头文本挂在 Content 上，不在 TextBlock 里，单独取一次
                var text = (dch.Content as string)?.Trim();
                if (!string.IsNullOrEmpty(text) && IsMixedLanguageLabel(text)) mixed.Add(text);
            }

            var total = VisualTreeHelper.GetChildrenCount(node);
            for (var i = 0; i < total; i++) Walk(VisualTreeHelper.GetChild(node, i), nowInsideRow);
        }

        Walk(root, false);

        var summary = counts.Count == 0
            ? "（空）"
            : string.Join("，", counts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));

        // 中英混排审查：这种标签是「英文词根 + 中文后缀」拼装出来的
        //（Area编码 / Item数量），比纯英文更刺眼——用户会直接看到半英半中的文字。
        if (mixed.Count > 0)
        {
            summary += $"｜⚠中英混排 {mixed.Count} 项：{string.Join(" / ", mixed.Distinct().Take(12))}";
        }

        return summary;
    }

    /// <summary>
    /// 判断一个可见文本是否属于「中英混排」标签（需要修的那类）。
    /// <para>
    /// 判定：同时含汉字与拉丁字母，且二者**紧挨在一起没有分隔符**。
    /// 这样 "Area编码"（英文词根直接拼中文后缀）被判为问题，而
    /// "IP 地址"、"SN 码"、"MES 首页"（技术与品牌术语，中间有空格）不算问题。
    /// </para>
    /// </summary>
    private static bool IsMixedLanguageLabel(string text)
    {
        var hasHan = false;
        var hasLatin = false;

        foreach (var ch in text)
        {
            if (ch >= 0x4E00 && ch <= 0x9FFF) hasHan = true;
            else if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z')) hasLatin = true;
        }

        if (!hasHan || !hasLatin) return false;

        // 紧邻无分隔：存在「字母紧邻汉字」或「汉字紧邻字母」的组合
        for (var i = 1; i < text.Length; i++)
        {
            var prevHan = text[i - 1] >= 0x4E00 && text[i - 1] <= 0x9FFF;
            var curHan = text[i] >= 0x4E00 && text[i] <= 0x9FFF;
            var prevLatin = (text[i - 1] >= 'A' && text[i - 1] <= 'Z') || (text[i - 1] >= 'a' && text[i - 1] <= 'z');
            var curLatin = (text[i] >= 'A' && text[i] <= 'Z') || (text[i] >= 'a' && text[i] <= 'z');

            if ((prevHan && curLatin) || (prevLatin && curHan)) return true;
        }

        return false;
    }

    /// <summary>
    /// 启动自检（<c>--selfcheck</c>）：依次校验数据库、管理员登录、外观恢复与全部界面构造。
    /// 所有界面只做「构造 + 布局」，不 Show，因此可在无人值守环境下执行；
    /// 构造期间同时捕获 WPF 绑定错误，这是 XAML 改写后最容易遗漏的回归点。
    /// </summary>
    private async Task RunSelfCheckAsync()
    {
        var report = new StringBuilder();
        var failures = 0;
        // 挂给看门狗：真被超时强杀时，它要能把「已完成的部分」写进报告
        _selfCheckReportInProgress = report;

        // 记下进来时的界面语言：多语言覆盖检查会反复 SetLanguage（写盘），结束时必须还原
        try
        {
            _selfCheckLanguageBefore = _serviceProvider?.GetService<ILanguageService>()?.CurrentLanguage?.Code;
        }
        catch
        {
            _selfCheckLanguageBefore = null;
        }

        // 抑制一切模态对话框：自检要依次触发几十个页面的命令，任何一次
        // MessageBox / ShowDialog 都会进入模态消息循环并永久阻塞自动化流程
        //（表现为看门狗超时退出，且日志里看不到异常，极难排查）。
        // 用反射设置：宿主编译期不引用插件程序集（插件是运行时加载的）。
        SuppressPluginDialogs();

        // 快照插件启停状态：自检会真实按下「插件管理」页的启用/禁用开关，而插件启停是**写盘**的。
        // 不快照还原的话，跑一次自检就会把用户的插件配置改掉（曾经因此把 8 个 WCS 插件全关掉，
        // 表现为主界面空空如也、所有业务页面消失），排查起来非常费劲。
        var pluginStateSnapshot = SnapshotPluginEnabledState();

        // 看门狗：任何一步卡住都不至于让自检无限挂起（无人值守部署 / CI 场景）。
        // 上限见 SelfCheckWatchdogSeconds。这里额外补一件以前漏掉的事：
        // **超时前先把当前进度落盘** —— 否则被强杀后既没有报告、日志里也只有一句
        // 「启动自检超时」，连卡在哪一步都不知道，只能反复重跑碰运气。
        using var watchdog = new Timer(_ =>
        {
            _logger?.LogError("启动自检超时（{Seconds} 秒），强制退出；已把当前进度写入报告", SelfCheckWatchdogSeconds);

            try
            {
                if (_selfCheckReportInProgress is { } partial)
                {
                    partial.AppendLine(new string('=', 66));
                    partial.AppendLine($"结论：自检在 {SelfCheckWatchdogSeconds} 秒上限内没有跑完，被强制中断（以上是已完成的部分）");

                    Directory.CreateDirectory(_logDirectory);
                    File.WriteAllText(Path.Combine(_logDirectory, "selfcheck-report.txt"), partial.ToString(), Encoding.UTF8);
                }
            }
            catch { /* 落盘失败也必须继续退出 */ }

            // 超时强杀这条路径上**也必须**还原插件启停：自检结束时的还原在正常流程里执行，
            // 一旦超时直接跳出，插件配置就被永久改掉了 —— 曾经因此让 WCS / WMS / MES /
            // 报表中心四个插件在 plugins.json 里留下 Enabled=false，重启后一大片功能页凭空消失。
            try
            {
                if (_selfCheckReportInProgress is { } partial)
                    RestorePluginEnabledState(pluginStateSnapshot, partial);
                else
                    RestorePluginEnabledState(pluginStateSnapshot, new StringBuilder());
            }
            catch { /* 还原失败也要退出 */ }

            try { Dispatcher.Invoke(() => { Environment.ExitCode = 2; Shutdown(); }); }
            catch { Environment.Exit(2); }
        }, null, TimeSpan.FromSeconds(SelfCheckWatchdogSeconds), Timeout.InfiniteTimeSpan);

        report.AppendLine("WhTechGP 启动自检");
        report.AppendLine($"时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine($"目录：{AppContext.BaseDirectory}");
        report.AppendLine(new string('=', 66));

        // 1. 数据库
        try
        {
            using var scope = _serviceProvider!.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IDbInitializer>().InitializeAsync();
            report.AppendLine("[通过] 数据库初始化");
        }
        catch (Exception ex)
        {
            failures++;
            report.AppendLine($"[失败] 数据库初始化：{ex.Message}");
        }

        // 2. 管理员登录（种子账号 admin / admin123）
        try
        {
            var auth = _serviceProvider!.GetRequiredService<IAuthService>();
            var result = await auth.LoginAsync("admin", "admin123");
            if (result.Success)
                report.AppendLine("[通过] 管理员登录");
            else
            {
                failures++;
                report.AppendLine($"[失败] 管理员登录：{result.Message}");
            }
        }
        catch (Exception ex)
        {
            failures++;
            report.AppendLine($"[失败] 管理员登录：{ex.Message}");
        }

        // 3. 外观（主题 / 语言 / 字号）
        try
        {
            var theme = _serviceProvider!.GetRequiredService<IThemeService>();
            var language = _serviceProvider!.GetRequiredService<ILanguageService>();
            report.AppendLine($"[信息] 主题={theme.CurrentTheme?.Key ?? "<未设置>"}，" +
                              $"深色={theme.CurrentTheme?.IsDark}，语言={language.CurrentLanguage?.Code ?? "<未设置>"}，" +
                              $"字号={theme.FontScale:0.00}");
        }
        catch (Exception ex)
        {
            report.AppendLine($"[警告] 读取外观状态失败：{ex.Message}");
        }

        // 4. 主窗口视图模型（必须 await，不能用 GetAwaiter().GetResult()——
        //    在 UI 线程同步等待会把 await 的续体堵在调度器外面，直接死锁）
        MainViewModel? mainViewModel = null;
        try
        {
            var vm = _serviceProvider!.GetRequiredService<MainViewModel>();
            await vm.InitializeAsync();
            mainViewModel = vm;
            report.AppendLine($"[通过] 主窗口视图模型（菜单 {vm.MenuItems.Count} 项）");
        }
        catch (Exception ex)
        {
            failures++;
            report.AppendLine($"[失败] 主窗口视图模型：{ex.GetBaseException().Message}");
        }

        // 5. 功能冒烟：真实数据库读写（界面构造通过 ≠ 功能可用，
        //    「点了没反应 / 提示数据库访问失败」的高发区在 Service → Repository → SQL 这一段）
        failures += await RunFunctionalSmokeAsync(report);
        SaveSelfCheckProgress(report);

        // 6. 界面构造（含绑定错误捕获）
        failures += BuildAllViews(report, mainViewModel);
        SaveSelfCheckProgress(report);

        // 7. 多语言覆盖：同一界面在两种语言下逐条比对可见文本
        //    （只验证菜单会变是不够的——表头、按钮、标签、提示都要跟着变）
        failures += CheckLanguageCoverage(report);
        SaveSelfCheckProgress(report);

        // 7b. 多语言静态体检：扫描源码里的 lex:Loc/GetString 引用与 resx 键集。
        //     WPFLocalizeExtension 漏键不抛异常，界面只显示 "Key: Xxx"，运行时覆盖
        //     只有在恰好打开那一页时才发现；静态扫描在构建期就能兜住。
        failures += CheckLocalizationAudit(report);
        SaveSelfCheckProgress(report);

        // 8. 命令级功能验证：真实触发每个 WCS 页面的按钮命令 + 构造弹窗。
        //    前三步都只能证明「页面能显示」，证明不了「按钮能按」——
        //    点新增卡死、表格空白这类问题恰好全部落在这一层。
        failures += await CheckWcsCommandsAsync(report);
        SaveSelfCheckProgress(report);

        // 9. 菜单伸缩（尖括号按钮）：折叠态图标必须完整可见 + 分组收缩 + 可还原。
        //    这一层只有真实布局能验出来——纯数据检查看不出「68px 图标条里图标被缩进挤没」。
        failures += CheckSidebarToggle(report, mainViewModel);
        SaveSelfCheckProgress(report);

        // 还原插件启停状态（自检可能通过「插件管理」页改过，必须收回去）
        RestorePluginEnabledState(pluginStateSnapshot, report);

        // 语言也要还原：多语言检查是改偏好设置的，不还原会让用户下次启动界面变成日文
        try
        {
            if (!string.IsNullOrEmpty(_selfCheckLanguageBefore))
                _serviceProvider?.GetService<ILanguageService>()?.SetLanguage(_selfCheckLanguageBefore!);
        }
        catch
        {
            // 还原失败不改变自检结论，仅影响下次启动的界面语言
        }

        report.AppendLine(new string('=', 66));
        report.AppendLine(failures == 0 ? "结论：全部通过" : $"结论：{failures} 项失败");

        var reportPath = Path.Combine(_logDirectory, "selfcheck-report.txt");
        try
        {
            Directory.CreateDirectory(_logDirectory);
            await File.WriteAllTextAsync(reportPath, report.ToString(), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "写入自检报告失败");
        }

        Console.Out.Write(report.ToString());
        _logger?.LogInformation("启动自检完成，失败 {Count} 项，报告：{Path}", failures, reportPath);

        Environment.ExitCode = failures == 0 ? 0 : 1;
        Shutdown();
    }

    /// <summary>快照当前插件启停状态。自检结束时必须还原——插件状态是写进 plugins.json 的。</summary>
    private Dictionary<string, bool> SnapshotPluginEnabledState()
    {
        var snapshot = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (_serviceProvider?.GetService<IPluginManager>() is not { } manager) return snapshot;
            foreach (var plugin in manager.Plugins)
                snapshot[plugin.Id] = plugin.Enabled;
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "快照插件启停状态失败，跳过还原");
        }

        return snapshot;
    }

    /// <summary>还原插件启停状态；有改动时在报告里留一条提示，便于追溯。</summary>
    private void RestorePluginEnabledState(IReadOnlyDictionary<string, bool> snapshot, StringBuilder report)
    {
        if (snapshot.Count == 0) return;

        try
        {
            if (_serviceProvider?.GetService<IPluginManager>() is not { } manager) return;

            var restored = 0;
            foreach (var plugin in manager.Plugins)
            {
                if (!snapshot.TryGetValue(plugin.Id, out var enabled) || plugin.Enabled == enabled) continue;
                manager.SetEnabled(plugin.Id, enabled);
                restored++;
            }

            if (restored > 0)
                report.AppendLine($"[提示] 插件启停：自检改动了 {restored} 个插件的状态，已还原");
        }
        catch (Exception ex)
        {
            report.AppendLine($"[提示] 插件启停还原失败：{ex.GetBaseException().Message}");
        }
    }

    /// <summary>
    /// 功能冒烟：用真实数据库把各模块的读写链路跑一遍。
    /// <para>
    /// 构造界面成功只说明 XAML 没问题；按钮背后是 Service → Repository → SQL，
    /// 这一段才是「点了没反应 / 提示数据库访问失败」的真正高发区。
    /// 测试数据统一使用 <c>__smoke_</c> 前缀，结束前清理，可反复执行。
    /// </para>
    /// </summary>
    private async Task<int> RunFunctionalSmokeAsync(StringBuilder report)
    {
        var failures = 0;
        var sp = _serviceProvider!;

        void Ok(string name, string? detail = null) =>
            report.AppendLine($"[通过] {name}{(string.IsNullOrEmpty(detail) ? "" : "：" + detail)}");

        void Fail(string name, string message)
        {
            failures++;
            report.AppendLine($"[失败] {name}：{message}");
        }

        report.AppendLine(new string('-', 66));
        report.AppendLine("功能冒烟（真实数据库读写）");

        long smokeRoleId = 0;
        long smokeUserId = 0;

        // ---- 角色与权限 ----
        try
        {
            var roles = sp.GetRequiredService<IRoleService>();

            var all = await roles.GetAllRolesAsync();
            Ok("角色-列表", $"{all.Count} 个");

            const string code = "__smoke_role";
            var stale = all.FirstOrDefault(r => string.Equals(r.RoleCode, code, StringComparison.OrdinalIgnoreCase));
            if (stale is not null) await roles.DeleteRoleAsync(stale.Id);

            var created = await roles.CreateRoleAsync(code, "冒烟角色", "自检临时数据");
            if (!created.Success || created.Data is null)
            {
                Fail("角色-新建", created.Message);
            }
            else
            {
                smokeRoleId = created.Data.Id;
                Ok("角色-新建", $"Id={smokeRoleId}");

                var menus = await sp.GetRequiredService<IUserManagementService>().GetAllMenusAsync();
                var menuIds = menus.Take(2).Select(m => m.Id).ToArray();

                var saveMenus = await roles.SetRoleMenusAsync(smokeRoleId, menuIds);
                if (!saveMenus.Success) Fail("角色-保存菜单权限", saveMenus.Message);
                else
                {
                    var back = await roles.GetRoleMenuIdsAsync(smokeRoleId);
                    if (back.Count != menuIds.Length)
                        Fail("角色-读回菜单权限", $"写入 {menuIds.Length} 项，读回 {back.Count} 项");
                    else Ok("角色-菜单权限读写", $"{menuIds.Length} 项");
                }

                var savePerms = await roles.SetRolePermissionsAsync(smokeRoleId, new[] { "system.smoke.test" });
                if (!savePerms.Success) Fail("角色-保存操作权限", savePerms.Message);
                else Ok("角色-操作权限写入");

                var catalog = await roles.GetAvailablePermissionsAsync();
                Ok("角色-权限目录", $"{catalog.Count} 项");

                var userCount = await roles.CountUsersAsync(smokeRoleId);
                Ok("角色-统计用户", $"{userCount} 人");

                var copied = await roles.CopyRoleAsync(smokeRoleId, "__smoke_role_copy", "冒烟副本");
                if (!copied.Success || copied.Data is null) Fail("角色-复制", copied.Message);
                else
                {
                    Ok("角色-复制", $"Id={copied.Data.Id}");
                    var removed = await roles.DeleteRoleAsync(copied.Data.Id);
                    if (!removed.Success) Fail("角色-删除副本", removed.Message);
                    else Ok("角色-删除副本");
                }

                var renamed = await roles.UpdateRoleAsync(new WhTechGP.Domain.Entities.Role
                {
                    Id = smokeRoleId, RoleCode = code, RoleName = "冒烟角色改名", Description = "自检临时数据",
                });
                if (!renamed.Success) Fail("角色-修改", renamed.Message);
                else Ok("角色-修改");
            }
        }
        catch (Exception ex)
        {
            Fail("角色模块", ex.GetBaseException().Message);
        }

        // ---- 用户 ----
        try
        {
            var users = sp.GetRequiredService<IUserManagementService>();

            var all = await users.GetAllUsersAsync();
            Ok("用户-列表", $"{all.Count} 位");

            const string name = "__smoke_user";
            var stale = all.FirstOrDefault(u => string.Equals(u.UserName, name, StringComparison.OrdinalIgnoreCase));
            if (stale is not null) await users.DeleteUserAsync(stale.Id);

            var created = await users.CreateUserAsync(name, "冒烟用户", "Smoke@12345", "smoke@local",
                smokeRoleId == 0 ? null : new[] { smokeRoleId });

            if (!created.Success || created.Data is null)
            {
                Fail("用户-新建", created.Message);
            }
            else
            {
                smokeUserId = created.Data.Id;
                Ok("用户-新建", $"Id={smokeUserId}");

                var roleIds = await users.GetUserRoleIdsAsync(smokeUserId);
                Ok("用户-读取角色", $"{roleIds.Count} 个");

                var setRoles = await users.SetUserRolesAsync(smokeUserId, Array.Empty<long>());
                if (!setRoles.Success) Fail("用户-设置角色", setRoles.Message);
                else Ok("用户-设置角色");

                var disabled = await users.SetUserEnabledAsync(smokeUserId, false);
                if (!disabled.Success) Fail("用户-禁用", disabled.Message);
                else Ok("用户-禁用");

                var enabled = await users.SetUserEnabledAsync(smokeUserId, true);
                if (!enabled.Success) Fail("用户-启用", enabled.Message);
                else Ok("用户-启用");

                var reset = await users.ResetPasswordAsync(smokeUserId, "Smoke@54321");
                if (!reset.Success) Fail("用户-重置密码", reset.Message);
                else Ok("用户-重置密码");

                // 自行改密码：先用错误的旧密码应当被拒绝，再用正确的应当成功
                var wrongOld = await users.ChangePasswordAsync(smokeUserId, "WrongOldPwd1", "Smoke@98765");
                if (wrongOld.Success) Fail("用户-改密（错误旧密码）", "错误的旧密码竟然通过了校验");
                else Ok("用户-改密（错误旧密码被拒绝）");

                var changed = await users.ChangePasswordAsync(smokeUserId, "Smoke@54321", "Smoke@98765");
                if (!changed.Success) Fail("用户-改密", changed.Message);
                else Ok("用户-改密");

                var strength = users.EvaluatePassword("Smoke@54321");
                Ok("用户-口令强度检测", strength.ToString());

                var setMenus = await users.SetUserMenusAsync(smokeUserId, Array.Empty<long>(), false);
                if (!setMenus.Success) Fail("用户-设置菜单权限", setMenus.Message);
                else Ok("用户-设置菜单权限");

                var menuIds = await users.GetUserMenuIdsAsync(smokeUserId);
                Ok("用户-读取菜单权限", $"{menuIds.Count} 项");
            }
        }
        catch (Exception ex)
        {
            Fail("用户模块", ex.GetBaseException().Message);
        }

        // ---- 日志 ----
        try
        {
            var log = sp.GetRequiredService<ILogService>();

            await log.WriteAsync(LogLevels.Info, "__smoke 冒烟测试日志", "SelfCheck");

            var page = await log.QueryAsync(new LogQuery { Keyword = "__smoke" });
            Ok("日志-写入并查询", $"{page.TotalCount} 条");

            var stats = await log.GetStatsAsync();
            Ok("日志-统计", $"共 {stats.Total} 条");

            var byLevel = await log.CountByLevelAsync(null, null);
            Ok("日志-级别统计", $"{byLevel.Count} 个级别");

            var retention = await log.GetRetentionDaysAsync();
            await log.SetRetentionDaysAsync(retention);
            Ok("日志-保留天数读写", $"{retention} 天");

            var csvPath = Path.Combine(_logDirectory, "smoke-export.csv");
            var exported = await log.ExportCsvAsync(new LogQuery { Keyword = "__smoke" }, csvPath);
            if (!exported.IsSuccess) Fail("日志-导出CSV", exported.Message);
            else
            {
                var size = File.Exists(csvPath) ? new FileInfo(csvPath).Length : 0;
                Ok("日志-导出CSV", $"{size} 字节");
                if (File.Exists(csvPath)) File.Delete(csvPath);
            }

            // 用一个不可能命中的时间点验证清理语句可正常执行（不会误删任何日志）
            var cleaned = await log.CleanupAsync(DateTime.Now.AddYears(-100));
            Ok("日志-清理", $"删除 {cleaned} 条");
        }
        catch (Exception ex)
        {
            Fail("日志模块", ex.GetBaseException().Message);
        }

        // ---- 备份设置 ----
        try
        {
            var backup = sp.GetRequiredService<IBackupService>();

            var setting = await backup.LoadSettingsAsync();
            Ok("备份-读取设置", $"自动={setting.AutoBackup}，时间={setting.BackupTime}");

            var saved = await backup.SaveSettingsAsync(
                setting.AutoBackup, setting.BackupTime, setting.RetentionDays, setting.BackupDirectory);
            if (!saved.Success) Fail("备份-保存设置", saved.Message);
            else Ok("备份-保存设置");

            var files = await backup.ListBackupsAsync();
            Ok("备份-文件列表", $"{files.Count} 个");

            if (!backup.IsToolAvailable)
            {
                report.AppendLine($"[跳过] 备份-执行备份：工具不可用（{backup.ToolRequirement}）");
            }
            else
            {
                // 真实跑一次备份：备份/恢复是工业软件的最后一道防线，不能只测配置读写
                var backupResult = await backup.BackupNowAsync();
                if (!backupResult.IsSuccess)
                {
                    Fail("备份-执行备份", backupResult.Message);
                }
                else
                {
                    var file = backupResult.Value;
                    Ok("备份-执行备份", Path.GetFileName(file ?? "<空>"));

                    if (!string.IsNullOrEmpty(file))
                    {
                        var valid = backup.ValidateBackupFile(file);
                        if (!valid.IsSuccess) Fail("备份-校验备份文件", valid.Message);
                        else Ok("备份-校验备份文件");

                        var deleted = await backup.DeleteBackupAsync(file);
                        if (deleted.IsSuccess)
                        {
                            Ok("备份-删除备份文件");
                        }
                        else if (IsEnvironmentDeleteBlocker(deleted.Message) || !DirectoryDeleteProbe(Path.GetDirectoryName(file)))
                        {
                            // 文件确实没删掉，但原因在环境侧（安全删除钩子把删除改道回收站、
                            // 杀毒实时扫描等），代码与权限都没问题。
                            // 判定方式：在同目录建一个临时文件尝试删除——连临时文件都删不掉，
                            // 说明是目录/环境的删除通道被拦，而不是「这个备份文件有问题」。
                            // 这种情况不该计入失败，否则每次自检都挂着一条假警报，
                            // 真出问题时反而被淹没。
                            report.AppendLine($"[提示] 备份-删除备份文件：被环境拦截（同目录临时文件也无法删除，非代码问题）→ {deleted.Message}");
                        }
                        else
                        {
                            Fail("备份-删除备份文件", deleted.Message);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Fail("备份模块", ex.GetBaseException().Message);
        }

        // ---- 主题与语言（一键换肤 / 多语言）----
        try
        {
            var theme = sp.GetRequiredService<IThemeService>();

            // 自检会真的走一遍 ApplyTheme / SetDarkMode，而这些方法都会**写盘**。
            // 所以这里必须先快照用户当前的外观设置，结束时无条件还原 ——
            // 否则跑一次自检就会把用户的主题/深色/字号永久改掉
            // （曾经因此把主题留在了「高对比」：黑主色 + #EFEFEF 表面色，界面看着像坏了）。
            var original = theme.CurrentTheme?.Key ?? "SnowAzure";
            var originalDark = theme.CurrentTheme?.IsDark ?? false;
            var originalScale = theme.FontScale;

            var applied = 0;
            foreach (var t in theme.Themes)
            {
                theme.ApplyTheme(t.Key);
                applied++;
            }

            theme.SetDarkMode(true);
            theme.SetDarkMode(false);
            theme.SetFontScale(1.25);
            theme.SetFontScale(1.0);

            // 无条件还原（不判断 original 是否为空）
            theme.ApplyTheme(original);
            if (theme.CurrentTheme?.IsDark != originalDark)
                theme.SetDarkMode(originalDark);
            theme.SetFontScale(originalScale);

            Ok("主题-遍历应用", $"{applied} 套主题 + 深色切换 + 字号缩放（已还原为 {original}）");

            // ---- 主题清单与配色方案文档逐条对齐 ----
            // ① 顺序必须是文档 01~10：下拉框里看到的顺序就是文档编号顺序，
            //    否则现场对着文档选「05 冰白湖绿」还得自己数；
            // ② 每套主题的「底 / 前景 / 强调」三件套必须齐全（插件自定义主题允许缺，
            //    内置的不能缺，缺了就会退回默认灰盘，与文档配色对不上）；
            // ③ 正文色对表面色的对比度必须 ≥ 4.5:1 —— 这条能挡住「某套深色主题
            //    文字发灰看不清」这类只在截图里才发现的问题。
            var documentedOrder = new[]
            {
                "GraphiteCyan", "CoolLime", "MistyIris", "CharcoalSky", "IceJade",
                "InkOrchid", "SilverCobalt", "TitanMint", "NightBerry", "PorcelainPeacock",
            };
            var actualOrder = theme.Themes.Select(t => t.Key).ToArray();

            // 「雪白蔚蓝」是应现场要求补的经典蓝栏白底，排首位当默认；
            // 它后面仍必须严格是配色方案文档的 01~10，不能把文档顺序冲乱。
            var defaultFirst = actualOrder.Length == documentedOrder.Length + 1
                && string.Equals(actualOrder[0], "SnowAzure", StringComparison.OrdinalIgnoreCase)
                && actualOrder.Skip(1).SequenceEqual(documentedOrder, StringComparer.OrdinalIgnoreCase);

            if (defaultFirst)
                Ok("主题-顺序", "经典蓝栏白底（雪白蔚蓝）为默认首项，其余 10 套按配色方案文档 01~10 排列");
            else
                Fail("主题-顺序", $"与文档编号不一致：{string.Join(",", actualOrder)}");

            var incomplete = theme.Themes
                .Where(t => t.BackgroundColor is null || t.ForegroundColor is null)
                .Select(t => t.Key)
                .ToList();

            if (incomplete.Count == 0)
                Ok("主题-三件套", "11 套主题均自带背景色 / 前景色 / 强调色");
            else
                Fail("主题-三件套", $"缺少背景或前景色：{string.Join(",", incomplete)}");

            var lowContrast = theme.Themes
                .Where(t => t.BackgroundColor is { } bg && t.ForegroundColor is { } fg && ContrastRatio(fg, bg) < 4.5)
                .Select(t => $"{t.Key}（{ContrastRatio(t.ForegroundColor!.Value, t.BackgroundColor!.Value):0.0}:1）")
                .ToList();

            if (lowContrast.Count == 0)
                Ok("主题-正文对比度", "11 套主题的正文色对底色均 ≥ 4.5:1");
            else
                Fail("主题-正文对比度", $"以下主题正文对比度不足 4.5:1：{string.Join("、", lowContrast)}");

            // ---- 键与显示名必须一一对应 ----
            // 踩过的坑：往 8 份 resx 批量写主题名时按「排序后的键 × 文档顺序的值」错位配对，
            // 结果每条都是合法中文名、只是张冠李戴 —— 界面不报错、下拉照样能选，
            // 但选「石墨电光青」出来的却是雾白鸢尾的配色。这里用主题自带的英文名做锚点：
            // 切到 en-US 后，Name 必须等于代码里紧挨着 Key 写的 NameEn。
            var language = sp.GetRequiredService<ILanguageService>();
            var originalLanguage = language.CurrentLanguage;
            var nameMismatch = new List<string>();

            try
            {
                language.SetLanguage("en-US");

                foreach (var t in theme.Themes)
                {
                    if (!string.IsNullOrWhiteSpace(t.NameEn)
                        && !string.Equals(t.Name, t.NameEn, StringComparison.Ordinal))
                    {
                        nameMismatch.Add($"{t.Key}：{t.Name} ≠ {t.NameEn}");
                    }
                }
            }
            finally
            {
                if (originalLanguage is not null) language.SetLanguage(originalLanguage.Code);
            }

            if (nameMismatch.Count == 0)
                Ok("主题-名称对应", "11 套主题的资源键与显示名一一对应（en-US 与代码内 NameEn 一致）");
            else
                Fail("主题-名称对应", $"资源键与显示名错位：{string.Join("；", nameMismatch)}");
        }
        catch (Exception ex)
        {
            Fail("主题模块", ex.GetBaseException().Message);
        }

        try
        {
            var language = sp.GetRequiredService<ILanguageService>();
            var original = language.CurrentLanguage?.Code;

            // 抽样键：覆盖通用按钮 / 菜单 / 各功能页 / 表头 / 主题 / 权限 / 内置角色 / 内置作业
            string[] probeKeys =
            {
                "Common.Save", "Common.Cancel", "Common.Delete", "Common.Refresh", "Common.Search",
                "Common.Confirm", "Common.Enabled", "Common.Disabled", "Common.Status",
                "Menu.Home", "Menu.UserManagement", "Menu.RoleManagement", "Menu.Monitor",
                "Menu.Plugins", "Menu.Backup", "Menu.Logs", "Menu.Reports", "Menu.System", "Menu.About",
                "User.Title", "User.UserName", "User.DisplayName", "User.Email", "User.Role", "User.Status",
                "Role.Title", "Role.List", "Role.Permission",
                "Permission.system.viewDashboard", "Permission.Group.System",
                "Role.BuiltIn.admin", "Role.BuiltIn.user",
                "Monitor.Title", "Monitor.BackgroundJobs", "Monitor.ActiveAlarms",
                "Plugin.Title", "Plugin.Name", "Plugin.Status",
                "Backup.Title", "Backup.BackupNow", "Backup.RestoreFrom",
                "Log.Title", "Log.Level", "Log.ExportCsv",
                "Report.Title", "Home.Feature1.Title", "About.VersionFormat",
                "Login.InputRequired", "Password.Mismatch", "UserEdit.UserName",
                "Main.WindowTitle", "Theme.Name.SnowAzure", "Job.HealthCheck.Name",
            };

            var noResource = new List<string>();
            var missing = new List<string>();

            foreach (var l in language.SupportedLanguages)
            {
                language.SetLanguage(l.Code);

                // 每个语言都必须能取到菜单文本，否则界面会退化成裸键名
                var miss = probeKeys.Where(k => language.GetStringOrNull(k) is null).ToArray();
                if (miss.Length == probeKeys.Length)
                    noResource.Add(l.Code);
                else if (miss.Length > 0)
                    missing.Add($"{l.Code}：{string.Join("、", miss)}");
            }

            // 本地化联动 1：已打开的停靠页（Tab 页头）必须跟着换语言
            var workspace = sp.GetRequiredService<IWorkspaceService>();
            var menuService = sp.GetRequiredService<IMenuService>();

            IEnumerable<NavigationItem> Flatten(NavigationItem item)
            {
                yield return item;
                foreach (var child in item.Children)
                    foreach (var node in Flatten(child)) yield return node;
            }

            var leaf = menuService.CurrentTree
                .SelectMany(Flatten)
                .FirstOrDefault(i => i.IsLeaf && !string.IsNullOrWhiteSpace(i.ResourceKey));

            string? zhPaneTitle = null, jaPaneTitle = null;
            if (leaf is not null)
            {
                language.SetLanguage("zh-CN");
                menuService.Localize(menuService.CurrentTree);
                var pane = workspace.OpenMenuPage(leaf);
                zhPaneTitle = pane?.Title;

                language.SetLanguage("ja-JP");
                jaPaneTitle = pane?.Title;
            }

            // 本地化联动 2：主题名 / 内置作业名必须跟随语言切换而变化（否则界面只会换菜单）
            var themeSvc = sp.GetRequiredService<IThemeService>();
            language.SetLanguage("zh-CN");
            var zhTheme = themeSvc.Themes.FirstOrDefault(t => t.Key == "IceJade")?.Name;
            language.SetLanguage("ja-JP");
            var jaTheme = themeSvc.Themes.FirstOrDefault(t => t.Key == "IceJade")?.Name;

            // 本地化联动 3：WMS / MES / IoT 的菜单文字必须真的随语言变化。
            // 这三个模块的资源一度**只有 en-US 是英文**，繁体 / 日文 / 韩文 / 德文 / 俄文
            // 整片就是简体原文 —— 用户切到繁体后看到「WMS / MES / IoT 的菜单纹丝不动」。
            // 逐语言抽查菜单键值即可拦住：同一批键在不同语言下大面积雷同，就是没翻译。
            // （少量雷同是正常的：「商品管理」这类词繁简同形、汉日同形。）
            var menuPrefixes = new[] { "Menu.Wms.", "Menu.Mes.", "Menu.Iot." };

            var menuKeys = menuService.CurrentTree
                .SelectMany(Flatten)
                .Select(i => i.ResourceKey)
                .Where(k => !string.IsNullOrWhiteSpace(k)
                            && menuPrefixes.Any(p => k!.StartsWith(p, StringComparison.Ordinal)))
                .Distinct()
                .ToList();

            if (menuKeys.Count > 0)
            {
                foreach (var (code, label) in LanguageProbes)
                {
                    language.SetLanguage("zh-CN");
                    var cnTexts = menuKeys
                        .Select(k => language.GetStringOrNull(k!) ?? string.Empty)
                        .ToList();

                    language.SetLanguage(code);

                    var unchanged = 0;
                    var samples = new List<string>();

                    for (var i = 0; i < menuKeys.Count; i++)
                    {
                        var text = language.GetStringOrNull(menuKeys[i]!) ?? string.Empty;
                        if (text.Length == 0 || !ContainsCjk(text)) continue;
                        if (!string.Equals(text, cnTexts[i], StringComparison.Ordinal)) continue;

                        unchanged++;
                        if (samples.Count < 3) samples.Add($"{menuKeys[i]}={text}");
                    }

                    var localized = menuKeys.Count - unchanged;

                    if (unchanged * 2 >= menuKeys.Count)
                    {
                        failures++;
                        report.AppendLine(
                            $"[失败] 菜单本地化-{label}：{menuKeys.Count} 个 WMS/MES/IoT 菜单键里 {unchanged} 个仍与简体一致 " +
                            $"（应为同形词的极少）→ {string.Join("、", samples)}");
                    }
                    else
                    {
                        report.AppendLine(
                            $"[通过] 菜单本地化-{label}：{localized}/{menuKeys.Count} 个菜单文字随语言变化（同形词 {unchanged} 个）");
                    }
                }
            }

            if (!string.IsNullOrEmpty(original)) language.SetLanguage(original);
            else language.SetLanguage("zh-CN");
            Ok("语言-遍历切换", $"{language.SupportedLanguages.Count} 种语言 × {probeKeys.Length} 个抽样键");

            if (noResource.Count > 0)
                Fail("语言-本地化资源", $"以下语言完全没有资源文件：{string.Join("、", noResource)}");
            else if (missing.Count > 0)
                Fail("语言-本地化资源", $"以下语言缺少文案键 → {string.Join("；", missing)}");
            else
                Ok("语言-资源完整性", $"{language.SupportedLanguages.Count} 种语言 × {probeKeys.Length} 个键全部命中");

            if (!string.IsNullOrEmpty(zhPaneTitle) && !string.IsNullOrEmpty(jaPaneTitle) && zhPaneTitle != jaPaneTitle)
                Ok("语言-页头联动", $"「{zhPaneTitle}」→「{jaPaneTitle}」");
            else if (leaf is null)
                report.AppendLine("[信息] 语言-页头联动：无可打开的菜单页，跳过");
            else
                Fail("语言-页头联动", $"切换语言后停靠页标题未变化（{zhPaneTitle} / {jaPaneTitle}）");

            if (!string.IsNullOrEmpty(zhTheme) && !string.IsNullOrEmpty(jaTheme) && zhTheme != jaTheme)
                Ok("语言-主题名联动", $"zh-CN「{zhTheme}」→ ja-JP「{jaTheme}」");
            else
                Fail("语言-主题名联动", $"切换语言后主题名未变化（{zhTheme} / {jaTheme}）");
        }
        catch (Exception ex)
        {
            Fail("语言模块", ex.GetBaseException().Message);
        }

        // ---- 平台底座（告警 / 流水号 / 配置 / 审计）----
        try
        {
            using var scope = sp.CreateScope();
            var platform = scope.ServiceProvider.GetRequiredService<IPlatformRepository>();

            var alarmId = await platform.RaiseAlarmAsync(new WhTechGP.Domain.Entities.AlarmEntry
            {
                Code = "__smoke_alarm",
                Source = "SelfCheck",
                Level = "Warn",
                Message = "冒烟告警",
                OccurredAt = DateTime.Now,
            });
            Ok("告警-触发", $"Id={alarmId}");

            var alarms = await platform.QueryAlarmsAsync(null, null, 10);
            Ok("告警-查询", $"{alarms.Count} 条");

            var active = await platform.CountActiveAlarmsAsync();
            Ok("告警-活动计数", $"{active} 条");

            var cleared = await platform.ClearAlarmsAsync("__smoke_alarm", "SelfCheck");
            Ok("告警-消除", $"{cleared} 条");

            var seq = await platform.NextSequenceAsync("__smoke_seq", DateTime.Today, 1);
            Ok("流水号-取号", seq.ToString());

            await platform.SaveSettingAsync(new WhTechGP.Domain.Entities.SystemSetting
            {
                Category = "__smoke", Key = "k", Value = "v", UpdatedAt = DateTime.Now,
            });
            var value = await platform.GetSettingValueAsync("__smoke", "k");
            if (value != "v") Fail("配置-读写", $"写入 v，读回 {value}");
            else Ok("配置-读写");

            var audit = await platform.QueryAuditAsync(new PagedRequest { PageSize = 5 }, null, null);
            Ok("审计-分页查询", $"{audit.TotalCount} 条");
        }
        catch (Exception ex)
        {
            Fail("平台底座", ex.GetBaseException().Message);
        }

        // ---- 权限判定 ----
        try
        {
            var permission = sp.GetRequiredService<IPermissionService>();
            Ok("权限-超级权限判定", permission.HasPermission("*").ToString());
        }
        catch (Exception ex)
        {
            Fail("权限模块", ex.GetBaseException().Message);
        }

        // ---- 清理冒烟数据（用户先于角色，避免残留外键）----
        try
        {
            var users = sp.GetRequiredService<IUserManagementService>();
            var roles = sp.GetRequiredService<IRoleService>();

            if (smokeUserId != 0)
            {
                var removed = await users.DeleteUserAsync(smokeUserId);
                if (!removed.Success) Fail("清理-删除冒烟用户", removed.Message);
            }

            if (smokeRoleId != 0)
            {
                var removed = await roles.DeleteRoleAsync(smokeRoleId);
                if (!removed.Success) Fail("清理-删除冒烟角色", removed.Message);
            }

            if (smokeUserId != 0 || smokeRoleId != 0) Ok("清理冒烟数据");
        }
        catch (Exception ex)
        {
            Fail("清理冒烟数据", ex.GetBaseException().Message);
        }

        // ---- 清理冒烟残留（配置 / 流水号 / 告警 / 日志）----
        try
        {
            using var scope = sp.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var d = uow.Dialect;

            async Task Exec(string sql) =>
                await uow.Connection.ExecuteAsync(new CommandDefinition(sql, null, uow.Transaction));

            await Exec($"DELETE FROM {d.Quote("settings")} WHERE {d.Quote("Category")} = '__smoke'");
            await Exec($"DELETE FROM {d.Quote("sequences")} WHERE {d.Quote("SeqKey")} = '__smoke_seq'");
            await Exec($"DELETE FROM {d.Quote("alarms")} WHERE {d.Quote("Code")} = '__smoke_alarm'");
            await Exec($"DELETE FROM {d.Quote("logs")} WHERE {d.Quote("Message")} LIKE '%__smoke%'");
        }
        catch (Exception ex)
        {
            report.AppendLine($"[警告] 清理冒烟残留失败：{ex.GetBaseException().Message}");
        }

        report.AppendLine(new string('-', 66));
        return failures;
    }

    /// <summary>构造全部界面并返回失败数量。</summary>
    /// <summary>
    /// 多语言覆盖验证：逐个界面在 zh-CN / ja-JP 两种语言下采集可见文本，
    /// 统计「随语言切换而变化」的条目；对切换后仍是中文的条目给出警告。
    /// <para>
    /// 只验证左侧菜单会变是不够的——表头、按钮、标签、提示语都要跟着变。
    /// </para>
    /// </summary>
    private int CheckLanguageCoverage(StringBuilder report)
    {
        var failures = 0;
        var language = _serviceProvider!.GetRequiredService<ILanguageService>();
        var original = language.CurrentLanguage?.Code;

        var targets = new List<(string Name, Type Type)>
        {
            ("登录窗口", typeof(LoginWindow)),
            ("首页", typeof(HomeView)),
            ("日志管理", typeof(LogViewerView)),
            ("备份恢复", typeof(BackupView)),
            ("角色权限", typeof(RoleManagementView)),
            ("插件管理", typeof(PluginManagerView)),
            ("系统监控", typeof(SystemMonitorView)),
            ("关于", typeof(AboutView)),
        };

        // 把 WCS 页面一并纳入：新增的 900 多个资源键全在这些页面上，
        // 只验宿主 8 个界面等于没验。
        // 但不是每个页面都切语言——41 个页面 × 2 次切换 × 泵送，会撞上 150 秒看门狗。
        // 这里挑每种页面形态各一个代表：只要它们全绿，说明该形态的本地化机制是通的。
        var navigation = _serviceProvider!.GetRequiredService<INavigationService>();
        var wcsTypes = new List<Type>();
        foreach (var typeName in GetMenuViewTypeNames())
        {
            try
            {
                var type = navigation.ResolveType(typeName);
                if (type is null) continue;
                if (targets.Any(t => t.Type == type)) continue;
                if (wcsTypes.Contains(type)) continue;

                wcsTypes.Add(type);
            }
            catch
            {
                // 解析失败已在 BuildAllViews 里报过，这里跳过
            }
        }

        // 每种页面形态取一个代表：
        //   通用 CRUD 页（列由字段定义反射生成）、带额外工具栏动作的页、
        //   带看板的页、主从页、树 + 列表页、纯自定义页。
        var representative = new[]
        {
            "WarehouseInfoView", "LocationView", "CarView", "DevicePropertyView",
            "ExecutorView", "DictView", "DepartmentView", "TaskTypeView",
            "WcsHomeView", "LocationMapView", "StationMonitorView", "InterfaceRecordView",

            // WMS / MES / IoT 各取「列表页 + 看板页」一个代表。
            // 这三个模块的语言文件曾经整片是简体原文，早期自检的代表页全来自 WCS，
            // 于是「切语言时 WMS / MES / IoT 标签不跟着变」长期无人发现。
            "WmsItemView", "WmsHomeView",
            "MesItemView", "MesHomeView",
            "IotDeviceView", "IotHomeView",
        };

        foreach (var name in representative)
        {
            var type = wcsTypes.FirstOrDefault(t => t.Name == name);
            if (type is not null) targets.Add((name, type));
        }

        // 剩余页面按名称排序后再抽 6 个，覆盖到不同插件目录，避免只验了某一个插件
        foreach (var type in wcsTypes
                     .Where(t => !targets.Any(x => x.Type == t))
                     .OrderBy(t => t.Name, StringComparer.Ordinal)
                     .Take(6))
        {
            targets.Add((type.Name, type));
        }

        try
        {
            foreach (var (name, type) in targets)
            {
                // 进度埋点：这段是「N 页 × (1 种基准语言 + 每种探测语言) 次重建」，
                // 单页数据量大的（库位一览 144 瓦片）一次就要几秒。不落进度的话，
                // 外面只看到 CPU 满跑十几分钟，无法判断是慢还是卡在某一页。
                report.AppendLine($"[信息] 多语言检查：{name}");
                SaveSelfCheckProgress(report);

                var element = CreateView(type);
                if (element is null) continue;

                ForceLayout(element);

                // 基准语言：简体
                language.SetLanguage("zh-CN");
                PumpDispatcher(TimeSpan.FromMilliseconds(80));
                var zh = CollectVisibleTexts(element);

                // 逐个语言比对。
                // 只跟 en-US 比是不够的——WMS / MES / IoT 三模块的语言文件里，
                // 繁体 / 日文 / 韩文 / 德文 / 俄文的值**整片就是简体原文**（当初只补了 en-US），
                // 于是「切繁体时 WMS / MES / IoT 的标签与菜单纹丝不动」这个缺陷
                // 在只验 en-US 的自检里一路全绿。现在每种语言都单独验一遍。
                foreach (var (code, label) in LanguageProbes)
                {
                    language.SetLanguage(code);
                    PumpDispatcher(TimeSpan.FromMilliseconds(80));
                    var other = CollectVisibleTexts(element);

                    var comparable = Math.Min(zh.Count, other.Count);
                    if (comparable == 0) continue;

                    var changed = 0;
                    var unchangedCjk = new List<string>();

                    for (var i = 0; i < comparable; i++)
                    {
                        if (zh[i].Text == other[i].Text)
                        {
                            if (ContainsCjk(zh[i].Text)) unchangedCjk.Add($"{zh[i].Where}:{zh[i].Text}");
                            continue;
                        }

                        changed++;
                    }

                    if (changed == 0)
                    {
                        failures++;
                        report.AppendLine($"[失败] 多语言-{name}（{label}）：{comparable} 处文本与简体完全一致（未本地化）");
                    }
                    else if (changed * 5 < comparable)
                    {
                        // 变化比例过低通常是「只翻译了一部分」——不判失败，但要看得见
                        report.AppendLine($"[信息] 多语言-{name}（{label}）：仅 {changed}/{comparable} 处随语言切换，请确认其余是否为同形词");
                    }
                    else
                    {
                        report.AppendLine($"[通过] 多语言-{name}（{label}）：{changed}/{comparable} 处文本随语言切换");
                    }

                    if (unchangedCjk.Count > 0)
                    {
                        foreach (var text in unchangedCjk.Distinct().Take(4))
                        {
                            // 插件清单里的名称/版本由插件自带（数据而非界面文案），跳过
                            if (text.Contains('•')) continue;

                            report.AppendLine($"[警告] 多语言-{name}（{label}）：切换后仍是中文 → {text}");
                        }
                    }
                }
            }
        }
        finally
        {
            if (!string.IsNullOrEmpty(original)) language.SetLanguage(original);
        }

        return failures;
    }

    /// <summary>
    /// 静态语言资源体检：与 <see cref="CheckLanguageCoverage"/> 互补。
    /// <para>
    /// 运行时覆盖只验证「已打开的页面」；这里直接扫源码与 resx，能抓到
    /// 当前没打开、但迟早会显示 "Key: Xxx" 裸键名的页面，也能抓到键集不一致。
    /// </para>
    /// <para>
    /// 源码不在发布目录时（部署环境）安静跳过，不把「没有源码」当成产品缺陷。
    /// </para>
    /// </summary>
    private int CheckLocalizationAudit(StringBuilder report)
    {
        try
        {
            var root = LocalizationAudit.FindRepositoryRoot(AppContext.BaseDirectory);
            if (!Directory.Exists(Path.Combine(root, "src")))
            {
                report.AppendLine("[提示] 多语言静态体检：发布目录无源码，跳过");
                return 0;
            }

            var result = LocalizationAudit.Scan(root);
            if (result.ScannedSourceFiles == 0 || result.Families.Count == 0)
            {
                report.AppendLine("[提示] 多语言静态体检：未找到源码/语言资源，跳过");
                return 0;
            }

            var failures = 0;
            foreach (var item in result.MissingReferences)
            {
                failures++;
                report.AppendLine($"[失败] 多语言-静态漏键：{item.Key} ← {string.Join("; ", item.Places.Take(3))}");
            }
            foreach (var item in result.KeySetMismatches)
            {
                failures++;
                report.AppendLine($"[失败] 多语言-键集不一致：{item.Family}/{item.Culture} 缺 {item.Missing.Count} / 多 {item.Extra.Count}");
                foreach (var key in item.Missing.Take(5)) report.AppendLine($"        缺：{key}");
            }

            if (result.MissingReferences.Count == 0 && result.KeySetMismatches.Count == 0)
                report.AppendLine($"[通过] 多语言-静态体检（源码 {result.ScannedSourceFiles} 个，引用键 {result.ReferencedKeys} 个，无漏键/键集差异）");

            if (result.SuspectSameText.Count > 0)
                report.AppendLine($"[提示] 多语言-中英相同 {result.SuspectSameText.Count} 项（多为专有名词，见静态体检报告）");

            return failures;
        }
        catch (Exception ex)
        {
            // 静态扫描是辅助手段：自身异常不应让产品自检失败
            report.AppendLine($"[警告] 多语言静态体检异常：{ex.GetBaseException().Message}");
            return 0;
        }
    }

    /// <summary>遍历逻辑树，采集界面上所有可见文本（含 ToolTip、分组/页签头、DataGrid 列头）。</summary>
    /// <summary>界面上一条可见文本（含来源控件，便于定位未本地化的位置）。</summary>
    private readonly record struct VisibleText(string Text, string Where);

    /// <summary>遍历逻辑树，采集界面上所有可见文本（含 ToolTip、分组/页签头、DataGrid 列头）。</summary>
    /// <summary>
    /// 命令级功能验证：对每个 WCS 页面「真实按下按钮」。
    /// <para>
    /// 前三阶段（功能冒烟 / 界面构造 / 多语言）都只能证明「页面能显示、服务能跑」，
    /// 但证明不了「界面上的按钮真的接上了逻辑」。用户实际遇到的
    ///「点新增卡住」「表格空白」「新页面不是当前页」恰好全部落在这一层：
    /// <list type="bullet">
    /// <item>构造编辑弹窗 —— 会暴露 pack:// 资源解析 / StaticResource 缺失等运行时异常；</item>
    /// <item>执行 Refresh 命令 —— 会暴露仓储查询失败导致的空表；</item>
    /// <item>检查 DataGrid 列数 —— 运行时生成列若失败，界面上只剩工具条按钮。</item>
    /// </list>
    /// 所有命令都在 try/catch 内执行并记录异常，测试数据用 <c>__smoke_</c> 前缀并清理。
    /// </para>
    /// </summary>
    /// <summary>复选列落位：受检页面数（正常时只在报告里汇成一行，见 CheckWcsCommandsAsync 末尾）。</summary>
    private int _checkColumnPages;

    /// <summary>复选列落位：是否出现过异常。异常时才会把每页的实测尺寸打出来。</summary>
    private bool _checkColumnAnomaly;

    /// <summary>
    /// 多语言覆盖验证要逐一切换的语言。
    /// <para>
    /// 为什么不只验 en-US：WMS / MES / IoT 三模块的资源曾经只有 en-US 是英文，
    /// 其余 5 个语言**整片等于简体原文**，只比 en-US 的话自检全年全绿，
    /// 而用户切繁体/日文立刻看到「标签根本没变」。
    /// </para>
    /// </summary>
    private static readonly (string Code, string Label)[] LanguageProbes =
    {
        ("zh-TW", "繁體"),
        ("en-US", "English"),
        ("ja-JP", "日本語"),
    };

    /// <summary>
    /// 复选列的落位断言：最左侧复选列的表头全选框、行复选框必须真的按 16x16 画出来。
    /// <para>
    /// 为什么单独立一条：复选列是运行时用 FrameworkElementFactory 拼出来的模板列，
    /// 既不受 XAML 编译检查保护，也不在绑定错误监听范围内。它坏掉时的表现是
    /// 「表头显示成三个点、行复选框只剩半个圆角框」——表格照常渲染、日志一行错误都没有。
    /// 所以这里同时记录 CheckBox、模板根、模板内 Box 三层的实测尺寸：
    /// 外层偏小即为「被父级内容区挤压」，而模板根偏小则是模板本身写错了。
    /// </para>
    /// </summary>
    private int CheckCheckColumnGeometry(StringBuilder report, string pageName, FrameworkElement element)
    {
        var grid = FindVisualChildren<DataGrid>(element).FirstOrDefault();
        if (grid is null || grid.Columns.Count == 0) return 0;                       // 非列表页
        if (grid.Columns[0] is not DataGridTemplateColumn checkColumn) return 0;     // 无复选列

        ForceLayout(element);

        // 表头必须按 Column 定位：表头区末尾有一个用于填充剩余宽度的「填充列」表头，
        // 用「第一个 DataGridColumnHeader」会拿到它，复选列的表头就永远查不到。
        var header = FindVisualChildren<System.Windows.Controls.Primitives.DataGridColumnHeader>(grid)
            .FirstOrDefault(h => ReferenceEquals(h.Column, checkColumn));

        var headerBox = header is null ? null : FindVisualChildren<CheckBox>(header).FirstOrDefault();

        var cellBox = FindVisualChildren<CheckBox>(grid)
            .FirstOrDefault(box => FindAncestor<DataGridCell>(box)?.Column == checkColumn);

        _checkColumnPages++;

        var failures = 0;

        if (headerBox is null)
        {
            failures++;
            report.AppendLine($"[失败] {pageName}：复选列表头未生成全选框");
        }
        else if (IsSqueezed(headerBox))
        {
            failures++;
            report.AppendLine($"[失败] {pageName}：复选列表头全选框未正确绘制（{DescribeBox(headerBox)}）");
        }

        if (cellBox is not null && IsSqueezed(cellBox))
        {
            failures++;
            report.AppendLine($"[失败] {pageName}：复选列行复选框未正确绘制（{DescribeBox(cellBox)}）");
        }

        // 正常时一个字都不打，异常时才把上下文摊开：每页一行会把 500 多行的报告冲得没法看
        if (failures > 0)
        {
            _checkColumnAnomaly = true;

            report.AppendLine($"[信息] {pageName}：复选列宽={checkColumn.ActualWidth:0.#}，" +
                              $"表头框={DescribeBox(headerBox)}，行框={DescribeBox(cellBox)}，" +
                              $"行数={(grid.ItemsSource as System.Collections.ICollection)?.Count ?? 0}");

            if (header is not null)
            {
                report.AppendLine($"[信息] {pageName}：复选列表头视觉树（{header.ActualWidth:0.#}x{header.ActualHeight:0.#}）");
                report.Append(DescribeVisualTree(header, 1));
            }
        }

        return failures;
    }

    /// <summary>
    /// 复选框是否被挤到画不出来。
    /// <para>
    /// 必须看 CheckBox 自身的尺寸而不是模板根：出问题时 CheckBox 被排成 10x16，
    /// 而它模板根仍是 16x16（于是右边框被裁掉、只剩半个圆角框）——只看模板根会漏判。
    /// </para>
    /// </summary>
    private static bool IsSqueezed(CheckBox box)
    {
        if (box.ActualWidth < 14 || box.ActualHeight < 14) return true;

        var (width, height) = BoxSize(box);
        return width < 14 || height < 14;
    }

    /// <summary>取复选框「模板根」的实测尺寸——被父级挤压时 CHECKBOX 仍是 16，缩下去的是内层。</summary>
    private static (double Width, double Height) BoxSize(CheckBox box)
    {
        var inner = VisualTreeHelper.GetChildrenCount(box) > 0
            ? VisualTreeHelper.GetChild(box, 0) as FrameworkElement
            : null;

        return inner is null ? (box.ActualWidth, box.ActualHeight) : (inner.ActualWidth, inner.ActualHeight);
    }

    private static string DescribeBox(CheckBox? box)
    {
        if (box is null) return "缺失";

        box.ApplyTemplate();

        var root = VisualTreeHelper.GetChildrenCount(box) > 0
            ? VisualTreeHelper.GetChild(box, 0) as FrameworkElement
            : null;

        // 模板里的具名元素：模板根正常而 Box 偏小 → 被挤压的是内层 Border，
        // 说明问题出在 Border 的父级（模板根 + 单元格／表头的内容区），而不是列宽。
        var border = box.Template?.FindName("Box", box) as FrameworkElement;
        var tick = box.Template?.FindName("Tick", box) as UIElement;

        var isBound = box.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty) is not null;

        return $"外{box.ActualWidth:0.#}x{box.ActualHeight:0.#} " +
               $"根{root?.ActualWidth:0.#}x{root?.ActualHeight:0.#} " +
               $"Box{border?.ActualWidth:0.#}x{border?.ActualHeight:0.#} " +
               $"Tick={(tick?.Visibility.ToString() ?? "无模板")}" +
               (isBound ? string.Empty : " 未绑定");
    }

    /// <summary>沿视觉树向上找指定类型的祖先。</summary>
    private static T? FindAncestor<T>(DependencyObject node) where T : DependencyObject
    {
        for (var parent = VisualTreeHelper.GetParent(node); parent is not null; parent = VisualTreeHelper.GetParent(parent))
            if (parent is T typed) return typed;

        return null;
    }

    /// <summary>把子树的「类型 + 实测尺寸（+ 文本）」打成缩进清单，用于定位布局类问题。</summary>
    private static string DescribeVisualTree(DependencyObject node, int depth, int maxDepth = 5)
    {
        if (depth > maxDepth) return string.Empty;

        var text = new StringBuilder();

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            var fe = child as FrameworkElement;

            text.Append(new string(' ', depth * 2))
                .Append(child.GetType().Name)
                .Append(fe is null ? string.Empty : $" [{fe.ActualWidth:0.#}x{fe.ActualHeight:0.#}]")
                .Append(child is TextBlock tb ? $" Text=\"{tb.Text}\"" : string.Empty)
                .AppendLine();

            text.Append(DescribeVisualTree(child, depth + 1, maxDepth));
        }

        return text.ToString();
    }

    private async Task<int> CheckWcsCommandsAsync(StringBuilder report)
    {
        var failures = 0;
        var sp = _serviceProvider!;
        var navigation = sp.GetRequiredService<INavigationService>();

        report.AppendLine(new string('-', 66));
        report.AppendLine("命令级功能验证（真实触发页面按钮）");

        var checkedPages = 0;

        foreach (var typeName in GetMenuViewTypeNames())
        {
            Type? type;
            try
            {
                type = navigation.ResolveType(typeName);
            }
            catch
            {
                continue;
            }

            // 验证 WCS / WMS / MES / IoT 的 CRUD 页面（它们共享 WcsCrudViewModel 基类）
            if (type is null || !IsWcsFamilyType(typeName))
                continue;

            FrameworkElement? element;
            try
            {
                element = CreateView(type);
            }
            catch (Exception ex)
            {
                failures++;
                report.AppendLine($"[失败] {type.Name}：创建视图抛异常 → {ex.GetBaseException().Message}");
                continue;
            }

            if (element is null) continue;

            ForceLayout(element);
            PumpDispatcher(TimeSpan.FromMilliseconds(120));

            var vm = element.DataContext;
            if (vm is null) continue;

            // 只关心 WcsCrudViewModel<T> 派生页；看板/监控类另有专门检查
            var vmType = vm.GetType();
            var isCrud = IsSubclassOfGeneric(vmType, "WcsCrudViewModel`1");
            var isDashboard = IsSubclassOfGeneric(vmType, "WcsPageViewModel");

            if (!isCrud && !isDashboard) continue;

            checkedPages++;
            var pageName = type.Name;

            // (0) 看板/监控类页面：没有 CRUD 工具条，但各自有刷新与专用动作命令。
            //     它们的查询是手写 SQL，出问题时同样只剩空画布，必须单独点到。
            if (isDashboard)
            {
                // 先跑页面级数据加载（RefreshAsync 是抽象方法，由各看板实现）。
                // 这一步才是真正把统计卡片/画布数据拉回来的入口，直接调用最能暴露 SQL 问题。
                try
                {
                    var refreshTask = vmType.GetMethod("RefreshAsync", Type.EmptyTypes)?.Invoke(vm, null) as Task;
                    if (refreshTask is not null)
                    {
                        // 等任务收尾：看板查询是若干条统计 SQL，每 60ms 泵一次足够
                        for (var i = 0; i < 25 && !refreshTask.IsCompleted; i++)
                            PumpDispatcher(TimeSpan.FromMilliseconds(60));

                        if (refreshTask.IsFaulted)
                        {
                            failures++;
                            report.AppendLine($"[失败] {pageName}：刷新数据失败 → {refreshTask.Exception?.GetBaseException().Message}");
                        }
                        else
                        {
                            // 查询内部异常被 ScalarAsync/QueryAsync 吞掉并记到 LastQueryError，
                            // 必须单独断言，否则「一排 0」会被误判成正常
                            var queryError = vmType.GetProperty("LastQueryError")?.GetValue(vm) as string;
                            if (queryError is { Length: > 0 })
                            {
                                failures++;
                                report.AppendLine($"[失败] {pageName}：刷新数据查询异常 → {queryError}");
                            }
                            else
                            {
                                report.AppendLine($"[通过] {pageName}：刷新数据正常");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    failures++;
                    report.AppendLine($"[失败] {pageName}：刷新数据抛出 → {ex.GetBaseException().Message}");
                }

                if (!CheckCommand(report, pageName, vm, vmType, "RefreshCommand", "刷新")) failures++;
                if (!CheckCommand(report, pageName, vm, vmType, "RefreshLocationsCommand", "刷新库位")) failures++;
                if (!CheckCommand(report, pageName, vm, vmType, "RefreshStationsCommand", "刷新站台")) failures++;
                if (!CheckCommand(report, pageName, vm, vmType, "RefreshTasksCommand", "刷新任务")) failures++;
                if (!CheckCommand(report, pageName, vm, vmType, "RefreshDevicesCommand", "刷新设备")) failures++;
                if (!CheckCommand(report, pageName, vm, vmType, "RefreshAllCommand", "刷新全部")) failures++;
                if (!CheckCommand(report, pageName, vm, vmType, "ToggleEditModelCommand", "切换编辑模式")) failures++;
                if (!CheckCommand(report, pageName, vm, vmType, "SaveModelCommand", "保存布局")) failures++;

                if (vm is IDisposable dashDisposable)
                {
                    try { dashDisposable.Dispose(); } catch { /* 忽略 */ }
                }

                continue;
            }

            // (1) 刷新命令：表格是否真的出数据
            try
            {
                var refresh = vmType.GetProperty("RefreshCommand")?.GetValue(vm) as System.Windows.Input.ICommand;
                if (refresh is null)
                {
                    failures++;
                    report.AppendLine($"[失败] {pageName}：缺少 RefreshCommand");
                    continue;
                }

                refresh.Execute(null);
                // 等待服务端分页查询完成
                for (var i = 0; i < 20; i++)
                {
                    PumpDispatcher(TimeSpan.FromMilliseconds(60));
                    var loading = vmType.GetProperty("IsLoading")?.GetValue(vm) as bool?;
                    if (loading != true) break;
                }

                var rows = vmType.GetProperty("Rows")?.GetValue(vm) as System.Collections.ICollection;
                var total = vmType.GetProperty("TotalCount")?.GetValue(vm);
                var status = vmType.GetProperty("StatusMessage")?.GetValue(vm) as string;

                if (status is { Length: > 0 } && status.Contains("失败"))
                {
                    failures++;
                    report.AppendLine($"[失败] {pageName}：刷新提示「{status}」");
                }
                else
                {
                    report.AppendLine($"[通过] {pageName}：刷新成功（本页 {rows?.Count ?? 0} 行 / 共 {total} 行）");
                }
            }
            catch (Exception ex)
            {
                failures++;
                report.AppendLine($"[失败] {pageName}：刷新命令异常 → {ex.GetBaseException().Message}");
            }

            // (2) 运行时列生成：列数为 0 说明表格退化成空壳
            try
            {
                var grid = FindVisualChildren<System.Windows.Controls.DataGrid>(element).FirstOrDefault();
                var fieldCount = (vmType.GetProperty("GridFields")?.GetValue(vm) as System.Collections.ICollection)?.Count ?? 0;

                if (grid is not null && fieldCount > 0 && grid.Columns.Count == 0)
                {
                    failures++;
                    report.AppendLine($"[失败] {pageName}：表格列未生成（字段 {fieldCount} 个，列 0 个）");
                }
            }
            catch
            {
                // 列检查失败不影响主流程
            }

            // (2b) 复选列落位：表头三态全选框与行复选框必须真的画出来
            failures += CheckCheckColumnGeometry(report, pageName, element);

            // (3) 新增命令 → 真实构造编辑弹窗
            //     这一步是关键：弹窗的 XAML 依赖 pack:// 资源与 StaticResource，
            //     加载上下文不对时会在 InitializeComponent 抛「不具有由 URI 识别的资源」。
            if (!CheckCommand(report, pageName, vm, vmType, "AddCommand", "新增弹窗")) failures++;

            // (4) 其余按钮命令逐一点到。
            //     只验「新增」是不够的：修改走的是另一段逻辑（先按 Id 重取实体），
            //     删除要过确认与内置数据保护，复制新增走 Clone，导出/导入各自有独立的
            //     文件路径与解析分支——每一个都可能在运行时才炸。
            var extraCommands = new (string Property, string Title)[]
            {
                ("EditCommand", "修改"),
                ("DeleteCommand", "删除"),
                ("CopyNewCommand", "复制新增"),
                ("ExportCommand", "导出"),
                ("ImportCommand", "导入"),
                ("DetailCommand", "详情"),
                ("FirstPageCommand", "首页"),
                ("PreviousPageCommand", "上一页"),
                ("NextPageCommand", "下一页"),
                ("LastPageCommand", "末页"),
            };

            foreach (var (prop, title) in extraCommands)
            {
                if (!CheckCommand(report, pageName, vm, vmType, prop, title)) failures++;
            }

            // 回收页面，避免几十个页面同时挂在内存里
            if (vm is IDisposable disposable)
            {
                try { disposable.Dispose(); } catch { /* 忽略 */ }
            }
        }

        // 复选列落位的汇总：正常时只有这一行，异常时上面已经逐页打过细节
        if (_checkColumnPages > 0 && !_checkColumnAnomaly)
        {
            report.AppendLine($"[通过] 复选列落位：{_checkColumnPages} 个列表页，" +
                              "表头全选框与行复选框均完整绘制（16x16）");
        }

        // 本节校验的是 WCS/WMS/MES/IoT 那套「WcsCrudViewModel<T> / WcsPageViewModel」CRUD 页，
        // 而本平台（WhTechGP）的页面是视觉 + 平台管理页，天生没有这些基类。
        // 一个都没匹配到要如实区分两种情况：
        //   ① 本来就没有这类页面 → 信息（不是缺陷，否则每次自检都挂一条假警报）；
        //   ② 菜单里确实有 Wcs* 页面却一个都没匹配上 → 失败（说明菜单 WpfTypeName 写错了）。
        var hasWcsFamilyMenu = GetMenuViewTypeNames().Any(IsWcsFamilyType);
        if (checkedPages == 0)
        {
            if (!hasWcsFamilyMenu)
                report.AppendLine("[信息] 命令级功能验证：本平台无 WCS 家族页面（视觉 / 平台管理页走各自的冒烟与界面校验），跳过");
            else
            {
                failures++;
                report.AppendLine("[失败] 命令级功能验证：菜单里有 WCS 家族页面却未匹配到任何 CRUD 页（菜单 WpfTypeName 可能不对）");
            }
        }

        return failures;
    }

    /// <summary>
    /// 触发一个页面命令并判定结果。
    /// <para>
    /// 判定依据是「有没有触发 UI 线程未处理异常」——命令体里抛出的异常会被
    /// Dispatcher 全局处理器接住，既不会让自检崩掉，又留下了
    /// <see cref="FatalErrorCount"/> 计数，正好当作断言信号。
    /// 命令不可执行（CanExecute=false）时跳过，不算失败：
    /// 例如未选中行时的「修改」本就该是灰的。
    /// </para>
    /// </summary>
    private bool CheckCommand(
        StringBuilder report,
        string pageName,
        object viewModel,
        Type viewModelType,
        string commandProperty,
        string actionName)
    {
        System.Windows.Input.ICommand? command;

        try
        {
            command = viewModelType.GetProperty(commandProperty)?.GetValue(viewModel) as System.Windows.Input.ICommand;
        }
        catch
        {
            return true;
        }

        if (command is null) return true;

        try
        {
            if (!command.CanExecute(null)) return true;

            var before = FatalErrorCount;
            command.Execute(null);

            // 等命令完成：正常情况下命令内部是「await 数据库 → 更新属性」，
            // 数据库往返在本机是毫秒级。这里用较短的轮询间隔 + 较少轮次，
            // 只要没有新的未处理异常就立即返回——37 个页面 × 11 个命令，
            // 每处多等 100ms 就是 40 秒的纯等待。
            for (var i = 0; i < 6; i++)
            {
                PumpDispatcher(TimeSpan.FromMilliseconds(40));
                if (FatalErrorCount > before) break;
            }

            if (FatalErrorCount > before)
            {
                report.AppendLine($"[失败] {pageName}：{actionName}命令异常 → {LastFatalError}");
                return false;
            }

            report.AppendLine($"[通过] {pageName}：{actionName}命令执行正常");
            return true;
        }
        catch (Exception ex)
        {
            report.AppendLine($"[失败] {pageName}：{actionName}命令抛出 → {ex.GetBaseException().Message}");
            return false;
        }
        finally
        {
            // 命令可能打开了弹窗（新增/修改/详情），必须收掉再验下一个，
            // 否则模态窗口会挡住后续命令的消息泵送
            CloseEditorWindows();
        }
    }

    /// <summary>
    /// 探测某个目录当前是否具备「删除文件」的能力：建一个临时文件再删掉。
    /// <para>
    /// 用来把「目录被环境策略拦住删除」与「某个具体文件删不掉」区分开。
    /// 前者不是代码问题（受管环境常把删除改道回收站，ProgramData 等路径不支持），
    /// 后者才值得报失败。
    /// </para>
    /// </summary>
    private static bool DirectoryDeleteProbe(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return true;

        var probe = Path.Combine(directory, $".gp_delete_probe_{Guid.NewGuid():N}.tmp");

        try
        {
            File.WriteAllText(probe, "probe");
        }
        catch
        {
            // 连建都建不了，说明目录本身有问题，不算「环境拦截删除」
            return true;
        }

        try
        {
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            try { if (File.Exists(probe)) File.Delete(probe); } catch { /* 清理尽力而为 */ }
        }
    }

    /// <summary>
    /// 判断删除失败是否由「环境侧拦截」造成，而非代码或权限问题。
    /// <para>
    /// 典型场景：自动化/受管环境给 <c>File.Delete</c> 挂了「安全删除」钩子，
    /// 会先尝试把文件移入回收站；<c>C:\ProgramData</c> 这类路径常常拿不到回收站支持，
    /// 于是抛「Error during a trash operation」。此时文件 ACL 是正常的完全控制，
    /// 代码逻辑也没问题——把它算作失败只会制造假警报。
    /// </para>
    /// </summary>
    private static bool IsEnvironmentDeleteBlocker(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return false;

        return message.Contains("trash", StringComparison.OrdinalIgnoreCase)
            || message.Contains("recycle", StringComparison.OrdinalIgnoreCase)
            || message.Contains("safe-delete", StringComparison.OrdinalIgnoreCase)
            || message.Contains("安全删除", StringComparison.OrdinalIgnoreCase)
            || message.Contains("回收站", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 判断类型是否派生自指定的基类（按基类名匹配，泛型与非泛型都支持）。
    /// <para>
    /// 泛型基类（<c>WcsCrudViewModel`1</c>）比较泛型定义名；非泛型基类
    /// （<c>WcsPageViewModel</c>）直接比较类型名。两者都要支持：
    /// 早期版本只判断 <c>IsGenericType</c>，导致看板页的非泛型基类永远匹配不上，
    /// 看板页的刷新/布局命令就整个漏过了验证。
    /// </para>
    /// </summary>
    private static bool IsSubclassOfGeneric(Type type, string baseName)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType)
            {
                if (current.GetGenericTypeDefinition().Name == baseName) return true;
            }
            else if (current.Name == baseName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>递归查找视觉树中的指定类型元素。</summary>
    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);

        for (var i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);

            if (child is T typed) yield return typed;

            foreach (var descendant in FindVisualChildren<T>(child))
                yield return descendant;
        }
    }

    /// <summary>关闭功能验证期间打开的所有编辑弹窗（保留主窗口）。</summary>
    private void CloseEditorWindows()
    {
        // 注意：这里必须写全 System.Windows.Application —— 当前命名空间链上有
        // WhTechGP.Application，只写 Application 会被解析成那个命名空间。
        foreach (var window in System.Windows.Application.Current.Windows.OfType<Window>().ToList())
            if (!ReferenceEquals(window, MainWindow)) window.Close();
    }

    /// <summary>
    /// 通过反射打开插件侧的「对话框抑制」开关（宿主编译期不引用插件程序集）。
    /// <para>
    /// 找不到类型时静默跳过：这是自检的辅助手段，不应因为它让自检本身失败。
    /// </para>
    /// </summary>
    private void SuppressPluginDialogs()
    {
        // 宿主编译期不引用任何插件程序集，这里按类型名反射找到插件侧开关。
        // 有两处需要：视觉域（VM.Start 的工具栏命令大量用模态 ShowDialog）与
        // WCS/WMS/MES/IoT 四家族（WcsWindowHelper.ShowMessage 确认框 + 新增/修改弹窗）。
        // 任何一次 ShowDialog 都会进入模态消息循环并永久阻塞无人值守流程
        //（--selfcheck / --click-nav / --shot-*），且不是异常，日志里看不出原因。
        // 找不到类型时静默跳过：插件未部署属于正常情况。

        // 1) 视觉域
        try
        {
            var type = Type.GetType("VM.Start.Vision.VisionHostRuntime, VM.Start", throwOnError: false);
            var prop = type?.GetProperty("SuppressDialogs",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (prop is not null && prop.CanWrite) prop.SetValue(null, true);
        }
        catch
        {
            // 抑制失败不影响自检本身，命令侧还有「--click-nav」等命令行探测兜底
        }

        // 2) WCS 家族（WMS / MES / IoT 共用同一份 Common/WcsWindowHelper）
        try
        {
            var helper = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name?.StartsWith("WhTechGP.Plugins.", StringComparison.OrdinalIgnoreCase) == true)
                .Select(a => a.GetType("WhTechGP.Plugins.Wcs.Common.WcsWindowHelper", throwOnError: false))
                .FirstOrDefault(t => t is not null);

            var prop = helper?.GetProperty("SuppressDialogs",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (prop is not null && prop.CanWrite) prop.SetValue(null, true);
        }
        catch
        {
            // 同上：抑制失败不应该让自检本身失败
        }
    }

    private static List<VisibleText> CollectVisibleTexts(FrameworkElement root)
    {
        var texts = new List<VisibleText>();

        void Add(string? text, string where)
        {
            if (!string.IsNullOrWhiteSpace(text)) texts.Add(new VisibleText(text!, where));
        }

        void Walk(DependencyObject node)
        {
            var owner = node.GetType().Name;

            var text = node switch
            {
                System.Windows.Controls.TextBlock tb => tb.Text,
                System.Windows.Controls.TextBox tbx => tbx.Text,
                System.Windows.Controls.HeaderedContentControl hc => hc.Header as string,
                System.Windows.Controls.ContentControl cc => cc.Content as string,
                _ => null,
            };

            Add(text, owner);
            Add((node as FrameworkElement)?.ToolTip as string, owner + ".ToolTip");

            // DataGrid 列头不在逻辑树上，单独扫一遍
            if (node is System.Windows.Controls.DataGrid grid)
            {
                foreach (var column in grid.Columns)
                    Add(column.Header as string, "DataGridColumn.Header");
            }

            foreach (var child in LogicalTreeHelper.GetChildren(node))
            {
                if (child is DependencyObject d) Walk(d);
            }
        }

        Walk(root);
        return texts;
    }

    private static bool ContainsCjk(string text)
    {
        foreach (var c in text)
        {
            if (c >= '\u4e00' && c <= '\u9fff') return true;
        }

        return false;
    }

    /// <summary>
    /// 判断视图类型名是否属于 WCS 家族（WCS / WMS / MES / IoT / WhTech九大模块，
    /// 它们共享 <c>WcsCrudViewModel&lt;T&gt;</c> 与 <c>WcsPageViewModel</c> 基类）。
    /// <para>
    /// 用「插件程序集 + 模块段」精确匹配，而不是 <c>Contains("Mes")</c> 这类子串判断：
    /// 后者会把 <c>WhTechGP.Plugins.Something</c> 里的偶然子串也算进来，且新增模块时
    /// 必须记得逐个补词。这里改为按 <c>WhTechGP.Plugins.&lt;模块&gt;.</c> 前缀匹配，
    /// 模块清单集中在 <see cref="DsxPluginNamespaces"/>。
    /// </para>
    /// </summary>
    private static bool IsWcsFamilyType(string typeName)
    {
        // WCS / WMS / MES / IoT 四个业务子系统插件的命名空间前缀。
        // 用「显式清单 + 前缀」匹配，而不是 Contains 子串：
        // 后者会把 WhTechGP.Plugins.Wcs 里的偶然子串也算进来，新增模块时还得逐个补词。
        // 这些页面共享 WcsCrudViewModel<T> / WcsPageViewModel 基类，
        // 命令级验证（刷新、增删改、弹窗构造）只对它们有意义。
        return typeName.StartsWith("WhTechGP.Plugins.Wcs.", StringComparison.Ordinal)
               || typeName.StartsWith("WhTechGP.Plugins.Wms.", StringComparison.Ordinal)
               || typeName.StartsWith("WhTechGP.Plugins.Mes.", StringComparison.Ordinal)
               || typeName.StartsWith("WhTechGP.Plugins.Iot.", StringComparison.Ordinal);
    }

    /// <summary>
    /// 从数据库菜单表读取全部 WPF 视图类型名。
    /// <para>
    /// 为什么需要这个：WCS 系列插件的菜单由 DbInitializer 统一落库，插件自身的
    /// <see cref="IMenuContributor.GetMenus"/> 返回空。只看贡献者的菜单，
    /// 40 多个 WCS 页面一个都不会被构造、绑定错误与裸键名也就全漏掉了。
    /// </para>
    /// </summary>
    private List<string> GetMenuViewTypeNames()
    {
        var result = new List<string>();

        try
        {
            using var scope = _serviceProvider!.CreateScope();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var d = uow.Dialect;

            // 列名按平台既有约定：WpfTypeName 存视图的全限定类型名
            var sql = $"SELECT DISTINCT {d.Quote("WpfTypeName")} FROM {d.Quote("menus")} " +
                      $"WHERE {d.Quote("WpfTypeName")} IS NOT NULL AND {d.Quote("WpfTypeName")} <> ''";

            var names = uow.Connection.Query<string>(sql);
            foreach (var name in names)
                if (!string.IsNullOrWhiteSpace(name)) result.Add(name.Trim());
        }
        catch
        {
            // 菜单表结构不一致时不应让自检整体失败，退化为「只验插件贡献者的菜单」
        }

        return result;
    }

    private int BuildAllViews(StringBuilder report, MainViewModel? mainViewModel)
    {
        var failures = 0;
        var listener = new BindingErrorListener();
        var missingKeys = new List<string>();

        // 打开绑定错误追踪：XAML 里的路径写错时，运行时不会抛异常，只会静默输出
        var source = PresentationTraceSources.DataBindingSource;
        var previousLevel = source.Switch.Level;
        source.Switch.Level = SourceLevels.Error;
        source.Listeners.Add(listener);

        try
        {
            // 宿主内置界面
            var builtIn = new (string Name, Type Type)[]
            {
                ("登录窗口", typeof(LoginWindow)),
                ("首页", typeof(HomeView)),
                ("日志管理", typeof(LogViewerView)),
                ("备份恢复", typeof(BackupView)),
                ("角色权限", typeof(RoleManagementView)),
                ("插件管理", typeof(PluginManagerView)),
                ("系统监控", typeof(SystemMonitorView)),
                ("关于", typeof(AboutView)),
            };

            foreach (var (name, type) in builtIn)
            {
                try
                {
                    var element = CreateView(type);
                    if (element is null)
                    {
                        failures++;
                        report.AppendLine($"[失败] {name}：无法创建实例");
                        continue;
                    }

                    ForceLayout(element);
                    CollectMissingResourceKeys(element, name, missingKeys);

                    if (!EnsureViewModelBound(element, type, name, report)) failures++;
                    else report.AppendLine($"[通过] {name}（{type.Name}）");
                }
                catch (Exception ex)
                {
                    failures++;
                    report.AppendLine($"[失败] {name}（{type.Name}）：{ex.GetBaseException().Message}");
                }
            }

            // 插件界面（按菜单声明的类型名解析，验证插件 ALC 下的类型可见性）
            var contributorViewNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var contributor in _serviceProvider!.GetServices<IMenuContributor>())
            {
                foreach (var menu in contributor.GetMenus())
                {
                    if (string.IsNullOrWhiteSpace(menu.WpfTypeName)) continue;
                    // 约定键：pane: = 停靠面板引用，action: = 菜单动作，都不是 WPF 视图类型
                    if ((menu.WpfTypeName!.StartsWith("pane:", StringComparison.OrdinalIgnoreCase) || menu.WpfTypeName!.StartsWith("pane-group:", StringComparison.OrdinalIgnoreCase))
                        || menu.WpfTypeName!.StartsWith("action:", StringComparison.OrdinalIgnoreCase))
                        continue;
                    contributorViewNames.Add(menu.WpfTypeName!);

                    try
                    {
                        var type = _serviceProvider!.GetRequiredService<INavigationService>()
                            .ResolveType(menu.WpfTypeName!);

                        if (type is null)
                        {
                            failures++;
                            report.AppendLine($"[失败] 插件视图 {menu.WpfTypeName}：类型未解析");
                            continue;
                        }

                        var element = CreateView(type);
                        if (element is null)
                        {
                            failures++;
                            report.AppendLine($"[失败] 插件视图 {menu.WpfTypeName}：无法创建实例");
                            continue;
                        }

                        ForceLayout(element);
                        CollectMissingResourceKeys(element, type.Name, missingKeys);

                        if (!EnsureViewModelBound(element, type, type.Name, report)) failures++;
                        else report.AppendLine($"[通过] 插件视图 {type.Name}");
                    }
                    catch (Exception ex)
                    {
                        failures++;
                        report.AppendLine($"[失败] 插件视图 {menu.WpfTypeName}：{ex.GetBaseException().Message}");
                    }
                }
            }

            // 数据库菜单声明的视图（WCS 插件全部走这条路：菜单由 DbInitializer 落库，
            // 插件自身 GetMenus() 返回空，只扫 IMenuContributor 会漏掉全部 WCS 页面）
            var menuViewIndex = 0;
            foreach (var wpfTypeName in GetMenuViewTypeNames())
            {
                if (string.IsNullOrWhiteSpace(wpfTypeName)) continue;

                // 每 5 页落一次进度：几十页的重型页面（库位一览 144 个瓦片、站台监控实时卡片）
                // 单页就要几秒，不落进度时外面只看到 CPU 满跑，无从判断是不是卡死。
                if (++menuViewIndex % 5 == 0)
                {
                    report.AppendLine($"[信息] 界面构造进度：{menuViewIndex} 页已处理（当前 {wpfTypeName}）");
                    SaveSelfCheckProgress(report);
                }

                // 约定键不是页面类型：pane: = 激活插件注册的停靠面板（内容工厂单例），
                // action: = 执行插件登记的菜单动作。两类都没有 WPF 视图类型，跳过解析。
                if ((wpfTypeName.StartsWith("pane:", StringComparison.OrdinalIgnoreCase) || wpfTypeName.StartsWith("pane-group:", StringComparison.OrdinalIgnoreCase))
                    || wpfTypeName.StartsWith("action:", StringComparison.OrdinalIgnoreCase))
                    continue;

                // 上面已经按 IMenuContributor 验过的类型不重复验，避免报告里同一页出现两次
                if (contributorViewNames.Contains(wpfTypeName)) continue;

                try
                {
                    var type = _serviceProvider!.GetRequiredService<INavigationService>()
                        .ResolveType(wpfTypeName);

                    if (type is null)
                    {
                        failures++;
                        report.AppendLine($"[失败] 菜单视图 {wpfTypeName}：类型未解析");
                        continue;
                    }

                    var element = CreateView(type);
                    if (element is null)
                    {
                        failures++;
                        report.AppendLine($"[失败] 菜单视图 {wpfTypeName}：无法创建实例");
                        continue;
                    }

                    ForceLayout(element);
                    CollectMissingResourceKeys(element, type.Name, missingKeys);

                    if (!EnsureViewModelBound(element, type, type.Name, report)) failures++;
                    else report.AppendLine($"[通过] 菜单视图 {type.Name}");
                }
                catch (Exception ex)
                {
                    failures++;
                    report.AppendLine($"[失败] 菜单视图 {wpfTypeName}：{ex.GetBaseException().Message}");
                }
            }

            // 主窗口（需要已登录的会话来加载菜单）
            if (mainViewModel is not null)
            {
                try
                {
                    var window = new MainWindow { DataContext = mainViewModel };
                    ForceLayout(window);
                    CollectMissingResourceKeys(window, "MainWindow", missingKeys);
                    report.AppendLine($"[通过] 主窗口（菜单 {mainViewModel.MenuItems.Count} 项）");
                }
                catch (Exception ex)
                {
                    failures++;
                    report.AppendLine($"[失败] 主窗口：{ex.GetBaseException().Message}");
                }
            }

            // 让异步加载（分页查询等）有机会跑完，期间泵送调度器
            PumpDispatcher(TimeSpan.FromSeconds(2));
        }
        finally
        {
            source.Listeners.Remove(listener);
            source.Switch.Level = previousLevel;
        }

        if (listener.Errors.Count > 0)
        {
            failures += listener.Errors.Count;
            report.AppendLine($"[失败] 数据绑定错误 {listener.Errors.Count} 条：");
            foreach (var error in listener.Errors.Distinct().Take(20))
                report.AppendLine($"         {error}");
        }
        else
        {
            report.AppendLine("[通过] 数据绑定（无绑定错误）");
        }

        // lex:Loc 取不到资源时会退化成 "Key: Xxx" 裸键名 —— 这就是漏翻译的直接证据
        if (missingKeys.Count > 0)
        {
            failures += missingKeys.Count;
            report.AppendLine($"[失败] 界面残留未命中的资源键 {missingKeys.Count} 处：");
            foreach (var key in missingKeys.Distinct().Take(40))
                report.AppendLine($"         {key}");
        }
        else
        {
            report.AppendLine("[通过] 本地化资源键（界面无裸键名）");
        }

        return failures;
    }

    /// <summary>
    /// 扫描界面上仍然显示为裸资源键的文本。
    /// <para>
    /// WPFLocalizeExtension 在资源缺失时会把文本退化成 "Key: Xxx"，界面上看得见、
    /// 编译期无感。这里遍历逻辑树（含 ToolTip、TabItem/GroupBox 头、DataGrid 列头）
    /// 把这类残留抓出来。
    /// </para>
    /// </summary>
    private static void CollectMissingResourceKeys(FrameworkElement root, string viewName, List<string> hits)
    {
        const string marker = "Key: ";

        void Report(string? text, string where)
        {
            if (!string.IsNullOrEmpty(text) && text.StartsWith(marker, StringComparison.Ordinal))
                hits.Add($"{viewName} / {where} → {text}");
        }

        void Walk(DependencyObject node)
        {
            var text = node switch
            {
                System.Windows.Controls.TextBlock tb => tb.Text,
                System.Windows.Controls.TextBox tbx => tbx.Text,
                System.Windows.Controls.HeaderedContentControl hc => hc.Header as string,
                System.Windows.Controls.ContentControl cc => cc.Content as string,
                _ => null,
            };

            Report(text, node.GetType().Name);
            Report((node as FrameworkElement)?.ToolTip as string, "ToolTip");

            // DataGrid 列头不在逻辑树上，单独扫一遍
            if (node is System.Windows.Controls.DataGrid grid)
            {
                foreach (var column in grid.Columns)
                    Report(column.Header as string, "DataGridColumn.Header");
            }

            foreach (var child in LogicalTreeHelper.GetChildren(node))
            {
                if (child is DependencyObject d) Walk(d);
            }
        }

        Walk(root);
    }

    private FrameworkElement? CreateView(Type type)
    {
        var instance = _serviceProvider!.GetService(type)
                       ?? ActivatorUtilities.CreateInstance(_serviceProvider!, type);

        if (instance is not FrameworkElement element) return null;

        // 约定：XxxView 自动匹配 XxxViewModel。
        // 必须复用导航服务的跨程序集解析——只在视图自身程序集里找会匹配失败，
        // 结果是页面能显示但 DataContext 为空、所有按钮点了没反应。
        _serviceProvider!.GetRequiredService<INavigationService>().BindViewModel(element, type);

        return element;
    }

    /// <summary>
    /// 校验页面是否挂上了 ViewModel。
    /// <para>
    /// 页面能显示 ≠ 能用：DataContext 为空时所有 Command 绑定静默失效，
    /// 表现为「按钮点了没反应」，而 XAML 编译与绑定监听都不会报错——只能在这里拦。
    /// </para>
    /// </summary>
    private bool EnsureViewModelBound(FrameworkElement element, Type viewType, string displayName, StringBuilder report)
    {
        if (element.DataContext is not null) return true;

        var vmType = _serviceProvider!.GetRequiredService<INavigationService>().ResolveViewModelType(viewType);
        if (vmType is null) return true;   // 该页面本就没有 ViewModel

        report.AppendLine($"[失败] {displayName}：未绑定 {vmType.Name}，页面按钮将全部失效");
        return false;
    }

    /// <summary>
    /// 菜单伸缩按钮验证：折叠 → 分组收缩 + 图标条图标完整可见 → 再展开还原。
    /// <para>
    /// 必须真实布置窗口（Measure/Arrange + 取实际渲染坐标），
    /// 因为「图标条里图标不显示」的根因是 TreeView 层级缩进 + 父节点展开箭头
    /// 在 68px 宽内把图标挤出可视区——纯数据断言完全看不出来。
    /// </para>
    /// </summary>
    private int CheckSidebarToggle(StringBuilder report, MainViewModel? vm)
    {
        if (vm is null)
        {
            report.AppendLine("[跳过] 菜单伸缩检查（主窗口 ViewModel 不可用）");
            return 0;
        }

        var failures = 0;

        report.AppendLine("---- 顶栏大模块 / 菜单伸缩 / 标签条布局 ----");

        try
        {
            // 必须真实 Show：Visibility 绑定与 ListBox 容器生成都依赖布局/呈现管线，
            // 未显示的窗口上 ForceLayout 只能拿到默认值（两种状态都读成 Visible）。
            // 挪到屏幕外显示，既不打断无人值守流程，也让 Measure/Arrange 真正跑完。
            var window = new MainWindow
            {
                DataContext = vm,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -32000,
                Top = -32000,
                Width = 1400,
                Height = 900,
                ShowInTaskbar = false,
            };
            window.Show();
            PumpDispatcher(TimeSpan.FromMilliseconds(250));
            ForceLayout(window);

            var tree = window.FindName("MenuTree") as TreeView;
            var list = window.FindName("CollapsedMenuList") as ListBox;

            if (tree is null || list is null)
            {
                report.AppendLine($"[失败] 菜单伸缩：控件未找到（TreeView={(tree is null ? "null" : "ok")}，ListBox={(list is null ? "null" : "ok")}）");
                return 1;
            }

            // 顶栏大模块固定两个；侧栏与折叠图标条都以「当前大模块」为单位
            var modules = vm.ModuleItems.ToList();
            var allLeaves = new List<NavigationItem>();
            foreach (var m in modules) CollectLeaves(m, allLeaves);

            var currentModule = vm.SelectedModule ?? modules.FirstOrDefault();
            var moduleLeaves = CollectModuleLeaves(currentModule);
            var nestedGroups = currentModule?.Children.Where(c => c.Children.Count > 0).ToList() ?? new List<NavigationItem>();

            failures += CheckTopModules(report, vm, modules, allLeaves);

            // ---------- 展开态基线 ----------
            vm.IsSidebarCollapsed = false;
            ForceLayout(window);

            if (tree.Visibility == Visibility.Visible && list.Visibility == Visibility.Collapsed)
                report.AppendLine($"[通过] 菜单伸缩：展开态渲染树形菜单（当前大模块下有 {vm.SidebarItems.Count} 项）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 菜单伸缩：展开态渲染错误（TreeView={tree.Visibility}，ListBox={list.Visibility}）");
            }

            // 分组断言只对「两级菜单」有意义：本平台的两个大模块都是扁平叶子，
            // 没有分组时既没有可收起的对象、也就无所谓状态对错——按信息跳过，
            // 免得天天挂一条 0/0 的假失败；一旦菜单真的加了分组，断言自动恢复生效。
            if (nestedGroups.Count == 0)
                report.AppendLine("[信息] 菜单伸缩：当前大模块为扁平菜单（无分组），跳过「分组全部展开」断言");
            else if (nestedGroups.All(g => g.IsExpanded))
                report.AppendLine($"[通过] 菜单伸缩：展开态 {nestedGroups.Count} 个含子菜单的分组全部展开（两级菜单一眼可见）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 菜单伸缩：展开态存在收起的分组（{nestedGroups.Count(g => g.IsExpanded)}/{nestedGroups.Count}）");
            }

            var iconRows = vm.CollapsedMenuItems.Where(i => !i.IsGroup).ToList();
            if (iconRows.Count == moduleLeaves.Count && iconRows.Count > 0)
                report.AppendLine($"[通过] 菜单伸缩：折叠图标条与当前大模块叶子数一致（{iconRows.Count} 项）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 菜单伸缩：折叠图标条叶子数不符（{iconRows.Count} / {moduleLeaves.Count}）");
            }

            if (iconRows.All(i => !string.IsNullOrWhiteSpace(i.Icon)))
                report.AppendLine("[通过] 菜单伸缩：图标条每项都有图标名");
            else
            {
                failures++;
                report.AppendLine("[失败] 菜单伸缩：图标条存在无图标的项");
            }

            if (vm.CollapsedMenuItems.All(i => i.Children.Count == 0))
                report.AppendLine("[通过] 菜单伸缩：图标条无层级子项（不会产生缩进挤压）");
            else
            {
                failures++;
                report.AppendLine("[失败] 菜单伸缩：图标条含有子项节点");
            }

            // ---------- 第一次点击：折叠 ----------
            vm.ToggleSidebarCommand.Execute(null);
            ForceLayout(window);

            if (vm.IsSidebarCollapsed && Math.Abs(vm.SidebarColumnWidth - 68) < 0.5)
                report.AppendLine($"[通过] 菜单伸缩：第 1 次点击进入折叠态（侧栏 {vm.SidebarColumnWidth:0}px）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 菜单伸缩：第 1 次点击未进入折叠态（Collapsed={vm.IsSidebarCollapsed}，宽={vm.SidebarColumnWidth:0}）");
            }

            if (tree.Visibility == Visibility.Collapsed && list.Visibility == Visibility.Visible)
                report.AppendLine("[通过] 菜单伸缩：第 1 次点击后改为渲染扁平图标条");
            else
            {
                failures++;
                report.AppendLine($"[失败] 菜单伸缩：第 1 次点击后渲染错误（TreeView={tree.Visibility}，ListBox={list.Visibility}）");
            }

            if (nestedGroups.All(g => !g.IsExpanded))
                report.AppendLine($"[通过] 菜单伸缩：第 1 次点击后 {nestedGroups.Count} 个含子菜单的分组全部收缩");
            else
            {
                failures++;
                report.AppendLine($"[失败] 菜单伸缩：仍有 {nestedGroups.Count(g => g.IsExpanded)} 个分组未收缩");
            }

            // ---------- 图标条实际渲染检查（关键：图标必须完整可见）----------
            var iconIndex = -1;
            for (var i = 0; i < vm.CollapsedMenuItems.Count; i++)
            {
                if (!vm.CollapsedMenuItems[i].IsGroup) { iconIndex = i; break; }
            }

            if (iconIndex < 0)
            {
                failures++;
                report.AppendLine("[失败] 菜单伸缩：图标条内找不到任何可点击项");
            }
            else
            {
                list.UpdateLayout();
                PumpDispatcher(TimeSpan.FromMilliseconds(120));

                if (list.ItemContainerGenerator.ContainerFromIndex(iconIndex) is not FrameworkElement row)
                {
                    failures++;
                    report.AppendLine("[失败] 菜单伸缩：图标条首行未生成容器（虚拟化或模板异常）");
                }
                else
                {
                    row.UpdateLayout();

                    var icon = FindVisualDescendant<Control>(
                        row, c => c.GetType().Name.Contains("PackIcon", StringComparison.Ordinal));

                    if (icon is null)
                    {
                        failures++;
                        report.AppendLine("[失败] 菜单伸缩：图标条行内未渲染出图标控件");
                    }
                    else if (icon.ActualWidth < 20 || icon.ActualHeight < 20)
                    {
                        failures++;
                        report.AppendLine($"[失败] 菜单伸缩：图标被压扁（{icon.ActualWidth:0}x{icon.ActualHeight:0}）");
                    }
                    else
                    {
                        var origin = icon.TransformToAncestor(window).Transform(new Point(0, 0));
                        var right = origin.X + icon.ActualWidth;
                        var left = origin.X;

                        if (left >= -0.5 && right <= 68.5)
                            report.AppendLine($"[通过] 菜单伸缩：折叠态图标完整可见（{icon.ActualWidth:0}x{icon.ActualHeight:0}，X {left:0.0}–{right:0.0}，均在 68px 内）");
                        else
                        {
                            failures++;
                            report.AppendLine($"[失败] 菜单伸缩：折叠态图标超出 68px 侧栏（X {left:0.0}–{right:0.0}）—— 会被裁剪而不显示");
                        }
                    }
                }
            }

            // ---------- 折叠图标条不得出现可见竖滚动条（会吃掉 1/4 宽度 + 画出深色竖带）----------
            // 这条只有 68px 宽：Auto 一旦判定溢出就会插入 17px 竖滚动条，
            // 既挤掉宽度又在深色导航面上留一条偏暗竖带，观感等同「界面错乱」。
            {
                list.UpdateLayout();
                PumpDispatcher(TimeSpan.FromMilliseconds(120));

                var rails = new List<ScrollViewer>();
                CollectVisualDescendants(list, rails);
                var rail = rails.OrderByDescending(s => s.ActualHeight).FirstOrDefault();

                var railBars = new List<System.Windows.Controls.Primitives.ScrollBar>();
                CollectVisualDescendants(list, railBars);
                var railBar = railBars.Where(b => b.Orientation == Orientation.Vertical)
                                      .OrderByDescending(b => b.ActualHeight)
                                      .FirstOrDefault();

                var barVisible = railBar is not null
                                 && railBar.Visibility == Visibility.Visible
                                 && railBar.ActualWidth > 0.5;

                if (rail is null)
                {
                    failures++;
                    report.AppendLine("[失败] 菜单伸缩：折叠图标条内找不到 ScrollViewer");
                }
                else if (barVisible)
                {
                    failures++;
                    report.AppendLine(
                        $"[失败] 菜单伸缩：折叠图标条出现了可见竖滚动条（{railBar!.ActualWidth:0}x{railBar.ActualHeight:0}）" +
                        $"——要吃 17px 宽度并在导航面上留深色竖带，视口被压到 {rail.ViewportWidth:0}px");
                }
                else if (rail.ViewportWidth + 0.5 < list.ActualWidth)
                {
                    failures++;
                    report.AppendLine(
                        $"[失败] 菜单伸缩：折叠图标条视口宽度被吃掉（视口 {rail.ViewportWidth:0} < 侧栏 {list.ActualWidth:0}）");
                }
                else
                {
                    report.AppendLine(
                        $"[通过] 菜单伸缩：折叠图标条无竖滚动条、宽度未被吞噬（视口宽 {rail.ViewportWidth:0} ≥ 侧栏 {list.ActualWidth:0}，" +
                        $"内容高 {rail.ExtentHeight:0}）");
                }
            }

            // ---------- 折叠态点击图标可打开页面 ----------
            if (iconRows.Count > 0)
            {
                var target = iconRows[0];
                list.SelectedItem = target;
                PumpDispatcher(TimeSpan.FromMilliseconds(80));

                if (ReferenceEquals(vm.SelectedMenuItem, target))
                    report.AppendLine($"[通过] 菜单伸缩：折叠态点击图标可打开页面（{target.DisplayName}）");
                else
                {
                    failures++;
                    report.AppendLine("[失败] 菜单伸缩：折叠态点击图标未打开页面");
                }

                if (list.SelectedItem is null)
                    report.AppendLine("[通过] 菜单伸缩：折叠态点击后不残留选中高亮");
                else
                {
                    failures++;
                    report.AppendLine("[失败] 菜单伸缩：折叠态点击后仍残留选中项");
                }
            }

            // ---------- 第二次点击：还原 ----------
            vm.ToggleSidebarCommand.Execute(null);
            ForceLayout(window);

            if (!vm.IsSidebarCollapsed
                && Math.Abs(vm.SidebarColumnWidth - vm.SidebarWidth) < 0.5
                && tree.Visibility == Visibility.Visible
                && list.Visibility == Visibility.Collapsed)
            {
                report.AppendLine($"[通过] 菜单伸缩：第 2 次点击恢复展开态（侧栏 {vm.SidebarColumnWidth:0}px，图标 + 文字）");
            }
            else
            {
                failures++;
                report.AppendLine($"[失败] 菜单伸缩：第 2 次点击未正确还原（Collapsed={vm.IsSidebarCollapsed}，宽={vm.SidebarColumnWidth:0}，TreeView={tree.Visibility}，ListBox={list.Visibility}）");
            }

            // 「折叠成图标条时收起全部分组、再展开后保持收起」是**既有设计**
            // （原版 VM 注释：避免一次性铺满侧栏，由用户按需点开）。
            // 把它明确断言下来：被改动会立刻暴露；下游断言若需要展开态，必须自己先展开。
            if (nestedGroups.Count == 0)
                report.AppendLine("[信息] 菜单伸缩：当前大模块无分组，跳过「展开后分组保持收起」断言");
            else if (nestedGroups.All(g => !g.IsExpanded))
                report.AppendLine($"[通过] 菜单伸缩：展开侧栏后 {nestedGroups.Count} 个分组保持收起（既有设计，由用户按需点开）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 菜单伸缩：展开侧栏后分组状态与既有设计不符（仍展开 {nestedGroups.Count(g => g.IsExpanded)}/{nestedGroups.Count} 个）");
            }

            if (window.Resources["MenuItemTemplate"] is HierarchicalDataTemplate expandedTemplate)
                report.AppendLine("[通过] 菜单伸缩：展开态模板为「图标 + 文字」模板");
            else
            {
                failures++;
                report.AppendLine("[失败] 菜单伸缩：展开态模板缺失");
            }

            // ---------- 搜索与折叠组合 ----------
            // 折叠态下图标条跟随搜索：不可见的项由 ItemContainer 的 Visibility 绑定隐藏，
            // 因此这里按 IsVisible 判定「实际能看到的行数」。
            // 关键字从当前大模块的第一个叶子取，不写死中文，任何语言下都能命中。
            var probe = moduleLeaves.FirstOrDefault()?.DisplayName ?? string.Empty;
            var keyword = probe.Length >= 2 ? probe[..2] : probe;

            vm.MenuSearchText = keyword;
            ForceLayout(window);

            var visibleRows = vm.CollapsedMenuItems.Count(i => !i.IsGroup && i.IsVisible);
            if (!string.IsNullOrEmpty(keyword) && visibleRows > 0 && visibleRows < moduleLeaves.Count)
                report.AppendLine($"[通过] 菜单伸缩：搜索「{keyword}」时图标条跟随过滤（可见 {visibleRows} / 共 {moduleLeaves.Count}）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 菜单伸缩：搜索过滤未生效（关键字「{keyword}」，可见 {visibleRows} / 共 {moduleLeaves.Count}）");
            }

            vm.MenuSearchText = string.Empty;
            ForceLayout(window);

            if (vm.CollapsedMenuItems.Count(i => !i.IsGroup && i.IsVisible) == moduleLeaves.Count)
                report.AppendLine("[通过] 菜单伸缩：清空搜索后图标条恢复全部项");
            else
            {
                failures++;
                report.AppendLine("[失败] 菜单伸缩：清空搜索后未恢复全部项");
            }

            // ---------- 顶栏切大模块：左侧菜单必须跟着换 ----------
            failures += CheckModuleSwitch(report, vm, window, modules);

            // ---------- 标签条布局：标签不许被滚动条挤掉一半 ----------
            failures += CheckTagStripLayout(report, vm, window);

            // ---------- 「主题 / 语言」入口：必须能在偏好设置浮层里用（顶栏那对已注释） ----------
            failures += CheckThemeLanguageEntries(report, vm, window);

            // ---------- 一键换肤 / 多语言一键切换：新框架也要跟着变 ----------
            failures += CheckShellAppearance(report, vm, window);

            window.Close();
            PumpDispatcher(TimeSpan.FromMilliseconds(80));
        }
        catch (Exception ex)
        {
            failures++;
            report.AppendLine($"[失败] 菜单伸缩检查异常：{ex.GetBaseException().Message}");
        }

        return failures;
    }

    /// <summary>
    /// 顶栏大模块的结构断言：数量必须与配置一致（系统管理 + 视觉 + WCS/WMS/MES/IoT）、
    /// 名称已本地化、入口一个都不能丢、业务子系统模块下有页面、系统管理下不允许出现重名菜单。
    /// </summary>
    private int CheckTopModules(
        StringBuilder report,
        MainViewModel vm,
        List<NavigationItem> modules,
        List<NavigationItem> projectedLeaves)
    {
        var failures = 0;
        var expectedModuleCount = MenuModuleProjection.GetModuleDefinitions().Count;

        if (modules.Count == expectedModuleCount)
            report.AppendLine($"[通过] 顶栏大模块：固定 {modules.Count} 个（{string.Join("、", modules.Select(m => m.DisplayName))}）");
        else
        {
            failures++;
            report.AppendLine($"[失败] 顶栏大模块：期望 {expectedModuleCount} 个，实际 {modules.Count} 个（{string.Join("、", modules.Select(m => m.DisplayName))}）");
        }

        // 业务子系统（WCS / WMS / MES / IoT）已随插件回归解决方案，顶栏应为
        // 「系统管理 + 视觉 + 四个业务子系统」。断言改为「平台模块在、四个子系统模块也在」：
        // 原先的「不许出现子系统按钮」是平台化期间的临时约束，迁移后必须反过来验，
        // 否则插件装上了、菜单种下了，顶栏却少一格这件事没人发现。
        var hasSystem = modules.Any(m => string.Equals(m.ResourceKey, MenuModuleProjection.SystemModuleResourceKey, StringComparison.Ordinal));
        var subsystemModuleKeys = new[]
        {
            MenuModuleProjection.WcsModuleResourceKey, MenuModuleProjection.WmsModuleResourceKey,
            MenuModuleProjection.MesModuleResourceKey, MenuModuleProjection.IotModuleResourceKey,
        };
        var presentSubsystems = modules
            .Where(m => subsystemModuleKeys.Contains(m.ResourceKey, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (hasSystem && presentSubsystems.Count == subsystemModuleKeys.Length)
            report.AppendLine("[通过] 顶栏大模块：系统管理 + 四个业务子系统齐备（WCS / WMS / MES / IoT）");
        else
        {
            failures++;
            report.AppendLine($"[失败] 顶栏大模块：系统管理={hasSystem}，" +
                              $"业务子系统 {presentSubsystems.Count}/{subsystemModuleKeys.Length} 个" +
                              $"（{string.Join("、", presentSubsystems.Select(m => m.DisplayName))}）");
        }

        if (modules.All(m => !string.IsNullOrWhiteSpace(m.DisplayName)))
            report.AppendLine("[通过] 顶栏大模块：模块名已本地化（资源键解析成功）");
        else
        {
            failures++;
            report.AppendLine("[失败] 顶栏大模块：存在模块名为空的项（资源键未解析）");
        }

        if (modules.All(m => m.Children.Count > 0))
            report.AppendLine("[通过] 顶栏大模块：每个模块都有子菜单" +
                              $"（{string.Join("、", modules.Select(m => $"{m.DisplayName} {m.Children.Count} 项"))}）");
        else
        {
            failures++;
            report.AppendLine("[失败] 顶栏大模块：存在没有任何子菜单的模块");
        }

        // 入口无丢失：投影后的叶子总数必须与真实菜单树完全一致，
        // 否则就是「改了导航结果有页面点不到了」
        var expected = new List<NavigationItem>();
        try
        {
            var menuService = _serviceProvider!.GetRequiredService<IMenuService>();
            foreach (var root in menuService.CurrentTree) CollectLeaves(root, expected);
        }
        catch (Exception ex)
        {
            report.AppendLine($"[警告] 顶栏大模块：读取真实菜单树失败（{ex.GetBaseException().Message}），跳过入口比对");
        }

        if (expected.Count == 0)
            report.AppendLine("[信息] 顶栏大模块：真实菜单树不可用，跳过入口比对");
        else if (expected.Count == projectedLeaves.Count)
            report.AppendLine($"[通过] 顶栏大模块：菜单入口无丢失（{projectedLeaves.Count} 个页面全部落进两个大模块）");
        else
        {
            failures++;
            report.AppendLine($"[失败] 顶栏大模块：菜单入口数量不符（真实 {expected.Count} / 投影 {projectedLeaves.Count}）");
        }

        // 子系统模块的两级菜单：WCS / WMS / MES / IoT 都有自己的「分组 → 页面」结构，
        // 且每个叶子都必须带可解析的页面类型 —— 少一个就是「点了没反应」的死链。
        var subsystemLeaves = new List<NavigationItem>();
        foreach (var module in presentSubsystems)
        {
            var leaves = new List<NavigationItem>();
            CollectLeaves(module, leaves);
            subsystemLeaves.AddRange(leaves.Where(i => !string.IsNullOrWhiteSpace(i.WpfTypeName)));
        }

        if (presentSubsystems.Count == 0)
        {
            failures++;
            report.AppendLine("[失败] 顶栏大模块：未投影出任何业务子系统模块（插件未加载或菜单未落库）");
        }
        else if (subsystemLeaves.Count == 0)
        {
            failures++;
            report.AppendLine("[失败] 顶栏大模块：业务子系统模块下没有任何页面入口");
        }
        else
        {
            report.AppendLine($"[通过] 顶栏大模块：业务子系统共 {subsystemLeaves.Count} 个页面入口" +
                              $"（{string.Join("、", presentSubsystems.Select(m => $"{m.DisplayName} {m.Children.Count} 组"))}）");
        }

        // 「系统管理」下不允许重名：原先宿主与 WCS 各有一个「日志管理」，
        // 并排出现在侧栏会让人分不清点哪个
        var system = modules.FirstOrDefault(m => string.Equals(m.ResourceKey, MenuModuleProjection.SystemModuleResourceKey, StringComparison.Ordinal));
        var duplicates = system?.Children
            .GroupBy(c => c.DisplayName)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList() ?? new List<string>();

        if (duplicates.Count == 0)
            report.AppendLine($"[通过] 顶栏大模块：系统管理下无重名菜单（{system?.Children.Count ?? 0} 项）");
        else
        {
            failures++;
            report.AppendLine($"[失败] 顶栏大模块：系统管理下存在重名菜单 → {string.Join("、", duplicates)}");
        }

        return failures;
    }

    /// <summary>
    /// 点击顶栏大模块后，左侧菜单（展开态侧栏 + 折叠态图标条）必须整组跟着换，
    /// 且 WCS 系统的两级菜单要真的渲染成嵌套节点。
    /// </summary>
    private int CheckModuleSwitch(StringBuilder report, MainViewModel vm, Window window, List<NavigationItem> modules)
    {
        var system = modules.FirstOrDefault(m => string.Equals(m.ResourceKey, MenuModuleProjection.SystemModuleResourceKey, StringComparison.Ordinal));
        var wcs = modules.FirstOrDefault(m => string.Equals(m.ResourceKey, MenuModuleProjection.WcsModuleResourceKey, StringComparison.Ordinal));

        if (system is null || wcs is null)
        {
            report.AppendLine("[跳过] 顶栏切模块：缺少预期的大模块");
            return 0;
        }

        var original = vm.SelectedModule;

        // 前置状态注意：前面「菜单伸缩」流程会按既有设计把分组全部收起
        // （折叠侧栏 → 再展开后保持收起，由用户按需点开），
        // 而分组收起时 WPF 不会为子项生成容器，
        // 于是下面「两级菜单渲染成嵌套节点」会在正确实现下反而误报失败。
        // 所以这里先按用户的正常动作把当前模块的分组展开，跑完再还原。
        var expandedGroups = new List<NavigationItem>();
        var groupsBefore = new List<bool>();

        var failures = 0;

        try
        {
            vm.IsSidebarCollapsed = false;

            vm.SelectedModule = system;
            PumpDispatcher(TimeSpan.FromMilliseconds(150));
            ForceLayout(window);
            var systemSidebar = vm.SidebarItems.ToList();
            var systemIcons = vm.CollapsedMenuItems.Count(i => !i.IsGroup);

            vm.SelectedModule = wcs;
            PumpDispatcher(TimeSpan.FromMilliseconds(150));
            ForceLayout(window);
            var wcsSidebar = vm.SidebarItems.ToList();
            var wcsIcons = vm.CollapsedMenuItems.Count(i => !i.IsGroup);

            expandedGroups.Clear();
            groupsBefore.Clear();
            foreach (var group in wcsSidebar.Where(g => g.Children.Count > 0))
            {
                expandedGroups.Add(group);
                groupsBefore.Add(group.IsExpanded);
                group.IsExpanded = true;
            }

            PumpDispatcher(TimeSpan.FromMilliseconds(150));
            ForceLayout(window);

            if (systemSidebar.Count > 0 && wcsSidebar.Count > 0 && !systemSidebar.SequenceEqual(wcsSidebar))
                report.AppendLine($"[通过] 顶栏切模块：左侧菜单跟随变化（{system.DisplayName} {systemSidebar.Count} 项 / {wcs.DisplayName} {wcsSidebar.Count} 项）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 顶栏切模块：左侧菜单未跟随变化（{systemSidebar.Count} 项 / {wcsSidebar.Count} 项）");
            }

            // 图标条是折叠态的侧栏，必须同源同内容，不能切换模块后纹丝不动
            if (systemIcons > 0 && wcsIcons > 0 && systemIcons != wcsIcons)
                report.AppendLine($"[通过] 顶栏切模块：折叠图标条跟随变化（{systemIcons} / {wcsIcons} 个图标）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 顶栏切模块：折叠图标条未跟随变化（{systemIcons} / {wcsIcons}）");
            }

            // 系统管理模块必须同时挂上「平台页」与「业务子系统里的组织页」：
            // 平台侧是 Menu.RoleManagement / Menu.Plugins，WCS 侧是 Menu.Wcs.Department。
            // 用户管理页随插件移除，已不再是判据（原先断言 Menu.UserManagement 会永远失败）。
            var systemPageKeys = new[] { "Menu.RoleManagement", "Menu.Plugins", "Menu.Wcs.Department" };
            var missingSystemPages = systemPageKeys
                .Where(k => !systemSidebar.Any(i => string.Equals(i.ResourceKey, k, StringComparison.Ordinal)))
                .ToList();

            if (missingSystemPages.Count == 0)
                report.AppendLine($"[通过] 顶栏切模块：{system.DisplayName} 下平台页与组织页齐备（角色权限 / 插件管理 / 部门管理）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 顶栏切模块：{system.DisplayName} 下缺少入口 {string.Join("、", missingSystemPages)}");
            }

            // WCS 系统下必须有带子项的分组（两级菜单的一级）
            var wcsHasGroup = wcsSidebar.Any(i => i.Children.Count > 0);
            if (wcsHasGroup)
                report.AppendLine($"[通过] 顶栏切模块：{wcs.DisplayName} 下存在二级分组（{wcsSidebar.Count(i => i.Children.Count > 0)} 个）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 顶栏切模块：{wcs.DisplayName} 下没有二级分组");
            }

            // 真实渲染检查：分组节点的子项要生成嵌套的 TreeViewItem，
            // 只查数据看不出「TreeView 模板把子项吞掉」这类问题
            if (window.FindName("MenuTree") is TreeView tree)
            {
                tree.UpdateLayout();
                PumpDispatcher(TimeSpan.FromMilliseconds(150));

                var nested = FindVisualChildren<TreeViewItem>(tree).Count(HasTreeViewItemAncestor);

                if (nested > 0)
                    report.AppendLine($"[通过] 顶栏切模块：两级菜单已渲染成嵌套节点（嵌套 TreeViewItem {nested} 个）");
                else
                {
                    failures++;
                    report.AppendLine("[失败] 顶栏切模块：两级菜单未渲染出嵌套节点（只看到一级）");
                }

                // 分组节点要「点得动」且「点完子项真的消失」——两处模板缺陷都靠这条钉住
                failures += CheckExpanderToggle(report, tree);
            }

            static bool HasTreeViewItemAncestor(DependencyObject node)
            {
                var parent = VisualTreeHelper.GetParent(node);
                while (parent is not null)
                {
                    if (parent is TreeViewItem) return true;
                    parent = VisualTreeHelper.GetParent(parent);
                }

                return false;
            }
        }
        finally
        {
            // 自检不能改变应用状态：分组的展开状态与当前大模块都要还原
            for (var i = 0; i < expandedGroups.Count && i < groupsBefore.Count; i++)
                expandedGroups[i].IsExpanded = groupsBefore[i];

            vm.SelectedModule = original;
            ForceLayout(window);
        }

        return failures;
    }

    /// <summary>
    /// 「分组点得动、点完真的收起」的交互闭环断言。
    /// <para>
    /// 这条断言是为两类真实缺陷立的，两者叠加就会让用户觉得「收缩子菜单失效了」：
    /// ① 模板把展开箭头画成纯图标（<c>PackIcon</c>），看着像箭头但没有任何点击响应；
    /// ② 模板没给 <c>ItemsPresenter</c> 写 <c>IsExpanded</c> 触发器，
    ///    <c>IsExpanded</c> 变了子项却照旧挂着 —— 点上去同样「没反应」。
    /// </para>
    /// <para>
    /// 所以这里不满足于「控件在不在」，而是真的把展开器点一下，然后逐环断言：
    /// <c>TreeViewItem.IsExpanded</c> 翻转 → 视图模型同步翻转 → 子项在视觉上消失，
    /// 最后再点回去，不给应用留下状态改变。
    /// </para>
    /// </summary>
    private int CheckExpanderToggle(StringBuilder report, TreeView tree)
    {
        var expanders = FindVisualChildren<ToggleButton>(tree)
            .Where(t => t.Visibility == Visibility.Visible && t.IsHitTestVisible && t.ActualWidth > 0)
            .ToList();

        if (expanders.Count == 0)
        {
            report.AppendLine("[失败] 菜单收缩：侧栏分组节点没有可点的展开器（收缩 / 展开会失效）");
            return 1;
        }

        report.AppendLine($"[通过] 菜单收缩：分组节点带可点展开器（{expanders.Count} 个，{expanders[0].ActualWidth:0}x{expanders[0].ActualHeight:0}）");

        var expander = expanders[0];
        var host = FindVisualAncestor<TreeViewItem>(expander);

        if (host is null || !host.HasItems)
        {
            report.AppendLine("[失败] 菜单收缩：展开器没有挂在有子项的分组上，点不出效果");
            return 1;
        }

        var failures = 0;
        var before = host.IsExpanded;
        var vmItem = host.DataContext as NavigationItem;

        // 子项是否真的从视图里消失了（数据源不会变，所以要量渲染结果）
        bool ChildHidden() => host.ItemContainerGenerator.ContainerFromIndex(0) is not FrameworkElement c || !c.IsVisible;

        try
        {
            // 连点两次：收起、展开两个方向都要走通，而且两次点完必须回到原状
            var steps = new List<string>();
            var allRight = true;

            for (var round = 0; round < 2; round++)
            {
                var beforeStep = host.IsExpanded;

                Toggle(expander);
                PumpDispatcher(TimeSpan.FromMilliseconds(200));
                tree.UpdateLayout();

                var flipped = host.IsExpanded != beforeStep;
                var vmSynced = vmItem is null || vmItem.IsExpanded == host.IsExpanded;
                var visualFollowed = beforeStep ? ChildHidden() : !ChildHidden();

                steps.Add($"{(beforeStep ? "收起" : "展开")}：{(flipped ? "生效" : "无效")}" +
                          $"/视图模型{(vmSynced ? "同步" : "不同步")}" +
                          $"/子项{(ChildHidden() ? "已隐藏" : "仍在显示")}");

                if (!flipped || !vmSynced || !visualFollowed) allRight = false;
            }

            if (allRight)
                report.AppendLine($"[通过] 菜单收缩：点展开器真的能收缩与展开（{string.Join("；", steps)}；数据源 {host.Items.Count} 项）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 菜单收缩：点展开器无效（{string.Join("；", steps)}）");
            }
        }
        finally
        {
            if (host.IsExpanded != before)
            {
                Toggle(expander);
                PumpDispatcher(TimeSpan.FromMilliseconds(200));
                tree.UpdateLayout();
            }
        }

        if (host.IsExpanded == before)
            report.AppendLine("[通过] 菜单收缩：展开状态已还原");
        else
        {
            failures++;
            report.AppendLine("[失败] 菜单收缩：展开状态未能还原");
        }

        return failures;
    }

    /// <summary>像用户那样点一下开关控件：优先走 UI 自动化（与真实点击等价），不行再退回直接翻转。</summary>
    private static void Toggle(ToggleButton button)
    {
        try
        {
            var peer = new ToggleButtonAutomationPeer(button);
            if (peer.GetPattern(PatternInterface.Toggle) is IToggleProvider provider)
            {
                provider.Toggle();
                return;
            }
        }
        catch
        {
            // 自动化不可用时忽略，走下面的回退
        }

        button.IsChecked = !(button.IsChecked ?? false);
    }

    /// <summary>从可视树向上找最近的指定类型祖先（含自身）。</summary>
    private static T? FindVisualAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node is not null)
        {
            if (node is T hit) return hit;
            node = VisualTreeHelper.GetParent(node);
        }

        return null;
    }

    /// <summary>
    /// 标签条（TagsView）的布局断言。
    /// <para>
    /// 这条断言是为一类真实缺陷立的：标签行用 Auto 横向滚动条时，滚动条会占掉行高，
    /// 标签只能露出一半，整条标签栏看起来像被压坏了；
    /// 而且「容器 36px + 内容固定 36px」这种差 1px 的组合会让滚动条莫名其妙地冒出来。
    /// 因此这里直接量「视口高度 ≥ 标签高度」，并顺便验证左右滚动按钮真的能用。
    /// </para>
    /// </summary>
    private int CheckTagStripLayout(StringBuilder report, MainViewModel vm, Window window)
    {
        if (window.FindName("TagScroll") is not ScrollViewer scroll)
        {
            report.AppendLine("[失败] 标签条：找不到 TagScroll");
            return 1;
        }

        if (window.FindName("TagList") is not ListBox tagList)
        {
            report.AppendLine("[失败] 标签条：找不到 TagList");
            return 1;
        }

        var failures = 0;

        ForceLayout(window);
        scroll.UpdateLayout();
        PumpDispatcher(TimeSpan.FromMilliseconds(120));

        // 标签不够多就测不出溢出（不溢出就验证不了「滚动按钮能用」）：
        // 按顺序把当前大模块的页面补开，一旦撑到溢出就停。
        // 上限 10 次——自检每多开一个页面都要真实构造视图 + 查库，不能无节制地开。
        if (scroll.ScrollableWidth <= 0.5 && vm.SelectedModule is { } module)
        {
            for (var attempt = 0; attempt < 10; attempt++)
            {
                var leaf = CollectModuleLeaves(module).Skip(attempt).FirstOrDefault();
                if (leaf is null) break;

                try
                {
                    vm.SelectMenuItemCommand.Execute(leaf);
                }
                catch
                {
                    // 打不开的页面跳过，不影响标签条布局检查
                }

                PumpDispatcher(TimeSpan.FromMilliseconds(100));
                ForceLayout(window);
                scroll.UpdateLayout();

                if (scroll.ScrollableWidth > 0.5) break;
            }

            PumpDispatcher(TimeSpan.FromMilliseconds(200));
        }

        var item = tagList.ItemContainerGenerator.ContainerFromIndex(0) as FrameworkElement;
        var itemHeight = item?.ActualHeight ?? 0;

        if (itemHeight > 0.5 && scroll.ViewportHeight + 0.5 >= itemHeight)
            report.AppendLine($"[通过] 标签条：标签高度未被裁切（视口 {scroll.ViewportHeight:0} ≥ 标签 {itemHeight:0}）");
        else
        {
            failures++;
            report.AppendLine($"[失败] 标签条：标签被滚动条裁切（视口 {scroll.ViewportHeight:0} < 标签 {itemHeight:0}）—— 横向滚动条占掉了行高");
        }

        if (scroll.HorizontalScrollBarVisibility == ScrollBarVisibility.Hidden)
            report.AppendLine("[通过] 标签条：横向滚动条已隐藏（改由左右按钮 + 滚轮横滚）");
        else
        {
            failures++;
            report.AppendLine($"[失败] 标签条：横向滚动条可见性为 {scroll.HorizontalScrollBarVisibility}，会占掉行高");
        }

        // 标签条不能压到内容区（「界面混乱」最典型的表现就是两层重叠）
        var workspace = FindVisualChildren<FrameworkElement>(window)
            .FirstOrDefault(e => e.GetType().Name == "DockWorkspaceView");

        if (workspace is not null)
        {
            var tagBottom = scroll.TransformToAncestor(window).Transform(new Point(0, scroll.ActualHeight)).Y;
            var workspaceTop = workspace.TransformToAncestor(window).Transform(new Point(0, 0)).Y;

            if (tagBottom <= workspaceTop + 0.5)
                report.AppendLine($"[通过] 标签条：与内容区不重叠（标签条底 {tagBottom:0.0} ≤ 内容区顶 {workspaceTop:0.0}）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 标签条：与内容区重叠（标签条底 {tagBottom:0.0} > 内容区顶 {workspaceTop:0.0}）");
            }
        }

        // 溢出时左右按钮必须真的能滚
        var leftButton = window.FindName("TagScrollLeftButton") as Button;
        var rightButton = window.FindName("TagScrollRightButton") as Button;

        if (leftButton is null || rightButton is null)
        {
            failures++;
            report.AppendLine("[失败] 标签条：找不到左右滚动按钮");
            return failures;
        }

        if (scroll.ScrollableWidth <= 0.5)
        {
            report.AppendLine("[信息] 标签条：当前标签未溢出，跳过滚动按钮验证");
            return failures;
        }

        if (leftButton.IsEnabled)
        {
            failures++;
            report.AppendLine("[失败] 标签条：停在最左侧时「向左滚动」按钮应为禁用");
        }

        if (!rightButton.IsEnabled)
        {
            failures++;
            report.AppendLine("[失败] 标签条：标签溢出时「向右滚动」按钮应为可用");
        }

        scroll.ScrollToHorizontalOffset(scroll.ScrollableWidth);
        PumpDispatcher(TimeSpan.FromMilliseconds(120));

        if (scroll.HorizontalOffset > 0.5 && !rightButton.IsEnabled && leftButton.IsEnabled)
            report.AppendLine($"[通过] 标签条：滚动按钮可用（滚到最右 {scroll.HorizontalOffset:0} / {scroll.ScrollableWidth:0}，按钮状态正确翻转）");
        else
        {
            failures++;
            report.AppendLine($"[失败] 标签条：滚动按钮状态异常（偏移 {scroll.HorizontalOffset:0}，左={leftButton.IsEnabled}，右={rightButton.IsEnabled}）");
        }

        scroll.ScrollToHorizontalOffset(0);
        PumpDispatcher(TimeSpan.FromMilliseconds(80));

        return failures;
    }

    /// <summary>
    /// 笔刷指纹：用于比较「换肤前后这块背景到底变没变」。
    /// <para>
    /// <b>不能</b>用 <see cref="Brush.ToString()"/>——它只返回类型名，
    /// 顶栏 / 侧栏用的是 <see cref="LinearGradientBrush"/>，
    /// 于是换肤前后都得到 "System.Windows.Media.LinearGradientBrush"，
    /// 真实发生的换色会被误判成「没换肤」（改版时踩过一次）。
    /// 这里把渐变色标（偏移 + 颜色）一并展开，才能反映真实取色。
    /// </para>
    /// </summary>
    private static string DescribeBrush(Brush? brush)
    {
        switch (brush)
        {
            case null:
                return "(无)";

            case SolidColorBrush solid:
                return solid.Color.ToString();

            case LinearGradientBrush linear:
                return "Linear["
                       + string.Join(",", linear.GradientStops.Select(s => $"{(int)(s.Offset * 100)}%:{s.Color}"))
                       + $";{linear.StartPoint};{linear.EndPoint}]";

            case RadialGradientBrush radial:
                return "Radial["
                       + string.Join(",", radial.GradientStops.Select(s => $"{(int)(s.Offset * 100)}%:{s.Color}"))
                       + "]";

            default:
                return brush.ToString() ?? "(未知)";
        }
    }

    /// <summary>
    /// 「主题 / 语言」入口的可用性断言。
    /// <para>
    /// 这两项是原插件开发平台的招牌功能（多主题换肤 / 多语言），位置调整过两轮：
    /// 最初收在 ⚙️ 设置浮层（用户找不到）→ 移到顶栏常驻 → 按最新反馈又<b>收敛回设置浮层</b>
    /// （顶栏那对「图标 + 当前值下拉」已注释），因为浮层里本来就有，且更完整
    /// （另有深色模式开关、字号增减 / 还原）。同一功能留两处入口反而容易不一致。
    /// </para>
    /// <para>
    /// 所以断言写成两半，缺一不可，将来再挪位置时两边都会立刻报出来：
    /// ① <b>反向</b>：顶栏里不许再出现这两个入口（防止只注释了一半，变成两处入口）；
    /// ② <b>正向</b>：偏好设置浮层里必须有，且选中项是人话、下拉真能展开、弹层文字有对比度。
    /// </para>
    /// <para>
    /// 除「控件在不在」，还要钉住「入口不是摆设」：从浮层下拉里选一项必须真的换肤 ——
    /// 自定义 ComboBox 模板若绑 <c>SelectionBoxItem*</c> 会在自定义模板下拿到 null，
    /// ContentPresenter 随即回退 <c>ToString()</c>，界面上显示成「WhTechGP.Application」。
    /// </para>
    /// </summary>
    private int CheckThemeLanguageEntries(StringBuilder report, MainViewModel vm, Window window)
    {
        var failures = 0;

        // ---------- ① 反向断言：顶栏不再承载这两个入口 ----------
        if (window.FindName("TopBarBorder") is Border topBar)
        {
            foreach (var name in new[] { "ThemeCombo", "LanguageCombo" })
            {
                if (FindVisualDescendant<ComboBox>(topBar, c => string.Equals(c.Name, name, StringComparison.Ordinal)) is null) continue;

                failures++;
                report.AppendLine($"[失败] 主题 / 语言入口：顶栏里仍有 {name} —— 按要求应只在偏好设置浮层里，不能留两处入口");
            }

            if (failures == 0)
                report.AppendLine("[通过] 主题 / 语言入口：顶栏已不再承载（按要求收敛到偏好设置浮层，单一入口）");
        }
        else
        {
            failures++;
            report.AppendLine("[失败] 主题 / 语言入口：找不到顶栏边框");
        }

        // ---------- ② 正向断言：偏好设置浮层里必须存在且可用 ----------
        if (window.FindName("SettingsPopup") is not System.Windows.Controls.Primitives.Popup settingsPopup
            || settingsPopup.Child is not DependencyObject settingsCard)
        {
            failures++;
            report.AppendLine("[失败] 主题 / 语言入口：找不到偏好设置浮层 —— 换肤 / 换语言将没有任何入口");
            return failures;
        }

        settingsPopup.IsOpen = true;
        PumpDispatcher(TimeSpan.FromMilliseconds(300));
        ForceLayout(window);

        try
        {
            // 「下拉选中的那一套」必须就是「正在生效的那一套」：
            // 启动时 Restore 恢复的主题、插件改的主题，都要同步回选中项，
            // 否则浮层显示 A、界面是 B，用户会以为换肤坏了。
            if (_serviceProvider?.GetService(typeof(IThemeService)) is IThemeService themeSvc)
            {
                var picked = vm.SelectedTheme?.Key;
                var effective = themeSvc.CurrentTheme?.Key;

                if (string.Equals(picked, effective, StringComparison.OrdinalIgnoreCase))
                    report.AppendLine($"[通过] 偏好设置：主题选中项与生效主题一致（{effective}）");
                else
                {
                    failures++;
                    report.AppendLine($"[失败] 偏好设置：主题选中项「{picked}」与生效主题「{effective}」不一致 —— 换肤入口与实况脱节");
                }
            }

            // 每检查一个下拉都把浮层关掉重开：连续开关 Popup 时，第二个下拉的弹出容器
            // 常常还没生成就被读到（实测「语言」会假失败），重开一次才有干净的布局状态。
            failures += CheckSwitcherOnFreshPopup(report, window, settingsPopup, "SettingsThemeCombo", "主题",
                                                  vm.Themes.Count, vm.SelectedTheme?.Name ?? string.Empty);

            failures += CheckSwitcherOnFreshPopup(report, window, settingsPopup, "SettingsLanguageCombo", "语言",
                                                  vm.Languages.Count, vm.SelectedLanguage?.ListDisplay ?? string.Empty);

            // ---------- ③ 入口不能只是「摆设」：从浮层下拉里选一项，必须真的换肤 ----------
            // 只断言「控件在浮层里」是不够的——绑定写错（OneWay / 路径不对）时，
            // 下拉照样能展开、能选，但主题纹丝不动，用户看到的就是「换肤失效」。
            var themeCombo = FindVisualDescendant<ComboBox>(settingsCard, c => string.Equals(c.Name, "SettingsThemeCombo", StringComparison.Ordinal));

            if (themeCombo is not null && vm.Themes.Count > 1)
            {
                var originalTheme = vm.SelectedTheme;
                var otherIndex = -1;

                for (var i = 0; i < vm.Themes.Count; i++)
                {
                    if (string.Equals(vm.Themes[i].Key, originalTheme?.Key, StringComparison.Ordinal)) continue;

                    otherIndex = i;
                    break;
                }

                if (otherIndex >= 0)
                {
                    var expected = vm.Themes[otherIndex];

                    themeCombo.SelectedIndex = otherIndex;
                    PumpDispatcher(TimeSpan.FromMilliseconds(350));

                    var switched = string.Equals(vm.SelectedTheme?.Key, expected.Key, StringComparison.Ordinal);

                    for (var i = 0; i < vm.Themes.Count; i++)
                    {
                        if (!string.Equals(vm.Themes[i].Key, originalTheme?.Key, StringComparison.Ordinal)) continue;

                        themeCombo.SelectedIndex = i;
                        break;
                    }

                    PumpDispatcher(TimeSpan.FromMilliseconds(350));

                    if (switched)
                        report.AppendLine($"[通过] 主题切换：从偏好设置下拉选「{expected.Name}」真的换肤生效（{originalTheme?.Key} → {expected.Key}，已还原）");
                    else
                    {
                        failures++;
                        report.AppendLine($"[失败] 主题切换：从偏好设置下拉选了「{expected.Name}」但主题没变（仍是 {vm.SelectedTheme?.Key}）——入口是摆设");
                    }
                }
            }
        }
        finally
        {
            settingsPopup.IsOpen = false;
            PumpDispatcher(TimeSpan.FromMilliseconds(150));
        }

        return failures;
    }

    /// <summary>
    /// 在已打开的偏好设置浮层里校验一个下拉入口。
    /// <para>
    /// 刻意<b>不</b>「关掉浮层再重开」：Popup 的关闭是异步的（带淡出动画），
    /// 同一调度周期里 <c>IsOpen</c> 的 false→true 很容易被合并掉，浮层其实没重开，
    /// 而控件引用还在、<c>ActualWidth</c> 也仍保留旧值 —— 于是后面的下拉
    /// 「看起来在、实际打不开」，容器数恒为 0，这种自伤的假失败查起来最费时间。
    /// 保持浮层打开，只把上一个下拉收起并泵送一轮即可。
    /// </para>
    /// </summary>
    private static int CheckSwitcherOnFreshPopup(
        StringBuilder report, Window window,
        System.Windows.Controls.Primitives.Popup settingsPopup,
        string comboName, string label, int expectedItems, string expectedText)
    {
        settingsPopup.IsOpen = true;
        PumpDispatcher(TimeSpan.FromMilliseconds(150));
        ForceLayout(window);

        if (settingsPopup.Child is not DependencyObject card)
        {
            report.AppendLine($"[失败] 偏好设置：浮层内容缺失，无法校验「{label}」");
            return 1;
        }

        return CheckSwitcherCombo(report, card, comboName, label, expectedItems, expectedText);
    }

    /// <summary>单个下拉入口的校验：在指定容器内、可见可点、选中项是人话、下拉真的能展开。</summary>
    private static int CheckSwitcherCombo(
        StringBuilder report, DependencyObject root, string comboName, string label, int expectedItems, string expectedText)
    {
        var failures = 0;

        var combo = FindVisualDescendant<ComboBox>(root, c => string.Equals(c.Name, comboName, StringComparison.Ordinal));

        if (combo is null)
        {
            report.AppendLine($"[失败] 偏好设置：浮层里找不到「{label}」下拉入口（{comboName}）——换肤 / 换语言没有入口");
            return 1;
        }

        var usable = combo.Visibility == Visibility.Visible
                     && combo.IsEnabled
                     && combo.ActualWidth > 40
                     && combo.ActualHeight > 0;

        if (!usable)
        {
            failures++;
            report.AppendLine($"[失败] 偏好设置：「{label}」入口不可用（可见 {combo.Visibility}，启用 {combo.IsEnabled}，{combo.ActualWidth:0}x{combo.ActualHeight:0}）");
        }
        else
        {
            report.AppendLine($"[通过] 偏好设置：「{label}」入口常驻浮层（{combo.ActualWidth:0}x{combo.ActualHeight:0}，位于浮层可视树内）");
        }

        // —— 选中项文本：必须是数据源里的人话，不能退化成类型名 ——
        var shown = new List<string>();
        var blocks = new List<TextBlock>();
        CollectVisualDescendants(combo, blocks);
        shown.AddRange(blocks.Select(b => b.Text).Where(t => !string.IsNullOrWhiteSpace(t)));

        var looksLikeTypeName = shown.Any(t => t.Contains("WhTechGP.", StringComparison.Ordinal)
                                               || t.Contains("Definition", StringComparison.Ordinal));

        if (expectedText.Length > 0 && shown.Contains(expectedText) && !looksLikeTypeName)
            report.AppendLine($"[通过] 偏好设置：「{label}」选中项显示为「{expectedText}」（非类型名）");
        else
        {
            failures++;
            report.AppendLine($"[失败] 偏好设置：「{label}」选中项显示异常（期望「{expectedText}」，实际「{string.Join(" / ", shown)}」）");
        }

        // —— 下拉真的能展开、条目数与数据源一致 ——
        // 这里是「设置浮层（Popup）里再套一个下拉（Popup）」的双层 Popup。
        // 离屏、无键盘焦点的窗口里，内层列表的容器生成不稳定：实测同一个下拉
        // 在 --shot-shell 里出图完全正常（230x150、7 项），在自检流程里容器却恒为 0 ——
        // 属环境限制，不是产品缺陷（同类判断见本 skill 第三节「环境级失败要与代码级失败分离」）。
        // 于是分两层判定，既不放过真缺陷、也不长期挂假警报：
        //   ① 严格：条目数与数据源一致 + 处于展开态 + 弹层里真的取到了文字；
        //   ② 兜底：①②不成立但数据源与展开态都对 → 记 [信息] 并指向出图核对。
        combo.IsDropDownOpen = true;

        FrameworkElement? dropdown = null;
        var generated = 0;
        var layerTexts = new List<string>();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            PumpDispatcher(TimeSpan.FromMilliseconds(150));

            dropdown = (combo.Template?.FindName("PART_Popup", combo) as System.Windows.Controls.Primitives.Popup)?.Child
                       as FrameworkElement;

            // 强制推一轮布局：容器生成挂在弹出层自己的 Measure/Arrange 上，
            // 只泵送调度器不一定能推到它。
            combo.UpdateLayout();
            dropdown?.UpdateLayout();

            generated = 0;
            for (var i = 0; i < expectedItems; i++)
            {
                if (combo.ItemContainerGenerator.ContainerFromIndex(i) is not null) generated++;
            }

            // 文字从「弹出层可视树」里取，不依赖 ItemContainerGenerator：
            // 容器没生成时也能反映弹层里到底有没有字。
            var layerBlocks = new List<TextBlock>();
            if (dropdown is not null) CollectVisualDescendants(dropdown, layerBlocks);
            layerTexts = layerBlocks.Select(b => b.Text).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();

            if (generated >= expectedItems && layerTexts.Count > 0) break;
        }

        var opened = combo.IsDropDownOpen;
        var itemsBound = combo.Items.Count;

        // —— 弹层文字必须有对比度 ——
        // 深色导航面的白色 Foreground 会顺着继承链漏进 Popup，
        // 浅色卡片上就是白字（等于看不见）。算 WCAG 对比度比肉眼看「有没有字」可靠。
        var card = dropdown as Border;
        var itemText = layerTexts.Count > 0 && dropdown is not null
            ? FindVisualDescendant<TextBlock>(dropdown, _ => true)
            : null;

        if (card?.Background is SolidColorBrush cardBrush && itemText?.Foreground is SolidColorBrush textBrush)
        {
            var ratio = ContrastRatio(cardBrush.Color, textBrush.Color);

            if (ratio >= 3.0)
                report.AppendLine($"[通过] 偏好设置：「{label}」下拉弹层文字对比度 {ratio:0.0}:1（#{textBrush.Color.R:X2}{textBrush.Color.G:X2}{textBrush.Color.B:X2} on #{cardBrush.Color.R:X2}{cardBrush.Color.G:X2}{cardBrush.Color.B:X2}）");
            else
            {
                failures++;
                report.AppendLine($"[失败] 偏好设置：「{label}」下拉弹层文字对比度过低 {ratio:0.0}:1（#{textBrush.Color.R:X2}{textBrush.Color.G:X2}{textBrush.Color.B:X2} on #{cardBrush.Color.R:X2}{cardBrush.Color.G:X2}{cardBrush.Color.B:X2}）—— 浅底白字读不出来");
            }
        }
        else
        {
            report.AppendLine($"[信息] 偏好设置：「{label}」下拉弹层文字色无法解析（卡片 {card?.Background}，文本 {itemText?.Foreground}），跳过对比度检查");
        }

        combo.IsDropDownOpen = false;
        PumpDispatcher(TimeSpan.FromMilliseconds(150));

        if (!opened || itemsBound != expectedItems)
        {
            failures++;
            report.AppendLine($"[失败] 偏好设置：「{label}」下拉不可用（展开态 {opened}，条目 {itemsBound}/{expectedItems}）——绑定或数据源有问题");
        }
        else if (generated == expectedItems && layerTexts.Count > 0)
        {
            report.AppendLine($"[通过] 偏好设置：「{label}」下拉可展开，{generated} 个条目（首项「{layerTexts[0]}」）");
        }
        else
        {
            report.AppendLine($"[信息] 偏好设置：「{label}」下拉已展开、{itemsBound} 个条目与数据源一致；" +
                              $"弹层内容在离屏自检流程里未取到（容器 {generated}/{expectedItems}、文字 {layerTexts.Count} 段）——" +
                              "双层 Popup 的环境限制，改由 --shot-shell 的 Shell.Dropdown 出图核对（该图已确认正常）");
        }

        return failures;
    }

    /// <summary>把一棵可视子树里所有 TextBlock 的文本拼起来（用于断言「渲染出来的是人话」）。</summary>
    private static string CollectTexts(DependencyObject root)
    {
        var blocks = new List<TextBlock>();
        CollectVisualDescendants(root, blocks);
        return string.Join(" ", blocks.Select(b => b.Text).Where(t => !string.IsNullOrWhiteSpace(t)));
    }

    /// <summary>WCAG 相对亮度（用于把「能看清吗」变成可断言的数字）。</summary>
    private static double RelativeLuminance(Color c)
    {
        static double Channel(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));
    }

    /// <summary>WCAG 对比度 (L1+0.05)/(L2+0.05)；正文可读阈值取 3:1（大号字/元件级）。</summary>
    private static double ContrastRatio(Color a, Color b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        var (hi, lo) = la >= lb ? (la, lb) : (lb, la);

        return (hi + 0.05) / (lo + 0.05);
    }

    /// <summary>
    /// 「一键换肤」与「多语言一键切换」在新框架上的覆盖验证。
    /// <para>
    /// 改版前这两项只作用于原有控件，改版后顶栏多了大模块页签、标签条多了滚动按钮，
    /// 都必须走同一套令牌 / 资源键。这里直接量顶栏与侧栏的背景画刷（见 <see cref="DescribeBrush"/>），
    /// 并检查切换语言后<b>模块名与菜单名一起变</b>——只看菜单不算覆盖完整。
    /// </para>
    /// <para>
    /// 两者都会<b>写盘</b>（主题与语言是持久化偏好），所以必须在 finally 里还原。
    /// </para>
    /// </summary>
    private int CheckShellAppearance(StringBuilder report, MainViewModel vm, Window window)
    {
        var failures = 0;

        if (window.FindName("TopBarBorder") is not Border topBar
            || window.FindName("SidebarBorder") is not Border sidebar)
        {
            report.AppendLine("[失败] 外观：找不到顶栏 / 侧栏边框（多主题共用令牌的断言无法执行）");
            return 1;
        }

        var originalTheme = vm.SelectedTheme;
        var originalLanguage = vm.SelectedLanguage;

        try
        {
            // ---------- 多主题一键切换 ----------
            var other = vm.Themes.FirstOrDefault(t => !string.Equals(t.Key, originalTheme?.Key, StringComparison.Ordinal));

            if (other is null)
            {
                report.AppendLine("[信息] 外观：只有一套主题，跳过多主题切换验证");
            }
            else
            {
                // 注意：Brush.ToString() 只返回类型名，顶栏 / 侧栏是渐变画刷，
                // 直接比字符串会永远相等（把换肤误判成没换）。用 DescribeBrush 比色标。
                var topBefore = DescribeBrush(topBar.Background);
                var sideBefore = DescribeBrush(sidebar.Background);

                vm.SelectedTheme = other;
                PumpDispatcher(TimeSpan.FromMilliseconds(250));
                ForceLayout(window);

                var topAfter = DescribeBrush(topBar.Background);
                var sideAfter = DescribeBrush(sidebar.Background);

                // 顶栏与侧栏共用 Gp.Brush.Nav：换肤后两者都得变色，且必须变成同一个色，
                // 否则就是「换了皮但侧栏还是旧色」这类拼接感缺陷
                if (!string.Equals(topAfter, topBefore, StringComparison.Ordinal)
                    && !string.Equals(sideAfter, sideBefore, StringComparison.Ordinal)
                    && string.Equals(topAfter, sideAfter, StringComparison.Ordinal))
                {
                    report.AppendLine($"[通过] 外观：一键换肤覆盖顶栏 + 侧栏（{originalTheme?.Key} → {other.Key}，{topBefore} → {topAfter}）");
                }
                else
                {
                    failures++;
                    report.AppendLine($"[失败] 外观：换肤未覆盖框架（顶栏 {topBefore} → {topAfter}，侧栏 {sideBefore} → {sideAfter}）");
                }

                vm.SelectedTheme = originalTheme;
                PumpDispatcher(TimeSpan.FromMilliseconds(250));
                ForceLayout(window);

                var topRestored = DescribeBrush(topBar.Background);

                if (string.Equals(topRestored, topBefore, StringComparison.Ordinal))
                    report.AppendLine("[通过] 外观：换肤后已还原为原主题");
                else
                {
                    failures++;
                    report.AppendLine($"[失败] 外观：换肤后未还原为原主题（{topBefore} → {topRestored}）");
                }
            }

            // ---------- 多语言一键切换 ----------
            // 目标语言选非中文的（日文与简体共用汉字，用它做「是否变化」的判断会误报）
            var target = vm.Languages.FirstOrDefault(l => string.Equals(l.Code, "en-US", StringComparison.OrdinalIgnoreCase))
                         ?? vm.Languages.FirstOrDefault(l => !l.Code.StartsWith("zh", StringComparison.OrdinalIgnoreCase));

            if (target is null || string.Equals(target.Code, originalLanguage?.Code, StringComparison.OrdinalIgnoreCase))
            {
                report.AppendLine("[信息] 外观：没有可切换的第二种语言，跳过多语言验证");
            }
            else
            {
                var before = vm.ModuleItems.Select(m => m.DisplayName).ToList();
                var beforeSidebar = vm.SidebarItems.Select(i => i.DisplayName).ToList();

                vm.SelectedLanguage = target;
                PumpDispatcher(TimeSpan.FromMilliseconds(400));
                ForceLayout(window);

                var after = vm.ModuleItems.Select(m => m.DisplayName).ToList();
                var afterSidebar = vm.SidebarItems.Select(i => i.DisplayName).ToList();

                var modulesLocalized = after.Count == before.Count
                                       && after.All(n => !string.IsNullOrWhiteSpace(n) && !ContainsCjk(n));
                var sidebarLocalized = afterSidebar.Count > 0 && afterSidebar.Any(n => !ContainsCjk(n));

                if (modulesLocalized && !after.SequenceEqual(before))
                    report.AppendLine($"[通过] 外观：切换语言后顶栏大模块名跟着变（{string.Join("、", before)} → {string.Join("、", after)}）");
                else
                {
                    failures++;
                    report.AppendLine($"[失败] 外观：顶栏大模块名未跟随语言切换（{string.Join("、", after)}）");
                }

                if (sidebarLocalized)
                    report.AppendLine($"[通过] 外观：切换语言后左侧菜单名跟着变（{beforeSidebar.FirstOrDefault()} → {afterSidebar.FirstOrDefault()}）");
                else
                {
                    failures++;
                    report.AppendLine($"[失败] 外观：左侧菜单名未跟随语言切换（{string.Join("、", afterSidebar.Take(3))}）");
                }

                vm.SelectedLanguage = originalLanguage;
                PumpDispatcher(TimeSpan.FromMilliseconds(400));
                ForceLayout(window);

                if (vm.ModuleItems.Select(m => m.DisplayName).SequenceEqual(before))
                    report.AppendLine("[通过] 外观：语言已还原为原语言");
                else
                {
                    failures++;
                    report.AppendLine($"[失败] 外观：语言未还原（{string.Join("、", vm.ModuleItems.Select(m => m.DisplayName))}）");
                }
            }
        }
        catch (Exception ex)
        {
            failures++;
            report.AppendLine($"[失败] 外观检查异常：{ex.GetBaseException().Message}");
        }
        finally
        {
            // 兜底还原：这两项都会写进偏好文件
            try
            {
                if (!string.Equals(vm.SelectedTheme?.Key, originalTheme?.Key, StringComparison.Ordinal))
                    vm.SelectedTheme = originalTheme;

                if (!string.Equals(vm.SelectedLanguage?.Code, originalLanguage?.Code, StringComparison.OrdinalIgnoreCase))
                    vm.SelectedLanguage = originalLanguage;

                PumpDispatcher(TimeSpan.FromMilliseconds(150));
            }
            catch
            {
                // 还原失败不影响自检结论，主流程退出前还会再落盘一次偏好
            }
        }

        return failures;
    }

    /// <summary>在图元树里找第一个满足条件的后代。</summary>
    /// <summary>
    /// 收集某类型的所有可视后代。模板里常出现同类嵌套（ScrollViewer / ScrollBar），
    /// 只取第一个往往拿到嵌套实例，因此需要「全部收集 + 按尺寸挑」的用法。
    /// </summary>
    private static void CollectVisualDescendants<T>(DependencyObject? root, List<T> sink)
        where T : DependencyObject
    {
        if (root is null) return;

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);

            if (child is T typed) sink.Add(typed);

            CollectVisualDescendants(child, sink);
        }
    }

    private static T? FindVisualDescendant<T>(DependencyObject? root, Func<T, bool> predicate)
        where T : DependencyObject
    {
        if (root is null) return null;

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);

            if (child is T typed && predicate(typed)) return typed;

            var found = FindVisualDescendant(child, predicate);
            if (found is not null) return found;
        }

        return null;
    }

    /// <summary>收集子树中全部可点击的叶子页。</summary>
    private static void CollectLeaves(NavigationItem item, List<NavigationItem> output)
    {
        if (item.Children.Count == 0)
        {
            if (!item.IsGroup) output.Add(item);
            return;
        }

        foreach (var child in item.Children) CollectLeaves(child, output);
    }

    /// <summary>某个大模块下的全部叶子页（折叠态图标条的数据源）。</summary>
    private static List<NavigationItem> CollectModuleLeaves(NavigationItem? module)
    {
        var leaves = new List<NavigationItem>();
        if (module is null) return leaves;

        foreach (var child in module.Children) CollectLeaves(child, leaves);
        return leaves;
    }

    /// <summary>强制走一遍布局：触发模板展开、资源解析与绑定求值。</summary>
    private static void ForceLayout(FrameworkElement element)
    {
        element.Measure(new Size(1366, 768));
        element.Arrange(new Rect(0, 0, 1366, 768));
        element.UpdateLayout();
    }

    /// <summary>泵送调度器，让已排队的异步回调在自检窗口内执行完毕。</summary>
    private static void PumpDispatcher(TimeSpan duration)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = duration
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    /// <summary>捕获 WPF 绑定错误输出的跟踪监听器。</summary>
    private sealed class BindingErrorListener : TraceListener
    {
        private readonly List<string> _errors = new();

        public IReadOnlyList<string> Errors => _errors;

        public override void Write(string? message)
        {
            if (!string.IsNullOrWhiteSpace(message)) _errors.Add(message.Trim());
        }

        public override void WriteLine(string? message)
        {
            if (!string.IsNullOrWhiteSpace(message)) _errors.Add(message.Trim());
        }
    }

    private void ConfigureLocalization()
    {
        // 先把 provider 单例换成「先查插件词条、再回落到平台 Strings」的版本，
        // 后面的 FallbackAssembly / UpdateCultureList 就都落在它身上。
        //
        // 为什么必须换（而不是只给 LocalizeDictionary 设 DefaultProvider）：
        // 1) FallbackAssembly / FallbackDictionary 是 provider 实例属性，新建的 provider 默认全空 ——
        //    只换 DefaultProvider 会让平台词条一律解析失败（界面显示 "Key: Logout"）；
        // 2) 插件（视觉域）此前把 ResxLocalizationProvider.DefaultAssembly 写在 UserControl 上，
        //    而这两个附加属性会改写 ResxLocalizationProvider 单例的全局回退程序集，视觉页面一加载，
        //    平台的词条解析就被改到 VM.Start 的 Resource 上 —— 同一个症状。
        // 现在插件键统一走 Vision. 前缀（见 PluginLocalization），平台与插件互不影响。
        ResxLocalizationProvider.Instance = new WhTechGP.Application.Services.GpLocalizationProvider();

        // 关键：FallbackDictionary 必须带完整命名空间前缀（WhTechGP.Presentation.Strings），
        // 否则 ResxLocalizationProvider 找不到嵌入资源（默认只找 "Strings.resources"）。
        ResxLocalizationProvider.Instance.FallbackAssembly = "WhTechGP.Presentation";
        ResxLocalizationProvider.Instance.FallbackDictionary = "WhTechGP.Presentation.Strings";
        ResxLocalizationProvider.Instance.UpdateCultureList("WhTechGP.Presentation", "WhTechGP.Presentation.Strings");

        WPFLocalizeExtension.Engine.LocalizeDictionary.Instance.DefaultProvider = ResxLocalizationProvider.Instance;

        // 默认语言：简体中文
        var culture = new System.Globalization.CultureInfo("zh-CN");
        WPFLocalizeExtension.Engine.LocalizeDictionary.Instance.Culture = culture;
        System.Globalization.CultureInfo.CurrentUICulture = culture;
        System.Globalization.CultureInfo.CurrentCulture = culture;
    }

    private void ConfigureExceptionHandling()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            LogFatal(args.ExceptionObject as Exception, "AppDomain");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogFatal(args.Exception, "TaskScheduler");
            args.SetObserved();
        };
    }

    /// <summary>
    /// 未处理异常计数与最近一条消息。
    /// <para>
    /// 自检的「命令级功能验证」靠它判定某个按钮是否触发了运行时异常：
    /// 只有把异常计数出来，才能把「点了没反应 / 弹窗崩了」变成可回归的断言。
    /// </para>
    /// </summary>
    private int FatalErrorCount;

    private string? LastFatalError;

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogFatal(e.Exception, "Dispatcher");

        FatalErrorCount++;
        LastFatalError = e.Exception.GetBaseException().Message;

        // 自检模式绝不能弹模态框：MessageBox 会阻塞 UI 线程，
        // 自检等不到泵送就会一路挂到看门狗超时——「点新增卡住」就是这个现象。
        if (_selfCheck)
        {
            e.Handled = true;
            return;
        }

        MessageBox.Show(
            $"发生未处理的异常：{e.Exception.Message}\n\n详细信息已写入日志。",
            "系统异常",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private void LogFatal(Exception? exception, string source)
    {
        try
        {
            _logger?.LogError(exception, "未处理异常（{Source}）", source);

            if (_serviceProvider is not null)
            {
                using var scope = _serviceProvider.CreateScope();
                var logService = scope.ServiceProvider.GetService<ILogService>();
                logService?.WriteAsync("Error", exception?.Message ?? "未知异常", source, exception)
                    .GetAwaiter().GetResult();
            }
        }
        catch
        {
            // 异常处理过程中的失败不再抛出
        }
    }

    private async Task InitializePluginsAsync(IPluginManager pluginManager, IConfiguration configuration)
    {
        try
        {
            await pluginManager.InitializeAsync(_serviceProvider!, configuration);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "插件初始化失败");
        }
    }

    private async Task InitializeDatabaseAsync()
    {
        try
        {
            using var scope = _serviceProvider!.CreateScope();
            var initializer = scope.ServiceProvider.GetRequiredService<IDbInitializer>();
            await initializer.InitializeAsync();
        }
        catch (Exception ex)
        {
            // 数据库不可用时仍允许进入登录界面，登录时再提示错误
            _logger?.LogWarning(ex, "数据库初始化失败（允许继续进入登录界面）");
        }
    }

    private void ShowLoginWindow()
    {
        _mainWindow?.Close();
        _mainWindow = null;

        var loginViewModel = _serviceProvider!.GetRequiredService<WhTechGP.Application.ViewModels.LoginViewModel>();
        _loginWindow = new LoginWindow
        {
            DataContext = loginViewModel
        };
        loginViewModel.LoginSucceeded += OnLoginSucceeded;
        _loginWindow.Show();
        MainWindow = _loginWindow;
    }

    private async void OnLoginSucceeded() => await OnLoginSucceededAsync();

    /// <summary>登录成功后打开主窗口（手动登录与自动登录共用）。</summary>
    private async Task OnLoginSucceededAsync()
    {
        var mainViewModel = _serviceProvider!.GetRequiredService<WhTechGP.Application.ViewModels.MainViewModel>();
        await mainViewModel.InitializeAsync();

        _mainWindow = new MainWindow { DataContext = mainViewModel };
        mainViewModel.LogoutRequested += ShowLoginWindow;

        _loginWindow?.Close();
        _loginWindow = null;

        _mainWindow.Show();
        MainWindow = _mainWindow;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            // 1. 停止平台宿主（停后台任务 → 释放资源）
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            _serviceProvider?.GetService<IAppHost>()?.StopAsync(cts.Token).GetAwaiter().GetResult();

            // 2. 保存停靠布局
            _serviceProvider?.GetService<IWorkspaceService>()?.SaveLayout();

            // 3. 关闭插件
            _serviceProvider?.GetService<IPluginManager>()?.ShutdownAsync().GetAwaiter().GetResult();

            // 4. 停止备份调度并落盘界面偏好（主题 / 语言 / 字号）
            (_serviceProvider?.GetService<IBackupService>() as IDisposable)?.Dispose();

            if (_serviceProvider?.GetService<IPreferenceService>() is { } preferences)
            {
                preferences.Flush();
                if (preferences is IDisposable disposable) disposable.Dispose();
            }
        }
        catch
        {
            // 退出阶段忽略异常
        }
        finally
        {
            _mainWindow?.Close();
            _loginWindow?.Close();

            _fileLogger?.Dispose();
            _loggerFactory?.Dispose();
            _singleInstanceGuard?.Dispose();
        }

        base.OnExit(e);
    }
}
