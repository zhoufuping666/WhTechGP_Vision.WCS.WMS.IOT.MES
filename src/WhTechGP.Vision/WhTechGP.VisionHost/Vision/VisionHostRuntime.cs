using Microsoft.Win32;
using EventMgrLib;
using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using VM.Start.Common;
using VM.Start.Common.Enums;
using VM.Start.Common.Helper;
using VM.Start.Common.Provide;
using VM.Start.Common.RightControl;
using VM.Start.Communacation;
using VM.Start.DataAccess;
using VM.Start.Dialogs.Views;
using VM.Start.Events;
using VM.Start.Localization;
using VM.Start.Models;
using VM.Start.PersistentData;
using VM.Start.Services;
using VM.Start.ViewModels;
using VM.Start.Views;
using VM.Start.Views.Dock;
using WhTechGP.Core.Simulation;

namespace VM.Start.Vision
{
    /// <summary>
    /// 视觉域运行时（ModuleHost）。
    /// <para>
    /// 在 WhTechGP 平台内替代原版 MainViewModel + MainView 承担的启动与命令职责：
    /// 插件扫描、系统配置、SQLite 初始化、方案自动加载、工具栏全部命令（新建/打开/保存方案、
    /// 运行一次/循环/停止、相机/通讯/硬件/系统参数/画布/全局变量/HMI/激光设置）。
    /// 原版绑定在 MainView 上的部分（热键、工具栏按钮着色、splash）由 GP 平台壳承担或省略。
    /// </para>
    /// </summary>
    public static class VisionHostRuntime
    {
        private static DispatcherTimer? _statusTimer;

        /// <summary>GP 平台模式下是否已完成启动链。</summary>
        public static bool Initialized { get; private set; }

        /// <summary>
        /// 对话框抑制开关：GP 自检/点击导航/截图模式（--selfcheck、--click-nav、--shot-*、--dump-menus）
        /// 下置 true——模态 ShowDialog 会卡死这些自动化流程，视觉弹窗一律跳过。
        /// </summary>
        public static bool SuppressDialogs { get; set; }

