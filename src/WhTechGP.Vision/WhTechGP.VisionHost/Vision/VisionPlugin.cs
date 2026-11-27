using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WhTechGP.Application.Models;
using WhTechGP.Application.Plugins;
using WhTechGP.Application.Services;
using WhTechGP.Docking;
using VM.Start.Common;
using VM.Start.Common.Enums;
using VM.Start.Common.Helper;
using VM.Start.Common.Provide;
using VM.Start.Common.RightControl;
using VM.Start.Dialogs.Views;
using VM.Start.Services;
using VM.Start.Views;
using VM.Start.Views.Dock;

namespace VM.Start.Vision
{
    /// <summary>
    /// WhTechGP 机器视觉宿主插件。
    /// <para>
    /// 把 MachineVision（VM.Start）的完整视觉能力——62 个算法/设备插件、流程引擎
    /// （PluginService + Project + LogicMethod 结构化跳转）、9 分屏图像窗口、HMI 设计器、
    /// C# 脚本——整体接入 GP 平台：顶栏「机器视觉」一级模块、左侧工具箱/流程树、
    /// 中央图像窗口、底部日志/数据/模块输出/设备状态，全部经 GP Docking 承载。
    /// </para>
    /// <para>
    /// 设计约束（与整合方案一致）：ModuleBase 契约零改动，62 个插件业务源码零改动；
    /// 与 GP 平台的交互全部收敛在本插件 + <see cref="VisionBridge"/>。
    /// </para>
    /// </summary>
    [Plugin("WhTechGP.Plugins.Vision", "机器视觉", "1.0.0",
        Description = "WhTechGP上位机开发平台 - 机器视觉域宿主（流程引擎 + 62 视觉/设备插件 + 9 分屏图像窗口 + HMI 设计器）",
        Author = "WhTech",
        Icon = "EyeOutline",
        LoadOrder = 10)]
    public class VisionPlugin : IPlugin, IMenuContributor, IDockContributor
    {
        public string Id => "WhTechGP.Plugins.Vision";
        public string Name => "机器视觉";
        public string Version => "1.0.0";

        private static VisionBridge? _bridge;
        private static VM.Start.Views.UIDesignView? _uiDesignView;
        private static IWorkspaceService? _workspace;

        // 原功能页类型 → GP 面板 Key/标题。原代码里的 ShowDialog()/Show() 通过这些映射
        // 变成「打开对应 TabPage」，因此 MainViewModel、设备状态双击、HMI 按钮等调用点零改动。
        private static readonly Dictionary<string, (string Key, string Title)> PaneByViewType =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["VM.Start.Views.SolutionListView"] = ("Vision.SolutionList", "方案列表"),
                ["VM.Start.Views.GlobalVarView"] = ("Vision.GlobalVar", "全局变量"),
                ["VM.Start.Views.SystemParamView"] = ("Vision.SystemParam", "系统参数"),
                ["VM.Start.Views.CanvasSetView"] = ("Vision.CanvasSet", "画布设置"),
                ["VM.Start.Views.CameraSetView"] = ("Vision.CameraSet", "相机设置"),
                ["VM.Start.Views.CommunicationSetView"] = ("Vision.CommunicationSet", "通讯设置"),
                ["VM.Start.Views.HardwareConfigView"] = ("Vision.HardwareConfig", "硬件配置"),
                ["VM.Start.Views.UIDesignView"] = ("Vision.UIDesign", "HMI 设计器"),
                ["VM.Start.Views.LaserSetView"] = ("Vision.LaserSet", "激光设置"),
            };

        public void ConfigureServices(IServiceCollection services)
        {
            services.AddTransient<Views.Dashboard.VisionDashboardViewModel>();
        }

