using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization.Formatters.Binary;
using VM.OpenCv.Config;

namespace WhTechGP.Tools.ConvertLegacyVm
{
    /// <summary>
    /// 历史 .vm 方案转换器：把 Halcon 版方案（依赖 VM.Halcon / halcondotnet / H* 类型）
    /// 转换为整合后 OpenCV 版视觉系统（VM.OpenCv / OpenCvDotNet / Cv* 类型）可识别的方案。
    ///
    /// 原理：系统内置的 <see cref="LegacyAssemblyBinder"/> 在反序列化时把旧程序集/命名空间/类名
    /// 映射到新名；本工具用它读出旧方案对象图，再用当前类型重新序列化写盘，
    /// 从而把"读时兼容"固化为"存盘即新版"，之后不再依赖 Binder。
    ///
    /// 用法：
    ///   WhTechGP.Tools.ConvertLegacyVm.exe [源目录] [目标目录] [年份] [月份]
    ///   默认：源=原系统 TestFiles，目标=本仓 converted-2023-08，年份/月份=2023/8
    ///
    /// 前置条件（缺一不可，否则反序列化失败）：
    ///   1) VM.Start 的 LinkVarModel.TextChanged 必须 [NonSerialized]（历史方案存过委托）。
    ///   2) VM.Start 的 ECommunacation.ReceiveString 必须 [field: NonSerialized]（同上）。
    ///   3) VM.OpenCv 的 RImage 必须 [Serializable]（实现 ISerializable 但曾漏标记）。
    ///   以上三处均已在本仓修复。
    /// </summary>
    internal class Program
    {
        // 运行时按名字加载插件程序集：历史方案里固化了各插件的模块类型，
        // 反序列化必须能解析到当前编译出的同名插件。
        private static string _pluginDir;

        private static void Main(string[] args)
        {
            var binRoot = AppContext.BaseDirectory;
            // 优先用 Presentation 部署目录（插件齐全），其次用exe自身目录
            _pluginDir = FindPluginDir(binRoot);
            if (!string.IsNullOrEmpty(_pluginDir))
            {
                AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
            }

            var src = args.Length > 0 ? args[0] : @"D:\WorkBuddy\VS2022MachineVision\TestFiles";
            var dst = args.Length > 1 ? args[1] : @"D:\WorkBuddy\WhTechGP\converted-2023-08";
            int year = args.Length > 2 ? int.Parse(args[2]) : 2023;
            int month = args.Length > 3 ? int.Parse(args[3]) : 8;

            if (!Directory.Exists(src))
            {
                Console.WriteLine($"源目录不存在：{src}");
                return;
            }
            Directory.CreateDirectory(dst);

            Console.WriteLine($"源目录：{src}");
            Console.WriteLine($"目标目录：{dst}");
            Console.WriteLine($"筛选：{year} 年 {month} 月保存的 .vm");
            Console.WriteLine(new string('=', 60));

            int ok = 0, fail = 0;
            foreach (var file in Directory.GetFiles(src, "*.vm"))
            {
                var dt = File.GetLastWriteTime(file);
                if (dt.Year != year || dt.Month != month) continue;

                var name = Path.GetFileName(file);
                try
                {
                    object obj;
                    var readFmt = new BinaryFormatter { Binder = new LegacyAssemblyBinder() };
                    using (var fs = File.OpenRead(file))
                        obj = readFmt.Deserialize(fs);

                    // 新方案默认绑定海康相机（迈德SDK测试.vm 是迈德专用演示，保留原相机）。
                    bool cameraBound = BindDefaultHikVisionCamera(obj, name, out string cameraNote);

                    var outPath = Path.Combine(dst, name);
                    using (var fs = File.Create(outPath))
                        new BinaryFormatter().Serialize(fs, obj);

                    Console.WriteLine($"OK   {name,-30} -> {new FileInfo(outPath).Length,10} bytes" +
                        (cameraBound ? "  [相机: " + cameraNote + "]" : ""));
                    ok++;
                }
                catch (Exception ex)
                {
                    string msg = ex.Message;
                    var inner = ex.InnerException;
                    while (inner != null) { msg = inner.Message; inner = inner.InnerException; }
                    Console.WriteLine($"FAIL {name,-30} : {Truncate(msg)}");
                    fail++;
                }
            }

            Console.WriteLine(new string('=', 60));
            Console.WriteLine($"转换完成：成功 {ok}，失败 {fail}");
        }

        private static string FindPluginDir(string binRoot)
        {
            var candidate = Path.GetFullPath(Path.Combine(binRoot, "..", "..", "..", "..", "..",
                "src", "WhTechGP.Presentation", "bin", "Debug", "net8.0-windows", "Plugins"));
            if (Directory.Exists(candidate)) return candidate;
            var self = Path.Combine(binRoot, "Plugins");
            return Directory.Exists(self) ? self : null;
        }

