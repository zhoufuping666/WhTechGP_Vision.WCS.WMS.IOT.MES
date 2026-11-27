using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;

// 把转换后的新方案中采集图像模块的默认相机改为海康相机。
// 用法：BindHikCamera.exe <vmPath> [runtimeDir] [pluginsDir]
// 环境变量 BIND_HIK_VERIFY=1 时只验证、不修改。
internal static class Program
{
    private static readonly List<string> SearchDirs = new List<string>();
    private static string _vmPath;
    private static StreamWriter _log;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.Error.WriteLine("usage: BindHikCamera <vmPath> [runtimeDir] [pluginsDir]");
            return 2;
        }
        _vmPath = Path.GetFullPath(args[0]);
        string runtimeDir = args.Length > 1 ? Path.GetFullPath(args[1])
            : @"D:\WorkBuddy\WhTechGP\src\WhTechGP.Presentation\bin\Debug\net8.0-windows";
        string pluginsDir = args.Length > 2 ? Path.GetFullPath(args[2]) : Path.Combine(runtimeDir, "Plugins");
        bool verify = Environment.GetEnvironmentVariable("BIND_HIK_VERIFY") == "1";

        string logPath = Path.ChangeExtension(_vmPath, ".bind-hik.log");
        _log = new StreamWriter(logPath, false, Encoding.UTF8) { AutoFlush = true };
        Log("vm=" + _vmPath + " verify=" + verify);

        try
        {
            if (Application.Current == null) new Application();
            SearchDirs.Add(runtimeDir);
            SearchDirs.Add(pluginsDir);
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            LoadAll(runtimeDir, false);
            LoadAll(pluginsDir, true);

            var tSolution = FindType("VM.Start.Services.Solution");
            var tHelper = FindType("VM.Start.Common.Helper.SerializeHelp");
            var tHik = FindType("Plugin.CameraHikVision.CameraHikVision");
            if (tSolution == null || tHelper == null || tHik == null)
                throw new InvalidOperationException("缺少 Solution / SerializeHelp / CameraHikVision 类型");

            var deserialize = tHelper.GetMethod("BinDeserialize", BindingFlags.Public | BindingFlags.Static);
            object solution = deserialize.MakeGenericMethod(tSolution).Invoke(null, new object[] { _vmPath });
            if (solution == null) throw new InvalidOperationException("方案反序列化失败");
            SetStatic(tSolution, "Ins", solution);

            var csv = GetValue(solution, "CameraSetViewModel");
            if (csv == null)
            {
                var tCsv = FindType("VM.Start.ViewModels.CameraSetViewModel");
                csv = Activator.CreateInstance(tCsv);
                SetMember(solution, "CameraSetViewModel", csv);
            }
            var models = GetValue(csv, "CameraModels") as IList;
            if (models == null) throw new InvalidOperationException("CameraModels 集合不存在");

            if (verify)
            {
                Verify(models, solution);
                return 0;
            }

            // 备份原方案（BinaryFormatter 保存无原子替换，必须先备份）
            string backup = _vmPath + ".bak-before-hik";
            File.Copy(_vmPath, backup, true);
            Log("已备份 " + backup);

            object hik = Activator.CreateInstance(tHik);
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
            Log("相机列表已替换为 1 台海康相机");

            int changed = RetargetGrabModules(solution, models, hik);
            Log("已改采集模块数=" + changed);

            var save = tHelper.GetMethod("BinSerializeAndSaveFile", BindingFlags.Public | BindingFlags.Static);
            save.MakeGenericMethod(tSolution).Invoke(null, new object[] { solution, _vmPath });
            Log("方案已保存");

            Verify(models, solution);
            return 0;
        }
        catch (Exception ex)
        {
            Log("FAIL " + ex);
            Console.Error.WriteLine("FAIL " + Unwrap(ex).Message);
            return 1;
        }
    }

    private static int RetargetGrabModules(object solution, IList models, object hik)
    {
        int count = 0;
        var projects = GetValue(solution, "ProjectList") as IEnumerable;
        if (projects == null) return 0;
        foreach (object project in projects)
        {
            var modules = GetValue(project, "ModuleList") as IEnumerable;
            if (modules == null) continue;
            foreach (object module in modules)
            {
                string fullName = module.GetType().FullName ?? "";
                if (fullName.IndexOf("Plugin.GrabImage", StringComparison.OrdinalIgnoreCase) < 0) continue;
                SetMember(module, "CameraModels", models);
                SetMember(module, "SelectedCameraModel", hik);
                var sourceProp = module.GetType().GetProperty("ImageSource", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (sourceProp != null)
                {
                    // eImageSource.相机采集 = 2，保持原方案的采集方式
                    if (Convert.ToInt32(sourceProp.GetValue(module)) != 2)
                        sourceProp.SetValue(module, Enum.ToObject(sourceProp.PropertyType, 2));
                }
                count++;
                Log("采集模块已绑定海康相机: " + GetValue(GetValue(module, "ModuleParam"), "ModuleName"));
            }
        }
        return count;
    }

    private static void Verify(IList models, object solution)
    {
        Log("---- 验证 ----");
        Log("相机列表数量=" + models.Count);
        foreach (object camera in models)
        {
            Log("相机: type=" + camera.GetType().FullName +
                " CameraNo=" + GetValue(camera, "CameraNo") +
                " CameraType=" + GetValue(camera, "CameraType") +
                " SerialNo=" + GetValue(camera, "SerialNo") +
                " ExposeTime=" + GetValue(camera, "ExposeTime"));
        }
        var projects = GetValue(solution, "ProjectList") as IEnumerable;
        if (projects == null) return;
        foreach (object project in projects)
        {
            var modules = GetValue(project, "ModuleList") as IEnumerable;
            if (modules == null) continue;
            foreach (object module in modules)
            {
                string fullName = module.GetType().FullName ?? "";
                if (fullName.IndexOf("Plugin.GrabImage", StringComparison.OrdinalIgnoreCase) < 0) continue;
                object cam = GetValue(module, "SelectedCameraModel");
                Log("采集模块 " + GetValue(GetValue(module, "ModuleParam"), "ModuleName") +
                    " 绑定相机=" + (cam == null ? "null" : cam.GetType().FullName));
            }
        }
    }

    private static void Log(string text)
    {
        _log.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + text);
        Console.WriteLine(text);
    }

    private static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        string simple = new AssemblyName(args.Name).Name;
        foreach (string dir in SearchDirs)
            foreach (string ext in new[] { ".dll", ".exe" })
            {
                string p = Path.Combine(dir, simple + ext);
                if (File.Exists(p))
                    try { return Assembly.LoadFrom(p); } catch { }
            }
        return null;
    }

    private static void LoadAll(string dir, bool pluginsOnly)
    {
        if (!Directory.Exists(dir)) return;
        foreach (string file in Directory.GetFiles(dir, "*.dll")
            .Where(f => pluginsOnly == Path.GetFileName(f).StartsWith("Plugin.", StringComparison.OrdinalIgnoreCase)))
        {
            try { Assembly.LoadFrom(file); }
            catch (BadImageFormatException) { }
            catch { }
        }
        if (!pluginsOnly)
            foreach (string file in Directory.GetFiles(dir, "*.exe"))
            {
                try { Assembly.LoadFrom(file); } catch { }
            }
    }

    private static Type FindType(string fullName)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType(fullName, false);
            if (t != null) return t;
        }
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(x => x != null).ToArray(); }
            catch { continue; }
            var t = types.FirstOrDefault(x => x.FullName == fullName);
            if (t != null) return t;
        }
        return null;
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
            p.SetValue(obj, CoerceValue(value, p.PropertyType));
            return;
        }
        var field = obj.GetType().GetField(name, f);
        if (field != null) field.SetValue(obj, CoerceValue(value, field.FieldType));
    }

    private static void SetStatic(Type type, string name, object value)
    {
        const BindingFlags f = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        var field = type.GetField(name, f);
        if (field != null) { field.SetValue(null, value); return; }
        type.GetProperty(name, f)?.SetValue(null, value, null);
    }

    private static object CoerceValue(object value, Type target)
    {
        if (value == null || target.IsInstanceOfType(value)) return value;
        if (value is Enum) return value;
        return System.Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
    }

    private static Exception Unwrap(Exception ex)
    {
        return ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
    }
}