        public async Task InitializeAsync(IPluginContext context)
        {
            // —— 同步段（仍在 UI 线程）：资源、授权、启动链 ——
            MergeVisionResources();
            if (!VisionHostRuntime.CheckLicense())
                Logger.AddLog("视觉插件已加载，但授权无效，流程运行已禁用。", eMsgType.Alarm);
            VisionHostRuntime.Initialize();

            // 把「弹窗语义」改造成「面板语义」：Close()/Hide() 关面板，Show()/ShowDialog() 开面板
            if (context.Services.GetService(typeof(IWorkspaceService)) is IWorkspaceService workspace)
            {
                _workspace = workspace;
                VisionPaneUserControl.PaneCloser = key => workspace.ClosePane(key);
                VisionPaneUserControl.PaneOpener = type =>
                {
                    if (!PaneByViewType.TryGetValue(type.FullName ?? string.Empty, out var pane)) return;
                    workspace.OpenMenuPage(new NavigationItem
                    {
                        WpfTypeName = WorkspaceService.PaneKeyPrefix + pane.Key,
                        DisplayName = pane.Title,
                        NameEn = pane.Title,
                    });
                };
            }

            _bridge = new VisionBridge(context.Services, context.Logger);
            _bridge.Start(context.Configuration);

            // —— 登记菜单动作（action:Vision.* → 视觉命令）——
            if (context.Services.GetService(typeof(IMenuActionRegistry)) is IMenuActionRegistry registry)
            {
                registry.Register(Id, "action:Vision.NewSolution", () => Guard("新建方案", VisionHostRuntime.NewSolution, audit: true));
                registry.Register(Id, "action:Vision.SolutionList", () => Guard("方案列表", VisionHostRuntime.ShowSolutionList));
                registry.Register(Id, "action:Vision.Open", () => Guard("打开方案", VisionHostRuntime.OpenSolution, audit: true));
                registry.Register(Id, "action:Vision.Save", () => Guard("保存方案", VisionHostRuntime.SaveSolution, audit: true));
                registry.Register(Id, "action:Vision.RunOnce", () => Guard("运行一次", VisionHostRuntime.RunOnce, audit: true, requireLicense: true));
                registry.Register(Id, "action:Vision.RunCycle", () => Guard("循环运行", VisionHostRuntime.RunCycle, audit: true, requireLicense: true));
                registry.Register(Id, "action:Vision.Stop", () => Guard("停止", VisionHostRuntime.Stop, audit: true));
                registry.Register(Id, "action:Vision.QuickMode", () => Guard("急速模式", VisionHostRuntime.ToggleQuickMode));
                registry.Register(Id, "action:Vision.GlobalVar", () => Guard("全局变量", VisionHostRuntime.ShowGlobalVar));
                registry.Register(Id, "action:Vision.CameraSet", () => Guard("相机设置", VisionHostRuntime.ShowCameraSet));
                registry.Register(Id, "action:Vision.CommunicationSet", () => Guard("通讯设置", VisionHostRuntime.ShowCommunicationSet));
                registry.Register(Id, "action:Vision.HardwareConfig", () => Guard("硬件配置", VisionHostRuntime.ShowHardwareConfig));
                registry.Register(Id, "action:Vision.SystemParam", () => Guard("系统参数", VisionHostRuntime.ShowSystemParam));
                registry.Register(Id, "action:Vision.CanvasSet", () => Guard("画布设置", VisionHostRuntime.ShowCanvasSet));
                registry.Register(Id, "action:Vision.UIDisplay", () => OpenWorkbenchThen(() => VisionHostRuntime.ShowUIDisplay()));
                registry.Register(Id, "action:Vision.UIDesign", () => Guard("HMI 设计器", VisionHostRuntime.ShowUIDesign));
                registry.Register(Id, "action:Vision.LaserSet", () => Guard("激光设置", VisionHostRuntime.ShowLaserSet));
                registry.Register(Id, "action:Vision.License", () => Guard("软件授权", VisionHostRuntime.ShowLicense));
                registry.Register(Id, "action:Vision.ScreenCapture", () => Guard("截屏", VisionHostRuntime.ScreenCapture));
            }

            // 登录后的权限映射：宿主主窗口加载完成时按当前用户重放一次
            HookLoginPermission(context);

            await Task.CompletedTask;
        }

        public Task ShutdownAsync()
        {
            _bridge?.Dispose();
            VisionHostRuntime.Shutdown();
            return Task.CompletedTask;
        }