        /// <summary>
        /// 判定当前进程是否处于自动化验证模式（命令行探测）。
        /// <para>宿主 App 也会通过反射直接置 <see cref="SuppressDialogs"/>，两路兜底。</para>
        /// </summary>
        public static bool ShouldSuppressDialog()
        {
            if (SuppressDialogs) return true;
            try
            {
                var args = Environment.GetCommandLineArgs();
                return args.Any(a =>
                    a.Equals("--selfcheck", StringComparison.OrdinalIgnoreCase)
                    || a.Equals("--click-nav", StringComparison.OrdinalIgnoreCase)
                    || a.StartsWith("--shot", StringComparison.OrdinalIgnoreCase)
                    || a.Equals("--dump-menus", StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return false;
            }
        }

        /// <summary>启动链（GP 插件 InitializeAsync 在 UI 线程调用）。</summary>
        public static void Initialize()
        {
            if (Initialized) return;
            Initialized = true;

            // 自检/点击导航/截图等自动化模式：视觉命令（多为模态弹窗）一律跳过
            SuppressDialogs = ShouldSuppressDialog();

            // 全局仿真切换：开启瞬间断开已连接的真实相机，避免“开关已开、设备还在动”
            SimulationRuntime.Changed += OnSimulationRuntimeChanged;

            //【0.5】把视觉词条注册到平台默认 provider（键前缀 Vision.）。
            // 必须在任何视觉界面构造之前完成：XAML 里的 {lex:Loc} 在加载时立即解析，
            // 晚注册会让先加载的界面显示成 "Key: Vision.xxx" 裸键名。
            WhTechGP.Application.Services.PluginLocalization.Register(new VisionStringSource());

            //【0】工作目录锚定到 GP exe 目录：FilePaths/SQLiteHelper/方案路径全部按
            //     CurrentDirectory 相对解析，GP 进程的 CWD 不保证是 exe 目录。
            try
            {
                Environment.CurrentDirectory = AppContext.BaseDirectory;
            }
            catch
            {
            }

            //【0.2】视觉域 NLog 配置。
            // 原版把 NLog.config 放在 exe 根目录，NLog 启动时自动加载；迁移成插件后它躺在
            // plugins\ 里，NLog 找不到 —— 所有 Logger.AddLog 变成空操作，出错时既没有
            // Logs\Error 也没有界面提示，看起来就是「点了没反应」。这里显式加载一次。
            try
            {
                if (NLog.LogManager.Configuration == null)
                {
                    var candidates = new[]
                    {
                        Path.Combine(AppContext.BaseDirectory, "NLog.config"),
                        Path.Combine(AppContext.BaseDirectory, "plugins", "NLog.config"),
                        Path.Combine(AppContext.BaseDirectory, "Plugins", "NLog.config"),
                    };
                    var configPath = candidates.FirstOrDefault(File.Exists);
                    if (configPath is not null)
                        NLog.LogManager.Configuration = new NLog.Config.XmlLoggingConfiguration(configPath, false);
                }
            }
            catch
            {
            }

            //【1】加载系统配置文件（原版 App.OnStartup 第【3】步）
            // ConfigFile 目录由原版安装包预置；GP 部署没有，这里补齐（FilePaths 只建文件不建目录）
            try
            {
                System.IO.Directory.CreateDirectory(FilePaths.ConfigFilePath);
            }
            catch
            {
            }
            SystemConfig.Ins.LoadSystemConfig();

            //【1.5】加载 63 个视觉算法/设备插件（原版 App.OnStartup 第【5】步 PluginService.InitPlugin()）。
            // 关键：迁移成 GP 插件后 VM.Start.App.xaml 不再执行，若不在这里补调，
            // PluginDic_Module 始终为空 —— 表现为工具箱各分类下没有二级工具按钮、
            // 相机/轴卡/激光设备也无法扫描到。
            try
            {
                PluginService.InitPlugin();
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "视觉插件扫描失败", ShowDialog: false);
            }

            //【2】SQLite 数据库（原版 MainViewModel.LoadedCommand 第【6】步）
            try
            {
                SQLiteHelper.Ins.Init();
            }
            catch (Exception ex)
            {
                Logger.AddLog("视觉域 SQLite 初始化失败：" + ex.Message, eMsgType.Warn);
            }
            //【3】周期状态刷新（状态栏当前时间由 GP 承担，这里仅保持 EventMgr 订阅存活）
            _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _statusTimer.Tick += (_, _) => { }; //占位：保持 DispatcherTimer 生命周期，避免 GC
            _statusTimer.Start();
            //【4】方案自动加载 + 自动运行（原版 LoadedCommand 第【22】步）
            try
            {
                if (SystemConfig.Ins.SolutionAutoLoad && File.Exists(SystemConfig.Ins.SolutionPathText))
                {
                    OpenSolutionFile(SystemConfig.Ins.SolutionPathText);
                    if (SystemConfig.Ins.SolutionAutoRun)
                    {
                        Solution.Ins.StartRun();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "方案自动加载失败", ShowDialog: false);
            }

            //【4.4】没有任何方案时建一个默认流程。
            // 原版首次安装后由用户点「新建方案」才生成 Home / 主流程 / End 三个流程；
            // 搬进插件平台后现场往往没点过，流程栏就是空的：工具拖不进去（拖入时提示
            // 「当前流程为空，请先创建流程」）、右键没有模块可选、双击也没有对象可开参数窗。
            // 这里补一次静默初始化，保证工作台开箱即可拖拽/右键/双击。
            try
            {
                EnsureDefaultSolution();
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "初始化默认流程失败", ShowDialog: false);
            }
            //【4.5】恢复 DockView 默认四区布局：
            // DockView 中央文档区在原版 XAML 里是空的，靠 MainViewModel 的属性 setter
            // 把 LayoutDocument_Vision（9 分屏图像窗口）加进去。插件环境没有走原版
            // MainView.Loaded，须显式补一次，否则「视觉工作台」TabPage 中央空白。
            try
            {
                var _ = VM.Start.Views.Dock.DockView.Ins; // 先确保 DockView 已构造
                MainViewModel.Ins.VisibleOrHideView(true, "Vision", "LayoutDocument");
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "恢复视觉工作台布局失败", ShowDialog: false);
            }
            Logger.AddLog(Resource.SoftwareStartupSucceeded, eMsgType.Success);
        }

