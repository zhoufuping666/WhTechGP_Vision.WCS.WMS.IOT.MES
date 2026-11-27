using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using VM.Start.Attributes;
using VM.Start.Common.Enums;
using VM.Start.Common.Provide;
using VM.Start.Core;
using VM.Start.Models;

namespace VM.Start.Services
{
    public class PluginService
    {
        /// <summary>
        /// 模块插件字典
        /// </summary>
        public static Dictionary<string, PluginsInfo> PluginDic_Module =
            new Dictionary<string, PluginsInfo>();

        /// <summary>
        /// 相机插件字典
        /// </summary>
        public static Dictionary<string, PluginsInfo> PluginDic_Camera =
            new Dictionary<string, PluginsInfo>();

        /// <summary>
        /// 激光插件字典
        /// </summary>
        public static Dictionary<string, PluginsInfo> PluginDic_Laser =
            new Dictionary<string, PluginsInfo>();

        /// <summary>
        /// 轴卡插件字典
        /// </summary>
        public static Dictionary<string, PluginsInfo> PluginDic_Motion =
            new Dictionary<string, PluginsInfo>();

        public static void InitPlugin()
        {
            // WhTechGP 平台模式：VM.Start.dll 与全部 Plugin.*.dll 同层部署在 GP 的插件目录
            //（AppContext.BaseDirectory = GP exe 目录\Plugins）。原版用 Environment.CurrentDirectory，
            // 在 GP 宿主进程里 CurrentDirectory 不可靠，统一改为程序集部署目录。
            string PlugInsDir = Path.Combine(AppContext.BaseDirectory, "Plugins");
            if (Directory.Exists(PlugInsDir) == false)
                PlugInsDir = Path.Combine(System.Environment.CurrentDirectory, "Plugins\\");
            if (Directory.Exists(PlugInsDir) == false)
                return; //判断是否存在

            //判断是否是UI.dll
            foreach (var dllFile in Directory.GetFiles(PlugInsDir))
            {
                try
                {
                    FileInfo fi = new FileInfo(dllFile);
                    //判断是否是Plugin.xxxxxxx.dll
                    if (!fi.Name.StartsWith("Plugin.") || !fi.Name.EndsWith(".dll"))
                        continue;

                    // 原版写法是 AppDomain.CurrentDomain.Load(Assembly.LoadFile(path).GetName())：
                    // 先 LoadFile 拿到程序集、再按名字加载一次。第二次按名加载要求 CLR 在默认上下文
                    // 的探测路径（宿主目录）里找得到同名 dll，而插件实际位于 Plugins 子目录，
                    // 于是抛 FileNotFoundException —— 表现为「插件明明在目录里却加载失败」。
                    // 改为直接装入默认加载上下文：既复用同一条依赖解析链（默认上下文 + AssemblyResolve 兜底），
                    // 又保证同一插件只有一份类型身份（CameraBase 的 IsAssignableFrom 判定才不会失效）。
                    Assembly assemPlugIn = LoadPluginAssembly(fi.FullName);

                    //判断是否继承ModuleBase或者CameraBase
                    foreach (Type type in assemPlugIn.GetTypes())
                    {
                        if (
                            typeof(ModuleBase).IsAssignableFrom(type)
                            || typeof(CameraBase).IsAssignableFrom(type)
                            || typeof(MotionBase).IsAssignableFrom(type)
                            || typeof(ILaserDevice).IsAssignableFrom(type)
                        ) //是ModuleBase或者CameraBase的子类
                        {
                            PluginsInfo info = new PluginsInfo();
                            //获取插件名称
                            if (GetPluginInfo(assemPlugIn, type, ref info))
                            {
                                if (info.Category == "相机")
                                {
                                    PluginDic_Camera[info.ModuleName] = info;
                                }
                                else if (info.Category == "轴卡")
                                {
                                    PluginDic_Motion[info.ModuleName] = info;
                                }
                                else if (info.Category == "激光")
                                {
                                    PluginDic_Laser[info.ModuleName] = info;
                                }
                                else
                                {
                                    PluginDic_Module[info.ModuleName] = info;
                                }
                            }
                            break;
                        }
                    }
                }
                catch (ReflectionTypeLoadException ex)
                {
                    // GetTypes() 失败的真正原因在 LoaderExceptions 里（缺失依赖/版本不匹配），
                    // 外层异常只有一句泛泛的提示，必须把内层逐个列出来才能定位是哪个插件、缺哪个程序集。
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("插件加载失败: " + Path.GetFileName(dllFile));
                    if (ex.LoaderExceptions != null)
                    {
                        foreach (var le in ex.LoaderExceptions)
                        {
                            if (le != null) sb.AppendLine(le.Message);
                        }
                    }
                    ReportFailure(Path.GetFileName(dllFile), sb.ToString());
                }
                catch (Exception ex)
                {
                    ReportFailure(Path.GetFileName(dllFile), ex.ToString());
                }
            }

            // 注册结果留痕：现场排查「某个相机型号在列表里选不到」时，先看这一行计数，
            // 就能区分是插件没加载，还是加载了但元数据（Category/DisplayName）不对。
            Logger.AddLog(
                $"视觉插件已注册：相机 {PluginDic_Camera.Count}、模块 {PluginDic_Module.Count}、"
                    + $"轴卡 {PluginDic_Motion.Count}、激光 {PluginDic_Laser.Count}",
                eMsgType.Info
            );

            // 失败汇总：单个插件（多为相机/轴卡 SDK 未部署）加载失败不应该让整个平台停住。
            // 自动化模式（--click-nav / --selfcheck / --shot-*）下完全不弹窗，只写日志，
            // 否则模态框会卡死无人值守流程。
            if (_failures.Count > 0)
            {
                var summary = string.Join("\n", _failures);
                // 只用非模态提示（日志 + Growl）：启动阶段弹模态框会把整个平台的初始化卡住，
                // 站点机无人值守时甚至等不到人点「确定」。缺哪个插件的明细在日志里可查。
                Logger.AddLog(
                    $"视觉插件加载失败 {_failures.Count} 个（已跳过，其余插件正常运行）：\n{summary}",
                    eMsgType.Warn,
                    isDispGrowl: !Vision.VisionHostRuntime.SuppressDialogs);
            }
        }