        // ------------------------------------------------------------ 菜单贡献

        public IEnumerable<MenuDefinition> GetMenus()
        {
            // Key 与数据库种子 Name 完全一致（MenuService 按 WpfTypeName / Name 去重，
            // 数据库已种子化时以数据库为准，插件清单仅兜底）。
            // 「机器视觉」分组壳已移除（用户 2026-11-23 要求）：功能页全部作为一级菜单贡献，
            // 顶栏「机器视觉」模块 Tab 由 MenuModuleProjection 的 Menu.Vision 前缀维持。
            // 视觉主界面 = 一个独占整个用户区的 TabPage（内嵌原版 DockView 四区同屏），
            // 不再拆散成 GP 的多个停靠面板，也不与平台默认界面混在一起。
            yield return M("视觉工作台", "Vision Workbench", "Menu.Vision.Workbench", "pane:Vision.Vision", "ImageMultiple", 1);
            // 「视觉统计看板」不再作为独立菜单：5 个统计项已移到视觉工作台顶部常驻显示，
            // 页面本身与统计逻辑保留（VisionDashboardView 未删，供需要整页看板时直接打开），
            // 只是左侧菜单不再重复入口。
            // 「新建方案 / 方案列表 / 打开方案 / 保存方案」不再作为左侧菜单项（用户 2026-11-24 要求）：
            // 三个方案命令已迁到「视觉工作台」左上角按钮条，方案列表整项撤除。
            // pane:Vision.SolutionList 面板、action:Vision.* 动作注册均保留，供工作台按钮/快捷键/外部调用沿用。
            // 运行/停止/单次由主界面[流程栏]自带的三个按钮承担，左侧菜单不再重复列出。
            // 「急速模式」入口已迁到工作台左上角「保存方案」之后的按钮
            // （Views/Dock/DockView.xaml → btnQuickMode），此处不再贡献左侧菜单项。
            // action:Vision.QuickMode 的注册保留，供快捷键/外部调用沿用。
            yield return M("全局变量", "Global Variables", "Menu.Vision.GlobalVar", "pane:Vision.GlobalVar", "Variable", 20);
            yield return M("相机设置", "Camera Settings", "Menu.Vision.CameraSet", "pane:Vision.CameraSet", "Camera", 21);
            yield return M("通讯设置", "Communication", "Menu.Vision.CommunicationSet", "pane:Vision.CommunicationSet", "LanConnect", 22);
            yield return M("硬件配置", "Hardware Config", "Menu.Vision.HardwareConfig", "pane:Vision.HardwareConfig", "Chip", 23);
            // 「系统参数」菜单项已整项移除（用户 2026-11-23 要求）：
            // pane:Vision.SystemParam / action:Vision.SystemParam 的注册保留，仅撤菜单入口。
            yield return M("HMI 设计器", "HMI Designer", "Menu.Vision.UIDesign", "pane:Vision.UIDesign", "VectorRectangle", 26);
            yield return M("激光设置", "Laser Settings", "Menu.Vision.LaserSet", "pane:Vision.LaserSet", "Flash", 27);
        }

        private static MenuDefinition M(string name, string nameEn, string resourceKey, string wpfTypeName, string icon, int sort)
            => new()
            {
                Key = name,
                Name = name,
                NameEn = nameEn,
                ResourceKey = resourceKey,
                WpfTypeName = wpfTypeName,
                Icon = icon,
                Sort = sort,
                PluginId = "WhTechGP.Plugins.Vision",
            };

        // ------------------------------------------------------------ 停靠面板贡献