        // ------------------------------------------------------------ 方案文件

        /// <summary>
        /// 没有方案时建一份默认流程（等价原版「新建方案」，但不弹确认框）。
        /// 只在 <see cref="Solution.ProjectList"/> 为空时执行，绝不会覆盖现场已有方案。
        /// </summary>
        public static void EnsureDefaultSolution()
        {
            var solution = Solution.Ins;
            if (solution.CurrentProject != null || solution.ProjectList.Count > 0)
                return;

            solution.CreateProject(eProjectType.Process);
            solution.CreateProject(eProjectType.Process);
            solution.CreateProject(eProjectType.Process);
            if (solution.ProjectList.Count < 3)
                return;

            solution.ProjectList[0].ProjectInfo.ProcessName = "Home";
            solution.ProjectList[1].ProjectInfo.ProcessName = "主流程";
            solution.ProjectList[2].ProjectInfo.ProcessName = "End";

            // 默认停在「主流程」：工具拖入、右键、双击都作用于它。
            solution.CurrentProjectID = solution.ProjectList[1].ProjectInfo.ProjectID;
            solution.CurrentProject = solution.ProjectList[1];

            // 工具箱与流程栏各刷一遍（原版只刷工具箱自带的流程树）
            try { ToolView.Ins.UpdateTree(); } catch { }
            try { ProcessView.Ins.UpdateTree(); } catch { }

            Logger.AddLog("未检测到方案，已创建默认流程（Home / 主流程 / End）", eMsgType.Info);
        }

        public static void OpenSolutionFile(string fileName)
        {
            try
            {
                var bytes = File.ReadAllBytes(fileName);
                var encrypted = FlowEncryptionService.IsEncrypted(bytes);
                if (encrypted) bytes = FlowEncryptionService.Decrypt(bytes);

                Solution.Ins = SerializeHelp.BinDeserializeFromBytes<Solution>(bytes);
                if (Solution.Ins == null)
                    throw new InvalidDataException("方案文件无法解析。");

                MarkSolutionEncrypted(encrypted);
                Solution.Ins.LoadCommunacation();
                VisionView.Ins.ViewMode = Solution.Ins.ViewMode;
                ToolView.Ins.UpdateTree();
                Solution.Ins.CurrentProject = Solution.Ins.GetProjectById(Solution.Ins.CurrentProjectID);
                ProcessView.Ins.UpdateTree();
                UIDesignView.UpdateUIDesign(true);
                Logger.AddLog(
                    "解决方案加载成功：" + Path.GetFileName(fileName) + (encrypted ? "（已加密）" : ""),
                    eMsgType.Success,
                    isDispGrowl: true);
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "加载方案失败", ShowDialog: false);
                Logger.AddLog("加载方案失败：" + ex.Message, eMsgType.Error, isDispGrowl: true);
                MessageView.Ins.MessageBoxShow("方案加载失败：" + ex.Message, eMsgType.Warn);
            }
        }

        // ------------------------------------------------------------ 工具栏命令（与原版 NavOperateCommand 一一对应）

        public static void NewSolution()
        {
            Solution.Ins.CreateSolution();
        }

        public static void ShowSolutionList()
        {
            SolutionListView.Ins.ShowDialog();
        }