        private static Assembly ResolveAssembly(object sender, ResolveEventArgs e)
        {
            var simpleName = new AssemblyName(e.Name).Name;
            foreach (var dir in new[] { AppContext.BaseDirectory, _pluginDir })
            {
                if (string.IsNullOrEmpty(dir)) continue;
                var path = Path.Combine(dir, simpleName + ".dll");
                if (File.Exists(path))
                {
                    try { return Assembly.LoadFrom(path); }
                    catch { /* 加载失败继续找下一个候选 */ }
                }
            }
            return null;
        }

        /// <summary>
        /// 转换后的新方案默认把采集模块相机改为海康相机。
        /// 迈德SDK测试.vm 是迈德专用演示方案，保留其原相机不动。
        /// </summary>
        private static bool BindDefaultHikVisionCamera(object solution, string vmName, out string note)
        {
            note = "";
            try
            {
                if (vmName.IndexOf("迈德", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    note = "保留迈德（专用方案）";
                    return false;
                }

                var tSolution = solution.GetType();
                var csv = GetValue(solution, "CameraSetViewModel");
                if (csv == null) return false;
                var models = GetValue(csv, "CameraModels") as System.Collections.IList;
                if (models == null) return false;

                // 没有采集图像模块（相机采集）的方案不需要绑定
                var projects = GetValue(solution, "ProjectList") as System.Collections.IEnumerable;
                if (projects == null) return false;
                bool hasGrab = false;
                foreach (var project in projects)
                {
                    var modules = GetValue(project, "ModuleList") as System.Collections.IEnumerable;
                    if (modules == null) continue;
                    foreach (var module in modules)
                    {
                        if ((module.GetType().FullName ?? "").IndexOf("Plugin.GrabImage", StringComparison.OrdinalIgnoreCase) >= 0)
                        { hasGrab = true; break; }
                    }
                    if (hasGrab) break;
                }
                if (!hasGrab) return false;

                object hik = CreateHikCamera();
                if (hik == null) return false;
                SetMember(hik, "CameraNo", "Dev1");
                SetMember(hik, "CameraType", "海康相机");
                SetMember(hik, "SerialNo", "");
                SetMember(hik, "CameraIP", "");
                SetMember(hik, "Remarks", "默认海康相机，请在相机设置中绑定序列号");
                SetMember(hik, "ExposeTime", 10000f);
                SetMember(hik, "Gain", 0f);

                models.Clear();
                models.Add(hik);
                SetMember(csv, "SelectedCameraModel", hik);

                foreach (var project in projects)
                {
                    var modules = GetValue(project, "ModuleList") as System.Collections.IEnumerable;
                    if (modules == null) continue;
                    foreach (var module in modules)
                    {
                        if ((module.GetType().FullName ?? "").IndexOf("Plugin.GrabImage", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        SetMember(module, "CameraModels", models);
                        SetMember(module, "SelectedCameraModel", hik);
                    }
                }
                note = "海康相机";
                return true;
            }
            catch (Exception ex)
            {
                note = "绑定失败:" + Truncate(ex.Message);
                return false;
            }
        }

        private static object CreateHikCamera()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType("Plugin.CameraHikVision.CameraHikVision", false);
                if (t != null) return Activator.CreateInstance(t);
            }
            var loaded = Assembly.Load("Plugin.CameraHikVision");
            var type = loaded.GetType("Plugin.CameraHikVision.CameraHikVision", false);
            return type == null ? null : Activator.CreateInstance(type);
        }

        private static object GetValue(object obj, string name)
        {
            if (obj == null) return null;
            const BindingFlags f = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            var p = obj.GetType().GetProperty(name, f);
            if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(obj);
            var field = obj.GetType().GetField(name, f);
            return field?.GetValue(obj);
        }

        private static void SetMember(object obj, string name, object value)
        {
            if (obj == null) return;
            const BindingFlags f = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
            var p = obj.GetType().GetProperty(name, f);
            if (p != null && p.CanWrite)
            {
                p.SetValue(obj, p.PropertyType.IsInstanceOfType(value) ? value
                    : Convert.ChangeType(value, p.PropertyType));
                return;
            }
            var field = obj.GetType().GetField(name, f);
            if (field != null) field.SetValue(obj, field.FieldType.IsInstanceOfType(value) ? value
                : Convert.ChangeType(value, field.FieldType));
        }

        private static string Truncate(string s) =>
            s == null ? "(no message)" : (s.Length > 110 ? s.Substring(0, 110) + "..." : s);
    }
}