        public IEnumerable<DockPaneDefinition> GetDockPanes()
        {
            // ── 视觉主界面：独占整个用户区的单个 TabPage ──
            // 整体承载原版 DockView（自带 AvalonDock 四区：工具箱+流程树 / 图像+主界面 /
            // 日志+数据+模块输出+设备状态），与原版主界面 1:1 一致，且不与 GP 平台默认
            // 界面拼在同一停靠区。DockView 内部视图全部是 VM.Start 单例，主题/语言由
            // VisionBridge 统一驱动。
            yield return Pane("Vision.Vision", "视觉工作台", "Vision Workbench", "Menu.Vision.Workbench",
                "ImageMultiple", DockPaneKind.Document, "VM.Start.Views.Dock.DockView",
                canClose: false, autoShow: false, sort: 1);

            // 原版以 MetroWindow 弹出的功能页，平台内统一改为文档型 TabPage。
            // 视图主体/ViewModel/事件处理代码一行未改，仅外壳由 Window 换为 VisionPaneUserControl。
            yield return Pane("Vision.SolutionList", "方案列表", "Solutions", "Menu.Vision.SolutionList",
                "FileMultipleOutline", DockPaneKind.Document, "VM.Start.Views.SolutionListView", autoShow: false);
            yield return Pane("Vision.GlobalVar", "全局变量", "Global Variables", "Menu.Vision.GlobalVar",
                "Variable", DockPaneKind.Document, "VM.Start.Views.GlobalVarView", autoShow: false);
            yield return Pane("Vision.SystemParam", "系统参数", "System Parameters", "Menu.Vision.SystemParam",
                "CogOutline", DockPaneKind.Document, "VM.Start.Views.SystemParamView", autoShow: false);
            yield return Pane("Vision.CanvasSet", "画布设置", "Canvas Settings", "Menu.Vision.CanvasSet",
                "GridView", DockPaneKind.Document, "VM.Start.Views.CanvasSetView", autoShow: false);
            yield return Pane("Vision.CameraSet", "相机设置", "Camera Settings", "Menu.Vision.CameraSet",
                "Camera", DockPaneKind.Document, "VM.Start.Views.CameraSetView", autoShow: false);
            yield return Pane("Vision.CommunicationSet", "通讯设置", "Communication", "Menu.Vision.CommunicationSet",
                "LanConnect", DockPaneKind.Document, "VM.Start.Views.CommunicationSetView", autoShow: false);
            yield return Pane("Vision.HardwareConfig", "硬件配置", "Hardware Config", "Menu.Vision.HardwareConfig",
                "Chip", DockPaneKind.Document, "VM.Start.Views.HardwareConfigView", autoShow: false);
            yield return Pane("Vision.UIDesign", "HMI 设计器", "HMI Designer", "Menu.Vision.UIDesign",
                "VectorRectangle", DockPaneKind.Document, "VM.Start.Views.UIDesignView", autoShow: false);
            yield return Pane("Vision.LaserSet", "激光设置", "Laser Settings", "Menu.Vision.LaserSet",
                "Flash", DockPaneKind.Document, "VM.Start.Views.LaserSetView", autoShow: false);
        }

        private const string WorkbenchGroup = "Vision.Workbench";

        private static DockPaneDefinition Pane(
            string key, string title, string titleEn, string titleKey, string icon,
            DockPaneKind kind, string viewType,
            bool canClose = true, DockSide side = DockSide.Left,
            bool autoShow = true, double? width = null, double? height = null,
            string? group = null, int sort = 0)
        {
            return new DockPaneDefinition
            {
                Key = key,
                Title = title,
                TitleEn = titleEn,
                TitleKey = titleKey,
                Icon = icon,
                Kind = kind,
                WpfTypeName = viewType,
                CanClose = canClose,
                Side = side,
                AutoShow = autoShow,
                PreferredWidth = width,
                PreferredHeight = height,
                Sort = sort,
                GroupName = group,
                PluginId = "WhTechGP.Plugins.Vision",
                ContentFactory = () => VisionPaneHost.Wrap(
                    () =>
                    {
                        // 视觉视图全部是 VM.Start 里的单例（Ins），直接取现成实例
                        return viewType switch
                        {
                            "VM.Start.Views.Dock.DockView" => (object)VM.Start.Views.Dock.DockView.Ins,
                            "VM.Start.Views.SolutionListView" => VM.Start.Views.SolutionListView.Ins,
                            "VM.Start.Views.GlobalVarView" => VM.Start.Views.GlobalVarView.Ins,
                            "VM.Start.Views.SystemParamView" => VM.Start.Views.SystemParamView.Ins,
                            "VM.Start.Views.CanvasSetView" => VM.Start.Views.CanvasSetView.Ins,
                            "VM.Start.Views.CameraSetView" => VM.Start.Views.CameraSetView.Ins,
                            "VM.Start.Views.CommunicationSetView" => VM.Start.Views.CommunicationSetView.Ins,
                            "VM.Start.Views.HardwareConfigView" => VM.Start.Views.HardwareConfigView.Ins,
                            // UIDesignView 原版每次 new，没有 Ins；平台内缓存一份，避免重复构造设计器
                            "VM.Start.Views.UIDesignView" => _uiDesignView ??= new VM.Start.Views.UIDesignView(),
                            "VM.Start.Views.LaserSetView" => VM.Start.Views.LaserSetView.Ins,
                            _ => null,
                        };
                    },
                    title, key),
            };
        }