        public static void OpenSolution()
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "解决方案 (*.vm)|*.vm",
                DefaultExt = "vm",
            };
            if (openFileDialog.ShowDialog() == true)
            {
                var view = LoadingView.Ins;
                view.LoadingShow("加载项目中，请稍等...");
                try
                {
                    OpenSolutionFile(openFileDialog.FileName);
                }
                finally
                {
                    view.Close();
                }
            }
        }

        public static void SaveSolution()
        {
            foreach (var item in Solution.Ins.ProjectList)
            {
                if (item.GetThreadStatus())
                {
                    MessageView.Ins.MessageBoxShow("程序运行状态禁止保存方案！", eMsgType.Warn);
                    return;
                }
            }

            // 与 GP 工作目录约定一致：方案默认存放在用户文档目录下的 WhTechGP\Solutions
            var current = VisionBridge.CurrentSolutionPath;
            if (!string.IsNullOrEmpty(current) && File.Exists(current))
            {
                SaveSolutionTo(current);
            }
            else
            {
                var saveFileDialog = new SaveFileDialog
                {
                    Title = "另存为",
                    FileName = "Test.vm",
                    DefaultExt = ".vm",
                    Filter = "解决方案|*.vm",
                };
                if (saveFileDialog.ShowDialog() == true)
                {
                    VisionBridge.CurrentSolutionPath = saveFileDialog.FileName;
                    SaveSolutionTo(saveFileDialog.FileName);
                }
                else
                {
                    return;
                }
            }
            Logger.AddLog("解决方案保存成功！", eMsgType.Success, isDispGrowl: true);
        }

        private static void SaveSolutionTo(string fileName)
        {
            var bytes = SerializeHelp.BinSerializeToBytes(Solution.Ins);
            // 原本已加密的文件保存后仍保持加密；明文文件不会被偷偷加密
            if (FlowEncryptionService.IsEncryptedFile(fileName)) bytes = FlowEncryptionService.Encrypt(bytes);
            File.WriteAllBytes(fileName, bytes);
        }

        private static void MarkSolutionEncrypted(bool encrypted)
        {
            if (Solution.Ins?.ProjectList == null) return;
            foreach (var project in Solution.Ins.ProjectList)
                project.ProjectInfo.IsEncypt = encrypted;
        }

        /// <summary>加密当前方案文件；已是密文时跳过。</summary>
        public static bool EncryptCurrentSolution()
        {
            var path = VisionBridge.CurrentSolutionPath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                MessageView.Ins.MessageBoxShow("请先打开或保存方案，再执行加密。", eMsgType.Warn);
                return false;
            }
            try
            {
                if (FlowEncryptionService.IsEncryptedFile(path))
                {
                    MarkSolutionEncrypted(true);
                    Logger.AddLog("方案已是加密状态。", eMsgType.Info);
                    return true;
                }
                File.WriteAllBytes(path, FlowEncryptionService.Encrypt(SerializeHelp.BinSerializeToBytes(Solution.Ins)));
                MarkSolutionEncrypted(true);
                Logger.AddLog("方案已加密：" + Path.GetFileName(path), eMsgType.Success, isDispGrowl: true);
                return true;
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "加密方案失败", ShowDialog: false);
                MessageView.Ins.MessageBoxShow("加密失败：" + ex.Message, eMsgType.Warn);
                return false;
            }
        }

        /// <summary>解密当前方案文件；已是明文时跳过。</summary>
        public static bool DecryptCurrentSolution()
        {
            var path = VisionBridge.CurrentSolutionPath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                MessageView.Ins.MessageBoxShow("请先打开方案，再执行解密。", eMsgType.Warn);
                return false;
            }
            try
            {
                var bytes = File.ReadAllBytes(path);
                if (!FlowEncryptionService.IsEncrypted(bytes))
                {
                    MarkSolutionEncrypted(false);
                    Logger.AddLog("方案未加密，无需解密。", eMsgType.Info);
                    return true;
                }
                File.WriteAllBytes(path, FlowEncryptionService.Decrypt(bytes));
                MarkSolutionEncrypted(false);
                Logger.AddLog("方案已解密：" + Path.GetFileName(path), eMsgType.Success, isDispGrowl: true);
                return true;
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "解密方案失败", ShowDialog: false);
                MessageView.Ins.MessageBoxShow("解密失败：" + ex.Message, eMsgType.Warn);
                return false;
            }
        }

        /// <summary>批量解密方案目录下的所有加密 .vm 文件。</summary>
        public static int DecryptAllSolutions()
        {
            var path = VisionBridge.CurrentSolutionPath;
            var dir = !string.IsNullOrWhiteSpace(path) && File.Exists(path)
                ? Path.GetDirectoryName(path)
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "WhTechGP", "Solutions");
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return 0;

            int count = 0;
            foreach (var file in Directory.GetFiles(dir, "*.vm"))
            {
                try
                {
                    var bytes = File.ReadAllBytes(file);
                    if (!FlowEncryptionService.IsEncrypted(bytes)) continue;
                    File.WriteAllBytes(file, FlowEncryptionService.Decrypt(bytes));
                    count++;
                }
                catch (Exception ex)
                {
                    Logger.GetExceptionMsg(ex, "批量解密失败：" + Path.GetFileName(file), ShowDialog: false);
                }
            }
            MarkSolutionEncrypted(false);
            Logger.AddLog($"已解密 {count} 个方案文件。", eMsgType.Success, isDispGrowl: true);
            return count;
        }

        public static void RunOnce()
        {
            if (!LicenseGuard.IsActivated)
            {
                MessageView.Ins.MessageBoxShow("授权无效，不能运行流程。", eMsgType.Warn);
                return;
            }
            Solution.Ins.ExecuteOnce();
        }

        public static void RunCycle()
        {
            if (!LicenseGuard.IsActivated)
            {
                MessageView.Ins.MessageBoxShow("授权无效，不能运行流程。", eMsgType.Warn);
                return;
            }
            Solution.Ins.StartRun();
        }

        public static void Stop()
        {
            Solution.Ins.StopRun();
        }

        public static void ToggleQuickMode()
        {
            Solution.Ins.QuickMode = !Solution.Ins.QuickMode;
            Logger.AddLog(
                Solution.Ins.QuickMode ? "急速模式：开" : "急速模式：关",
                eMsgType.Info);
        }

        public static void ShowGlobalVar()
        {
            GlobalVarView.Ins.ShowDialog();
        }

        public static void ShowSystemParam()
        {
            SystemParamView.Ins.ShowDialog();
        }

        public static void ShowCanvasSet()
        {
            CanvasSetView.Ins.ShowDialog();
        }

        public static void ShowCameraSet()
        {
            CameraSetView.Ins.ShowDialog();
        }

        public static void ShowCommunicationSet()
        {
            CommunicationSetView.Ins.ShowDialog();
        }

        public static void ShowHardwareConfig()
        {
            if (HardwareConfigView.Ins.IsClosed)
            {
                HardwareConfigView.Ins.Show();
            }
            else
            {
                HardwareConfigView.Ins.Activate();
            }
        }

        /// <summary>显示 HMI 设计器（独立 TabPage）。</summary>
        public static void ShowUIDesign()
        {
            new UIDesignView().Show();
        }

        /// <summary>
        /// 显示主界面（运行界面）。主界面是 DockView 内部的 UIDesign 文档，
        /// 通过 MainViewModel 的布局开关显示，不另开 GP TabPage。
        /// </summary>
        public static void ShowUIDisplay()
        {
            MainViewModel.Ins.IsCheckedUIDesign = true;
        }

        public static void ShowLaserSet()
        {
            if (LaserSetView.Ins.IsClosed)
            {
                LaserSetView.Ins.Show();
            }
            else
            {
                LaserSetView.Ins.Activate();
            }
        }

        public static void ScreenCapture()
        {
            System.Drawing.Image image = CommonMethods.ScreenCapture();
            var sfd = new SaveFileDialog
            {
                Filter = "PNG图像|*.png|所有文件|*.*",
            };
            if (sfd.ShowDialog() == true)
            {
                if (string.IsNullOrEmpty(sfd.FileName)) return;
                image.Save(sfd.FileName, ImageFormat.Png);
            }
        }

        public static void ShowLicense()
        {
            if (EncryptionView.Ins.ConfirmLicense())
            {
                MessageView.Ins.MessageBoxShow("软件已激活!");
            }
            else
            {
                EncryptionView.Ins.ShowDialog();
            }
        }

        /// <summary>
        /// 软件授权检查。插件只判定并禁用流程运行，不关闭宿主进程；
        /// 签名令牌失效时仍允许进入界面，通过【软件授权】重新激活。
        /// </summary>
        public static bool CheckLicense()
        {
#if DEBUG
            LicenseGuard.MarkDebugActivated();
            return true;
#else
            if (EncryptionView.Ins.ConfirmLicense())
            {
                LicenseGuard.StartMonitor();
                EncryptionView.Ins.ProbationTime();
                return true;
            }

            EncryptionView.Ins.ShowDialog();
            if (!EncryptionView.RegisterSuccess && !EncryptionView.Ins.ConfirmLicense())
            {
                LicenseGuard.Deny("软件未激活。");
                MessageView.Ins.MessageBoxShow(
                    "软件未激活，视觉流程运行已禁用。请在【软件授权】中输入授权码。",
                    eMsgType.Warn);
                return false;
            }

            LicenseGuard.StartMonitor();
            EncryptionView.Ins.ProbationTime();
            return true;
#endif
        }

        /// <summary>
        /// GP 登录用户 → 视觉域权限映射（替代原版 MV 内置用户登录）。
        /// admin 角色 = 原版开发者（全开）；其余 = 原版操作员（只能运行/停止）。
        /// </summary>
        public static void ApplyPermissionFromPlatform(bool isAdmin)
        {
            RightControl.Ins.Open = true;
            RightControl.Ins.RunOnce = true;
            RightControl.Ins.RunCycle = true;
            RightControl.Ins.Stop = true;
            RightControl.Ins.OpenFile = true;
            RightControl.Ins.SaveFile = true;
            RightControl.Ins.Home = true;
            RightControl.Ins.IODebug = true;
            RightControl.Ins.View = isAdmin;
            RightControl.Ins.Edit = isAdmin;
            RightControl.Ins.Save = isAdmin;
            RightControl.Ins.NewSolution = isAdmin;
            RightControl.Ins.SolutionList = isAdmin;
            RightControl.Ins.GlobalVar = isAdmin;
            RightControl.Ins.UIDesign = isAdmin;
            RightControl.Ins.SystemConfig = isAdmin;
            RightControl.Ins.SystemParam = isAdmin;
            RightControl.Ins.DeviceParam = isAdmin;
            RightControl.Ins.CameraSet = isAdmin;
            RightControl.Ins.CommunicationSet = isAdmin;
            RightControl.Ins.HardwareConfig = isAdmin;
            RightControl.Ins.QuickMode = isAdmin;
            RightControl.Ins.Camera = isAdmin;
            RightControl.Ins.Temperature = isAdmin;
            RightControl.Ins.Barcode = isAdmin;
            RightControl.Ins.HeightSensor = isAdmin;
            RightControl.Ins.PressureSensor = isAdmin;
            RightControl.Ins.InputAndOutput = isAdmin;
            RightControl.Ins.ServoDebug = isAdmin;
            RightControl.Ins.OpenOrCloseCamera = isAdmin;
            RightControl.Ins.RedLight = isAdmin;
            RightControl.Ins.ManufactureParam = isAdmin;
            RightControl.Ins.TemplateLayout = isAdmin;
            RightControl.Ins.CameraSetting = isAdmin;
            RightControl.Ins.LaserDebug = isAdmin;
            RightControl.Ins.PowerDebug = isAdmin;
        }

        /// <summary>
        /// 全局仿真切换回调：开启时断开所有已连接的真实设备（相机 / 轴卡 / 激光器），保留虚拟设备。
        /// <para>
        /// 只断真实设备是刻意的：虚拟设备本来就没有物理风险，断掉反而让演示中断；
        /// 真实设备在仿真期间继续连接，会让人误以为「仿真也在控制真机」——
        /// 先连真轴卡再开仿真的场景尤其危险，运动指令会照常下发。
        /// </para>
        /// <para>
        /// 关闭仿真不自动重连：恢复哪个设备、按什么顺序连，属于现场判断，交回用户手动连接。
        /// </para>
        /// </summary>
        private static void OnSimulationRuntimeChanged(bool enabled)
        {
            if (!enabled) return;

            // 事件可能来自非 UI 线程（SimulationService 不保证线程），
            // 而设备集合与 Connected 都绑定在界面上，统一切回 UI 线程处理。
            var app = Application.Current;
            if (app != null && !app.Dispatcher.CheckAccess())
            {
                app.Dispatcher.Invoke(new Action(DisconnectRealDevices));
                return;
            }

            DisconnectRealDevices();
        }

        /// <summary>
        /// 断开所有真实设备，各类设备独立 try/catch：某一类失败不能连累另外两类。
        /// </summary>
        private static void DisconnectRealDevices()
        {
            var cameraCount = 0;
            var motionCount = 0;
            var laserCount = 0;
            var plcCount = 0;

            try
            {
                foreach (var camera in CameraSetViewModel.Ins.CameraModels.ToList())
                {
                    if (camera == null || camera.IsSimulationDevice || !camera.Connected) continue;
                    camera.DisConnectDev();
                    cameraCount++;
                }
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "仿真切换时断开真实相机失败", ShowDialog: false);
            }

            try
            {
                foreach (var motion in HardwareConfigViewModel.Ins.MotionModels.ToList())
                {
                    if (motion == null || motion.IsSimulationDevice || !motion.Connected) continue;

                    // Close() 只关句柄（ZMotion 关完把 Handle 置 0），不会改 Connected，
                    // 这里显式置位，设备状态灯才和实际一致。
                    motion.Close();
                    motion.Connected = false;
                    motionCount++;
                }
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "仿真切换时断开真实轴卡失败", ShowDialog: false);
            }

            try
            {
                foreach (var laser in LaserSetViewModel.Ins.LaserModels.ToList())
                {
                    if (laser == null || laser.IsSimulationDevice || !laser.IsInit) continue;
                    laser.Finish();
                    laserCount++;
                }
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "仿真切换时断开真实激光器失败", ShowDialog: false);
            }

            try
            {
                // 已连接的真实 PLC：断开后下次 PLC通讯 模块会走虚拟连接（ECommunacation.Connect 判定）
                foreach (var com in EComManageer.GetEcomList().ToList())
                {
                    if (com == null || !com.IsPLC || com.IsSimulated || !com.IsConnected) continue;
                    com.DisConnect();
                    plcCount++;
                }

                // 每次开启仿真都从干净寄存器开始，避免上一次仿真残留值污染本次判断
                PlcSimulationStore.ResetAll();
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "仿真切换时断开真实 PLC 失败", ShowDialog: false);
            }

            Logger.AddLog(
                $"全局仿真已开启：已断开真实相机 {cameraCount} 台、轴卡 {motionCount} 张、激光器 {laserCount} 台、PLC {plcCount} 个"
                    + "，仅虚拟设备可用。",
                eMsgType.Warn);
        }

        /// <summary>
        /// 关闭视觉域（GP 插件 ShutdownAsync）：停止流程、断开相机。
        /// 注意：不调用 CommonMethods.Exit（那是原版独立进程的强退路径，
        /// 会 Environment.Exit(0) 杀掉整个 GP 平台进程）。
        /// </summary>
        public static void Shutdown()
        {
            try
            {
                if (Solution.Ins.GetStates())
                {
                    Logger.AddLog("视觉流程仍在运行，已自动停止。", eMsgType.Warn);
                    Solution.Ins.StopRun();
                }
                EventMgr.Ins.GetEvent<SoftwareExitEvent>().Publish();
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "视觉域关闭异常", ShowDialog: false);
            }
        }
    }
}