        private static readonly List<string> _failures = new();

        /// <summary>
        /// 把插件 dll 装入<b>默认</b>加载上下文。
        /// <para>
        /// 不用 <c>AppDomain.CurrentDomain.Load(name)</c>：那条路要求程序集能按名字在宿主目录探测到，
        /// 而插件在 <c>Plugins/</c> 子目录，必然 FileNotFoundException（Plugin.CameraVirtual 就是这样被跳过的）。
        /// 也不用 <c>Assembly.LoadFile</c>：.NET Core 下它每次开一个隔离上下文，插件里的
        /// <c>CameraBase</c>/<c>CvImage</c> 会与宿主各持一份类型，插件虽然「加载成功」但被
        /// <c>IsAssignableFrom</c> 判掉，更隐蔽。
        /// </para>
        /// <para>同一路径重复加载返回缓存实例；同名程序集已存在时直接复用，避免两份类型身份。</para>
        /// </summary>
        private static Assembly LoadPluginAssembly(string path)
        {
            string simpleName = Path.GetFileNameWithoutExtension(path);
            foreach (var loaded in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (
                    string.Equals(loaded.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase)
                )
                    return loaded;
            }

            return System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(
                Path.GetFullPath(path)
            );
        }

        /// <summary>记录单个插件加载失败：写日志 + 汇总清单，绝不逐条弹模态框。</summary>
        private static void ReportFailure(string fileName, string detail)
        {
            _failures.Add($"{fileName}：{FirstLine(detail)}");
            Logger.AddLog($"视觉插件加载失败 {fileName}：{detail}", eMsgType.Warn);

            static string FirstLine(string text)
            {
                var line = text.Split('\n').FirstOrDefault(l => !string.IsNullOrWhiteSpace(l));
                return (line ?? string.Empty).Trim();
            }
        }

        /// <summary>
        /// 获取插件类别
        /// </summary>
        /// <param name="type"></param>
        /// <returns></returns>
        public static bool GetPluginInfo(Assembly assemPlugIn, Type type, ref PluginsInfo info)
        {
            try
            {
                System.Attribute[] attributeObjs = System.Attribute.GetCustomAttributes(type);
                foreach (var item in attributeObjs)
                {
                    if (item is ModuleImageNameAttribute)
                    {
                        info.ImageName = (item as ModuleImageNameAttribute).ImageName;
                    }
                    else if (item is CategoryAttribute)
                    {
                        info.Category = (item as CategoryAttribute).Category;
                    }
                    else if (item is DisplayNameAttribute)
                    {
                        info.ModuleName = (item as DisplayNameAttribute).DisplayName;
                    }
                }
                info.ModuleType = type;

                //判断是否包含 ModuleViewBase
                foreach (Type tempType in assemPlugIn.GetTypes())
                {
                    if (typeof(ModuleViewBase).IsAssignableFrom(tempType)) //是ModuleViewBase的子类
                    {
                        info.ModuleViewType = tempType;
                        return true;
                    }
                }
                return true;
            }
            catch (Exception ex) { }
            return false;
        }
    }
}