        // ------------------------------------------------------------ 内部

        /// <summary>
        /// 把视觉资源字典插到 Application 级最前（GP 自身词条在后加载、优先级更高）。
        /// 视觉面板内部由 VisionPaneHost 合并完整字典，此处仅兜底弹窗（MetroWindow）所需。
        /// </summary>
        private static void MergeVisionResources()
        {
            try
            {
                var app = Application.Current;
                if (app is null) return;

                var already = app.Resources.MergedDictionaries
                    .Any(d => d.Source is not null
                              && d.Source.OriginalString.Contains("VisionAppResources.xaml"));
                if (!already)
                {
                    app.Resources.MergedDictionaries.Insert(
                        0,
                        new ResourceDictionary
                        {
                            // 应用级用「精简版」（不带隐式样式），避免覆盖 GP 自身观感；
                            // 完整版由 VisionPaneHost 在面板局部合并。
                            Source = new Uri("pack://application:,,,/VM.Start;component/Vision/VisionAppResources.xaml"),
                        });
                }

                // 应用级字典也纳入换肤范围：视觉弹窗（MetroWindow）与面板共用同一套
                // MahApps 画刷覆盖，否则弹窗还是原版深紫、主界面已经跟了平台主题。
                var appLayer = app.Resources.MergedDictionaries
                    .FirstOrDefault(d => d.Source is not null
                                         && d.Source.OriginalString.Contains("VisionAppResources.xaml"));
                if (appLayer is not null) VisionThemeService.RegisterDictionary(appLayer);
                VisionThemeService.Refresh();

                // 只留一条可诊断日志（不再写临时文件）：确认应用级资源确实生效
                var accentOk = app.TryFindResource("MahApps.Brushes.AccentBase") is not null;
                var iconOk = app.TryFindResource("iconfont") is not null;
                Logger.AddLog(
                    $"视觉资源字典已合并（应用级字典 {app.Resources.MergedDictionaries.Count} 个，AccentBase={accentOk}，iconfont={iconOk}）",
                    (accentOk && iconOk) ? eMsgType.Success : eMsgType.Warn);
            }
            catch (Exception ex)
            {
                Logger.AddLog("视觉资源字典合并失败：" + ex.Message, eMsgType.Error);
            }
        }

        /// <summary>上一次下发权限时使用的用户名（用于识别登录/切换用户，同一用户不重复下发）。</summary>
        private static string _permissionUser = string.Empty;

        /// <summary>插件初始化时拿到的服务容器（登录后重新取用户上下文用）。</summary>
        private static IServiceProvider? _pluginServices;

        /// <summary>
        /// GP 登录后的权限重放：按 <c>ICurrentUserContext</c> 的角色把视觉域功能开关刷一遍。
        /// <para>
        /// 插件初始化发生在登录之前，此时 <c>ICurrentUserContext.UserName</c> 还是空的。
        /// 早期实现只信「此刻的用户名」，于是把空用户名当成非管理员，把「全局变量」页的
        /// 新建/保存/删除配方等按钮整体禁掉（IsEnabled 绑 RightControl.Ins.DeviceParam），
        /// 登录成管理员也不会再下发一次，用户看到的就是「按钮点了没反应」。
        /// </para>
        /// <para>
        /// 现在三处兜底，任一先到就先落权限：初始化时立刻试一次、拿不到就挂在
        /// <c>Application.Activated</c> 上等登录后第一次激活、以及每次打开视觉面板时
        /// （<see cref="VisionPaneHost"/> 构造）再刷一次——最后这条不依赖任何事件，
        /// 用户点开页面那一刻权限一定是对的。
        /// </para>
        /// </summary>
        private static void HookLoginPermission(IPluginContext context)
        {
            try
            {
                _pluginServices = context.Services;

                var app = Application.Current;
                if (app is null) return;

                if (ApplyPermissionFromCurrentUser()) return;

                app.Activated += (_, _) => ApplyPermissionFromCurrentUser();
            }
            catch
            {
            }
        }

        /// <summary>按当前登录用户下发视觉域权限；还不知道用户是谁时返回 false（保持待命）。</summary>
        internal static bool ApplyPermissionFromCurrentUser()
        {
            try
            {
                var user = _pluginServices?.GetService(typeof(WhTechGP.Core.Identity.ICurrentUserContext))
                           as WhTechGP.Core.Identity.ICurrentUserContext;
                var userName = user?.UserName ?? string.Empty;
                if (string.IsNullOrWhiteSpace(userName)) return false;

                var isAdmin = string.Equals(userName, "admin", StringComparison.OrdinalIgnoreCase)
                              || userName.Contains("管理员", StringComparison.Ordinal)
                              || userName.Contains("Developer", StringComparison.OrdinalIgnoreCase)
                              || userName.Contains("开发", StringComparison.Ordinal);
                // 用户名没变也要确认当前状态没被别人改回去（例如插件初始化时那条
                // 「未登录先按非管理员兜底」的异步下发晚于登录生效），否则会一直停在全禁用。
                if (string.Equals(userName, _permissionUser, StringComparison.Ordinal)
                    && RightControl.Ins.DeviceParam == isAdmin) return true;

                VisionHostRuntime.ApplyPermissionFromPlatform(isAdmin);
                _permissionUser = userName;
                Logger.AddLog($"视觉域权限已按登录用户下发：{userName}（管理员={isAdmin}）", eMsgType.Info);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>命令执行兜底：视觉命令异常只记日志/弹窗，绝不拖垮 GP 平台。</summary>
        /// <summary>
        /// 先确保「视觉工作台」TabPage 已打开（DockView 已实例化和布局已恢复），再执行动作。
        /// 运行界面等 DockView 内部文档必须在工作台打开后才能显示。
        /// </summary>
        private static void OpenWorkbenchThen(Action action)
        {
            try
            {
                if (_workspace is not null)
                    _workspace.OpenMenuPage(new NavigationItem
                    {
                        WpfTypeName = "pane:Vision.Vision",
                        DisplayName = "视觉工作台",
                        NameEn = "Vision Workbench",
                    });
                action();
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "打开视觉工作台失败", ShowDialog: false);
            }
        }

        /// <summary>
        /// 命令执行兜底：视觉命令异常只记日志/弹窗，绝不拖垮 GP 平台。
        /// internal 供工作台左上角按钮条（DockView）复用，保证与左侧菜单同一套跳过/审计语义。
        /// </summary>
        internal static void Guard(string name, Action action, bool audit = false, bool requireLicense = false)
        {
            // 自检/点击导航/截图模式：视觉命令多为模态弹窗，执行会卡死自动化流程，直接跳过
            if (VisionHostRuntime.SuppressDialogs)
            {
                Logger.AddLog("[自动验证模式] 跳过视觉命令：" + name, eMsgType.Info);
                return;
            }

            if (requireLicense && !LicenseGuard.IsActivated)
            {
                MessageView.Ins.MessageBoxShow("授权无效，不能执行：" + name, eMsgType.Warn);
                return;
            }

            try
            {
                action();
                if (audit) _bridge?.Audit("Vision." + name, name);
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, name + " 执行失败", ShowDialog: false);
                Logger.AddLog(name + " 执行失败：" + ex.Message, eMsgType.Error);
            }
        }
    }
}
