using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;

// 通用流程对比宿主：同一份源码由两个 csproj 分别编译，
// 一侧加载 VS2022MachineVision/OutputExe 的独立 OpenCV 系统 DLL，
// 另一侧加载 WhTechGP 插件整合后的 DLL。
// 用法：FlowCompare.exe <vm> <image> <output.json> <runtimeDir> [pluginsDir] [tag]
internal static class Program
{
    private static readonly List<string> SearchDirs = new List<string>();
    private static TextWriter _log;
    private static string _tag;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length < 4)
        {
            Console.Error.WriteLine("usage: FlowCompare <vm> <image> <output.json> <runtimeDir> [pluginsDir] [tag]");
            return 2;
        }

        string vmPath = Path.GetFullPath(args[0]);
        string imagePath = Path.GetFullPath(args[1]);
        string outJson = Path.GetFullPath(args[2]);
        string runtimeDir = Path.GetFullPath(args[3]);
        string pluginsDir = args.Length > 4 ? Path.GetFullPath(args[4]) : Path.Combine(runtimeDir, "Plugins");
        _tag = args.Length > 5 ? args[5] : "run";

        Directory.CreateDirectory(Path.GetDirectoryName(outJson));
        _log = new StreamWriter(Path.ChangeExtension(outJson, ".log"), false, Encoding.UTF8) { AutoFlush = true };
        Log("tag=" + _tag);
        Log("vm=" + vmPath + " exists=" + File.Exists(vmPath));
        Log("image=" + imagePath + " exists=" + File.Exists(imagePath));
        Log("runtime=" + runtimeDir + " plugins=" + pluginsDir);

        // BinDeserialize 内部会把真实异常吞掉并走 UI 弹窗路径（无界面时直接炸在 ControlzEx 上）。
        // 用 FirstChanceException 抓住首次抛出，才能看到“方案为什么加载失败”的真正原因。
        int firstChanceLogged = 0;
        AppDomain.CurrentDomain.FirstChanceException += (s, e) =>
        {
            var ex = e.Exception;
            if (ex is FileNotFoundException || ex is FileLoadException || ex is BadImageFormatException) return;
            // 插件扫描期的 ReflectionTypeLoadException 属噪声（缺 GxIAPINET 等可选 SDK），不记
            if (ex is ReflectionTypeLoadException) return;
            if (firstChanceLogged >= 40) return;
            firstChanceLogged++;
            Log("[首次异常] " + ex.GetType().Name + ": " + ex.Message);
            if (ex.StackTrace != null)
            {
                foreach (var line in ex.StackTrace.Split('\n'))
                {
                    string t = line.Trim();
                    if (t.StartsWith("at VM.Start") || t.StartsWith("at Plugin")) Log("    " + t);
                }
            }
        };

        try
        {
            // WPF Dispatcher 必须存在：Solution.SetIsEnable / 模块视图都依赖 Application.Current。
            if (Application.Current == null) new Application();

            SearchDirs.Add(runtimeDir);
            SearchDirs.Add(pluginsDir);
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;

            LoadAssemblies(runtimeDir, false);
            if (Directory.Exists(pluginsDir)) LoadAssemblies(pluginsDir, true);

            // FLOWCOMPARE_KEEP_CAMERA=1：保持采集模块“相机采集”并打开全局仿真，
            // 用于端到端验证“相机未连接 → 回退 ConfigFile/SimImages 仿真图片”链路。
            if (Environment.GetEnvironmentVariable("FLOWCOMPARE_KEEP_CAMERA") == "1")
            {
                var tSim = FindType("WhTechGP.Core.Simulation.SimulationRuntime");
                tSim?.GetMethod("Apply", BindingFlags.Public | BindingFlags.Static)
                    ?.Invoke(null, new object[] { true, "flowcompare" });
                Log("全局仿真已开启（KEEP_CAMERA 测试模式，采集模块保持相机采集）");
            }

            var tSolution = FindType("VM.Start.Services.Solution");
            var tHelper = FindType("VM.Start.Common.Helper.SerializeHelp");
            if (tSolution == null || tHelper == null)
                throw new InvalidOperationException("未找到 VM.Start.Services.Solution / SerializeHelp");

            Log("Solution=" + tSolution.Assembly.FullName);
            Log("SerializeHelp=" + tHelper.Assembly.FullName);

            // 方案里固化的采集模块类型（如 Plugin.CameraHikVision）必须先能在本进程解析，
            // 否则 BinaryFormatter 会抛“Unable to load type”，且真实原因被 UI 弹窗路径吃掉。
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name.IndexOf("Camera", StringComparison.OrdinalIgnoreCase) >= 0)
                    Log("已加载相机程序集=" + asm.GetName().Name + " " + asm.GetName().Version);
            }
            string hikProbe = Path.Combine(runtimeDir, "Plugin.CameraHikVision.dll");
            if (File.Exists(hikProbe))
            {
                try
                {
                    var a = Assembly.LoadFrom(hikProbe);
                    var t = a.GetType("Plugin.CameraHikVision.CameraHikVision", false);
                    Log("相机插件探测: 加载成功 type=" + (t == null ? "null" : t.FullName));
                }
                catch (Exception ex)
                {
                    Log("相机插件探测: 失败 " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            else
            {
                Log("相机插件探测: 文件不存在 " + hikProbe);
            }

            var deserialize = tHelper.GetMethod("BinDeserialize", BindingFlags.Public | BindingFlags.Static);
            if (deserialize == null) throw new InvalidOperationException("SerializeHelp.BinDeserialize 不存在");
            object solution = deserialize.MakeGenericMethod(tSolution).Invoke(null, new object[] { vmPath });
            if (solution == null) throw new InvalidOperationException("BinDeserialize 返回 null（方案加载失败）");

            SetStatic(tSolution, "Ins", solution);
            Log("方案已加载");

            TryInvoke(solution, "LoadCommunacation");
            SetMember(solution, "QuickMode", true);

            object project = ResolveProject(solution);
            if (project == null) throw new InvalidOperationException("无法取得 CurrentProject");
            Log("流程=" + GetValue(project, "ProjectInfo") + " 模块数=" + CountModules(project));

            EnsureWindowControls();
            int grabModules = 0;
            if (Environment.GetEnvironmentVariable("FLOWCOMPARE_KEEP_CAMERA") != "1")
            {
                grabModules = Environment.GetEnvironmentVariable("FLOWCOMPARE_KEEP_IMAGEPATH") == "1"
                    ? SwitchToSpecifiedKeepPath(project)
                    : RetargetGrabModules(project, imagePath);
            }
            Log("改为指定图像的采集模块数=" + grabModules);
            DiagnoseModels(project);
            if (Environment.GetEnvironmentVariable("FLOWCOMPARE_NEUTRALIZE_MATCH") == "1")
                Log("中立化模板匹配模块数=" + NeutralizeMatching(project));

            // FLOWCOMPARE_REBUILD_MODEL=<图片路径>：原始 Halcon 模板点集未迁移时，
            // 用指定仿真图调用模块自身的 CreateModel() 重建模板，验证功能可恢复。
            string rebuildImage = Environment.GetEnvironmentVariable("FLOWCOMPARE_REBUILD_MODEL");
            if (!string.IsNullOrEmpty(rebuildImage) && File.Exists(rebuildImage))
                RebuildShapeModels(project, rebuildImage);

            if (Environment.GetEnvironmentVariable("FLOWCOMPARE_STEP_MODE") == "1")
            {
                RunModulesStepByStep(project);
            }
            else
            {
                // ExecuteOnce 是 Solution 层的自动运行入口（RunOnce），与 UI「单次运行」按钮同一路径。
                TryInvoke(solution, "ExecuteOnce");
                WaitForCycle(project);
            }

            DumpGrabDiagnostics(project);
            DiagnoseLinks(project);
            DumpMatchDiagnostics(project);

            // FLOWCOMPARE_SMOKE=1：模块全覆盖冒烟测试。加载方案搭好真实 Solution 上下文后，
            // 实例化插件 DLL 里所有 ModuleBase 派生模块，逐个调用 ExeModule()，记录 OK/NG/异常。
            string smokeJson = Environment.GetEnvironmentVariable("FLOWCOMPARE_SMOKE_JSON");
            if (Environment.GetEnvironmentVariable("FLOWCOMPARE_SMOKE") == "1" && !string.IsNullOrEmpty(smokeJson))
            {
                RunModuleSmoke(project, pluginsDir, smokeJson);
            }

            string json = ExportJson(_tag, vmPath, imagePath, solution, project);
            File.WriteAllText(outJson, json, Encoding.UTF8);
            Console.WriteLine("OK " + outJson);
            Log("结果已写出 " + outJson);
            return 0;
        }
        catch (Exception ex)
        {
            Log("FAIL " + ex);
            string message = ex.ToString().Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
            File.WriteAllText(outJson, "{\"tag\":\"" + _tag + "\",\"error\":\"" + message + "\"}", Encoding.UTF8);
            Console.Error.WriteLine("FAIL " + ex.Message);
            return 1;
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
        {
            foreach (string ext in new[] { ".dll", ".exe" })
            {
                string candidate = Path.Combine(dir, simple + ext);
                if (File.Exists(candidate))
                {
                    try { return Assembly.LoadFrom(candidate); }
                    catch { /* 记录到日志由调用方负责 */ }
                }
            }
        }
        return null;
    }

    private static void LoadAssemblies(string dir, bool pluginsOnly)
    {
        if (!Directory.Exists(dir)) return;
        var files = Directory.GetFiles(dir, "*.dll")
            .Where(f => pluginsOnly == Path.GetFileName(f).StartsWith("Plugin.", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);
        foreach (string file in files)
        {
            try { Assembly.LoadFrom(file); }
            catch (BadImageFormatException) { /* 原生 DLL 跳过 */ }
            catch (Exception ex) { Log("跳过 " + Path.GetFileName(file) + ": " + ex.GetType().Name); }
        }
        if (!pluginsOnly)
        {
            foreach (string file in Directory.GetFiles(dir, "*.exe"))
            {
                try { Assembly.LoadFrom(file); }
                catch (BadImageFormatException) { }
                catch { }
            }
        }
    }

    private static Type FindType(string fullName)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var directType = asm.GetType(fullName, false);
            if (directType != null) return directType;
        }
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(item => item != null).ToArray(); }
            catch { continue; }
            var matchedType = types.FirstOrDefault(x => x.FullName == fullName);
            if (matchedType != null) return matchedType;
        }
        return null;
    }

    private static Type FindTypeBySimpleName(string simpleName)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(item => item != null).ToArray(); }
            catch { continue; }
            var matchedType = types.FirstOrDefault(x => x.Name == simpleName);
            if (matchedType != null) return matchedType;
        }
        return null;
    }

    private static object GetValue(object obj, string name)
    {
        if (obj == null) return null;
        var type = obj as Type == null ? obj.GetType() : (Type)obj;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        var p = type.GetProperty(name, flags);
        if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(obj);
        var f = type.GetField(name, flags);
        return f?.GetValue(obj);
    }

    private static void SetMember(object obj, string name, object value)
    {
        if (obj == null) return;
        var type = obj.GetType();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
        var p = type.GetProperty(name, flags);
        if (p != null && p.CanWrite)
        {
            object converted = value is Enum || p.PropertyType.IsInstanceOfType(value) || value == null
                ? value : Convert.ChangeType(value, p.PropertyType, CultureInfo.InvariantCulture);
            p.SetValue(obj, converted);
            return;
        }
        var f = type.GetField(name, flags);
        if (f != null) f.SetValue(obj, value is Enum || f.FieldType.IsInstanceOfType(value) || value == null
            ? value : Convert.ChangeType(value, f.FieldType, CultureInfo.InvariantCulture));
    }

    private static void SetStatic(Type type, string name, object value)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        var f = type.GetField(name, flags);
        if (f != null) { f.SetValue(null, value); return; }
        var p = type.GetProperty(name, flags);
        p?.SetValue(null, value, null);
    }

    private static void TryInvoke(object obj, string methodName)
    {
        try
        {
            var m = obj.GetType().GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null, Type.EmptyTypes, null);
            if (m == null) { Log("无方法 " + methodName); return; }
            m.Invoke(obj, null);
            Log("调用 " + methodName + " 完成");
        }
        catch (Exception ex) { Log("调用 " + methodName + " 异常: " + Unwrap(ex).Message); }
    }

    private static Exception Unwrap(Exception ex)
    {
        return ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
    }

    private static object ResolveProject(object solution)
    {
        object project = GetValue(solution, "CurrentProject");
        if (project != null) return project;
        object id = GetValue(solution, "CurrentProjectID");
        if (id == null) return null;
        var m = solution.GetType().GetMethod("GetProjectById", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        return m?.Invoke(solution, new[] { id });
    }

    private static IEnumerable Modules(object project)
    {
        return GetValue(project, "ModuleList") as IEnumerable;
    }

    private static int CountModules(object project)
    {
        return Modules(project)?.Cast<object>().Count() ?? 0;
    }

    private static void EnsureWindowControls()
    {
        var viewDic = FindType("ViewDic") ?? FindType("VM.Start.ViewDic") ?? FindTypeBySimpleName("ViewDic");
        if (viewDic == null) { Log("未找到 ViewDic，采集模块可能取不到显示窗"); return; }
        var field = viewDic.GetField("mViewDic", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (field == null) { Log("ViewDic.mViewDic 不存在"); return; }
        var dict = field.GetValue(null) as IDictionary;
        if (dict == null) { Log("ViewDic.mViewDic 不是字典"); return; }
        var hwndType = FindTypeBySimpleName("VMHWindowControl");
        if (hwndType == null) { Log("未找到 VMHWindowControl 类型"); return; }

        // FLOWCOMPARE_SHOW_WINDOW=1：把图像控件挂到屏幕外的真实窗体上。
        // 无父容器的 UserControl 没有窗口句柄，模板匹配/圆测量在 ShowHRoi/ClearWindow
        // 时会跨线程异常而判 NG；挂窗体后句柄真实存在，可端到端验证出数。
        System.Windows.Forms.Form hostForm = null;
        if (Environment.GetEnvironmentVariable("FLOWCOMPARE_SHOW_WINDOW") == "1")
        {
            hostForm = new System.Windows.Forms.Form
            {
                Width = 480,
                Height = 360,
                StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                Location = new System.Drawing.Point(-4000, -4000),
                ShowInTaskbar = false,
                Text = "FlowCompareHost",
            };
            hostForm.Show();
            Log("已创建离屏宿主窗体");
        }

        for (int i = 1; i <= 12; i++)
        {
            if (dict.Contains(i)) continue;
            try
            {
                object control = Activator.CreateInstance(hwndType);
                if (hostForm != null && control is System.Windows.Forms.Control wc)
                {
                    wc.Width = 320;
                    wc.Height = 240;
                    hostForm.Controls.Add(wc);
                }
                dict[i] = control;
            }
            catch (Exception ex) { Log("创建 VMHWindowControl[" + i + "] 失败: " + Unwrap(ex).Message); }
        }
        if (hostForm != null)
        {
            hostForm.Show();
            hostForm.Refresh();
            System.Windows.Forms.Application.DoEvents();
        }
        Log("图像窗字典已填充，count=" + dict.Count);
    }

    private static int RetargetGrabModules(object project, string imagePath)
    {
        int count = 0;
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            string fullName = module.GetType().FullName ?? "";
            if (fullName.IndexOf("GrabImage", StringComparison.OrdinalIgnoreCase) < 0) continue;

            var sourceProp = module.GetType().GetProperty("ImageSource", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (sourceProp != null)
            {
                object specified = Enum.ToObject(sourceProp.PropertyType, 0); // eImageSource.指定图像
                sourceProp.SetValue(module, specified);
            }
            SetMember(module, "ImagePath", imagePath);
            count++;
            Log("采集模块 " + fullName + " -> 指定图像 " + imagePath);
        }
        return count;
    }

    /// <summary>
    /// 只切换为「指定图像」，保留方案里已存的 ImagePath 不动。
    /// 用于验证交付方案里存的**相对路径**在目标目录下能否被正确解析。
    /// </summary>
    private static int SwitchToSpecifiedKeepPath(object project)
    {
        int count = 0;
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            string fullName = module.GetType().FullName ?? "";
            if (fullName.IndexOf("GrabImage", StringComparison.OrdinalIgnoreCase) < 0) continue;

            var sourceProp = module.GetType().GetProperty("ImageSource", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (sourceProp != null)
                sourceProp.SetValue(module, Enum.ToObject(sourceProp.PropertyType, 0));

            object p = module.GetType().GetProperty("ImagePath", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(module);
            string path = p as string ?? "";
            Log("保留方案路径 " + path + " -> 存在=" + File.Exists(path) +
                " 解析=" + (File.Exists(path) ? Path.GetFullPath(path) : "(不存在)"));
            count++;
        }
        return count;
    }

    /// <summary>
    /// 模块全覆盖冒烟测试：在已加载方案的真实 Solution 上下文中，实例化所有
    /// ModuleBase 派生模块并逐个执行 ExeModule()，记录 OK / NG / 异常 / 超时。
    /// </summary>
    private static void RunModuleSmoke(object project, string pluginsDir, string outJson)
    {
        var results = new List<Dictionary<string, string>>();
        var tBase = FindType("VM.Start.Core.ModuleBase");
        if (tBase == null) { Log("冒烟测试失败：未找到 ModuleBase"); return; }

        // 取宿主流程的 ProjectID，让 ChangeModuleRunStatus / AddOutputParam 能定位到真实 Project
        int projectId = -1;
        var firstModule = Modules(project)?.Cast<object>().FirstOrDefault();
        if (firstModule != null)
        {
            var mp0 = GetValue(firstModule, "ModuleParam");
            if (mp0 != null) projectId = Convert.ToInt32(GetValue(mp0, "ProjectID"));
        }

        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }
            catch { continue; }

            foreach (var t in types)
            {
                if (t.IsAbstract || t == tBase || !tBase.IsAssignableFrom(t)) continue;
                var disp = t.GetCustomAttributes(true)
                    .FirstOrDefault(a => a.GetType().Name == "DisplayNameAttribute");
                string display = disp == null ? t.Name
                    : Convert.ToString(disp.GetType().GetProperty("DisplayName")?.GetValue(disp));
                string category = "";
                var cat = t.GetCustomAttributes(true).FirstOrDefault(a => a.GetType().Name == "CategoryAttribute");
                if (cat != null) category = Convert.ToString(cat.GetType().GetProperty("Category")?.GetValue(cat));

                var row = new Dictionary<string, string>
                {
                    ["display"] = display, ["category"] = category,
                    ["type"] = t.FullName ?? t.Name, ["result"] = "", ["detail"] = ""
                };
                Exception exRun = null;
                bool timedOut = false;
                var thread = new Thread(() =>
                {
                    try
                    {
                        object module = Activator.CreateInstance(t);
                        var mp = GetValue(module, "ModuleParam");
                        if (mp != null)
                        {
                            SetMember(mp, "ProjectID", projectId);
                            SetMember(mp, "ModuleName", display);
                            SetMember(mp, "ModuleEncode", 1);
                        }
                        // 方法可能显式实现或重写，统一用反射找最派生的 ExeModule
                        var mi = t.GetMethod("ExeModule", BindingFlags.Public | BindingFlags.Instance);
                        bool ok = mi != null && Convert.ToBoolean(mi.Invoke(module, null));
                        row["result"] = ok ? "OK" : "NG";
                        var mpAfter = GetValue(module, "ModuleParam");
                        row["detail"] = "status=" + Convert.ToString(GetValue(mpAfter, "Status"));
                    }
                    catch (Exception ex) { exRun = Unwrap(ex); }
                });
                thread.IsBackground = true;
                thread.Start();
                if (!thread.Join(TimeSpan.FromSeconds(3))) timedOut = true;

                if (timedOut) { row["result"] = "TIMEOUT"; row["detail"] = "超过3秒未返回（可能含等待/循环）"; }
                else if (exRun != null)
                {
                    row["result"] = "EXCEPTION";
                    row["detail"] = exRun.GetType().Name + ": " + exRun.Message;
                }
                if (string.IsNullOrEmpty(row["result"])) row["result"] = "UNKNOWN";
                results.Add(row);
                Log("冒烟 " + row["result"].PadRight(9) + " [" + category + "] " + display + " — " + row["detail"]);
            }
        }

        var sb = new StringBuilder();
        sb.Append("{\n  \"host\": ").Append(Json(_tag)).Append(",\n  \"count\": ").Append(results.Count).Append(",\n  \"results\": [");
        for (int i = 0; i < results.Count; i++)
        {
            var r = results[i];
            if (i > 0) sb.Append(",");
            sb.Append("\n    {").Append("\"display\": ").Append(Json(r["display"]))
              .Append(", \"category\": ").Append(Json(r["category"]))
              .Append(", \"type\": ").Append(Json(r["type"]))
              .Append(", \"result\": ").Append(Json(r["result"]))
              .Append(", \"detail\": ").Append(Json(r["detail"])).Append("}");
        }
        sb.Append("\n  ]\n}");
        File.WriteAllText(outJson, sb.ToString(), Encoding.UTF8);
        Log("冒烟测试报告已写出 " + outJson + "，模块数=" + results.Count);
    }

    /// <summary>
    /// 图像链接诊断：模板匹配/测量类模块取图走 Prj.GetParamByName("&上游客.输出")，
    /// 依赖 Project.OutputMap 的注册。宿主里若 ProjectID 与当前工程不一致，
    /// Prj 会是别的实例（或 null），链接永远取不到图 —— 表现为模块耗时 0、状态 NG。
    /// </summary>
    private static void DiagnoseLinks(object project)
    {
        if (Environment.GetEnvironmentVariable("FLOWCOMPARE_NODUMP") == "1") return;
        try
        {
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var tSolution = FindType("VM.Start.Services.Solution");
            object sol = tSolution?.GetProperty("Ins", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            object outMap = GetValue(project, "OutputMap");
            string mapKeys = "n/a";
            if (outMap is IDictionary om)
            {
                var keys = new List<string>();
                foreach (object k in om.Keys) keys.Add(Convert.ToString(k));
                mapKeys = string.Join(",", keys);
            }
            Log("链接诊断 OutputMap=[" + mapKeys + "]");
            foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
            {
                string link = Convert.ToString(GetValue(module, "InputImageLinkText"));
                if (string.IsNullOrEmpty(link)) continue;
                string name = Convert.ToString(GetValue(GetValue(module, "ModuleParam"), "ModuleName"));
                object pid = GetValue(GetValue(module, "ModuleParam"), "ProjectID");
                object prj = null;
                try
                {
                    prj = sol?.GetType().GetMethod("GetProjectById", F | BindingFlags.Static)
                        ?.Invoke(sol, new[] { pid });
                    if (prj == null)
                        prj = sol?.GetType().GetMethod("GetProjectById", F)?.Invoke(sol, new[] { pid });
                }
                catch { }
                string samePrj = ReferenceEquals(prj, project) ? "同当前工程" : (prj == null ? "未解析到工程" : "不同工程实例");
                string varInfo = "null";
                try
                {
                    object vm = prj?.GetType().GetMethod("GetParamByName", F)?.Invoke(prj, new object[] { link });
                    if (vm != null)
                    {
                        object val = GetValue(vm, "Value");
                        varInfo = (Convert.ToString(GetValue(vm, "DataType")) ?? "?") + " value=" +
                                  (val == null ? "null" : val.GetType().Name);
                    }
                }
                catch (Exception ex) { varInfo = "异常 " + ex.GetType().Name; }
                Log("链接诊断 " + name + " link=" + link + " ModulePrj=" + samePrj + " 参数=" + varInfo);
            }
        }
        catch (Exception ex) { Log("链接诊断异常 " + ex.Message); }
    }

    private static void DumpMatchDiagnostics(object project)
    {
        if (Environment.GetEnvironmentVariable("FLOWCOMPARE_NODUMP") == "1") return;
        try
        {
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
            {
                string fullName = module.GetType().FullName ?? "";
                if (fullName.IndexOf("Matching", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var model = GetValue(module, "ModelImage");
                string pts = "n/a", angStart = "?", angExt = "?", scaleMin = "?", scaleMax = "?", minC = "?";
                try
                {
                    var dataField = model?.GetType().GetField("data", F);
                    var data = dataField?.GetValue(model);
                    if (data != null)
                    {
                        var dt = data.GetType();
                        var rows = dt.GetField("Rows", F)?.GetValue(data) as Array;
                        pts = rows == null ? "null" : rows.Length.ToString();
                        angStart = dt.GetField("AngleStart", F)?.GetValue(data)?.ToString();
                        angExt = dt.GetField("AngleExtent", F)?.GetValue(data)?.ToString();
                        scaleMin = dt.GetField("ScaleMin", F)?.GetValue(data)?.ToString();
                        scaleMax = dt.GetField("ScaleMax", F)?.GetValue(data)?.ToString();
                        minC = dt.GetField("MinContrast", F)?.GetValue(data)?.ToString();
                    }
                }
                catch (Exception ex) { pts = "err:" + Unwrap(ex).Message; }
                string link = GetValue(module, "InputImageLinkText")?.ToString();
                string minScore = GetValue(module, "MinScore")?.ToString();
                string maxOverlap = GetValue(module, "MaxOverlap")?.ToString();
                string modelType = GetValue(module, "ModelType")?.ToString();
                var roiList = GetValue(module, "RoiList") as IDictionary;
                string rois = "";
                if (roiList != null)
                    foreach (DictionaryEntry e in roiList)
                    {
                        var roi = e.Value;
                        string rect = "?";
                        try
                        {
                            var rt = roi.GetType();
                            // ROI 通用字段：Rectangle1 的 row1/col1/row2/col2 或 Width/Height
                            var p1 = rt.GetProperty("Row1", F)?.GetValue(roi) ?? rt.GetField("row1", F)?.GetValue(roi);
                            var p2 = rt.GetProperty("Col1", F)?.GetValue(roi) ?? rt.GetField("col1", F)?.GetValue(roi);
                            var p3 = rt.GetProperty("Row2", F)?.GetValue(roi) ?? rt.GetField("row2", F)?.GetValue(roi);
                            var p4 = rt.GetProperty("Col2", F)?.GetValue(roi) ?? rt.GetField("col2", F)?.GetValue(roi);
                            if (p1 != null) rect = $"({p1},{p2})-({p3},{p4})";
                            else
                            {
                                var w = rt.GetProperty("Width", F)?.GetValue(roi);
                                var h = rt.GetProperty("Height", F)?.GetValue(roi);
                                rect = $"W={w} H={h}";
                            }
                        }
                        catch { }
                        rois += " [" + e.Key + "=" + rect + "]";
                    }
                Log("转储 模板匹配 model=" + model?.GetType().Name + " 点数=" + pts +
                    " 角度=" + angStart + "/" + angExt + " 尺度=" + scaleMin + "~" + scaleMax +
                    " MinContrast=" + minC + " MinScore=" + minScore + " MaxOverlap=" + maxOverlap +
                    " ModelType=" + modelType + " Link=" + link + " ROI=" + rois);
            }
        }
        catch (Exception ex) { Log("转储 模板匹配诊断异常 " + Unwrap(ex).Message); }
    }

    private static void DumpGrabDiagnostics(object project)
    {
        // FLOWCOMPARE_NODUMP=1：跳过转储（转储本身会消耗仿真图片序号，干扰首帧验证）
        if (Environment.GetEnvironmentVariable("FLOWCOMPARE_NODUMP") == "1") return;
        try
        {
            var tSim = FindType("WhTechGP.Core.Simulation.SimulationRuntime");
            bool simEnabled = (bool)(tSim?.GetProperty("IsEnabled")?.GetValue(null) ?? false);
            Log("转储 SimulationRuntime.IsEnabled=" + simEnabled);
            foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
            {
                string fullName = module.GetType().FullName ?? "";
                if (fullName.IndexOf("GrabImage", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var sourceProp = module.GetType().GetProperty("ImageSource", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                object source = sourceProp?.GetValue(module);
                object camera = GetValue(module, "SelectedCameraModel");
                object connected = camera?.GetType().GetProperty("Connected")?.GetValue(camera);
                object disp = GetValue(module, "DispImage");
                bool dispInit = false;
                try { dispInit = (bool)disp?.GetType().GetMethod("IsInitialized")?.Invoke(disp, null); } catch { }
                Log("转储 采集模块=" + fullName +
                    " ImageSource=" + source +
                    " Camera=" + camera?.GetType().Name +
                    " Connected=" + connected +
                    " DispImageInitialized=" + dispInit);

                // FLOWCOMPARE_DUMP_SAVE=<路径>：把采集模块的 DispImage 落盘核对内容
                string dumpSave = Environment.GetEnvironmentVariable("FLOWCOMPARE_DUMP_SAVE");
                if (!string.IsNullOrEmpty(dumpSave) && dispInit)
                {
                    try
                    {
                        var writeMi = disp.GetType().GetMethod("WriteImage", new[] { typeof(string), typeof(int), typeof(string) });
                        writeMi?.Invoke(disp, new object[] { "", 0, dumpSave });
                        Log("转储 已保存采集图像 " + dumpSave);
                    }
                    catch (Exception exW) { Log("转储 保存采集图像失败 " + Unwrap(exW).Message); }
                }

                // 直接调用回退方法，验证新 DLL 与目录解析是否生效
                // （FLOWCOMPARE_DUMP_SKIPREAD=1 时跳过，避免消耗仿真图片序号）
                if (Environment.GetEnvironmentVariable("FLOWCOMPARE_DUMP_SKIPREAD") != "1")
                try
                {
                    var tRImage = FindType("VM.OpenCv.Config.RImage") ?? module.GetType().Assembly.GetType("VM.OpenCv.Config.RImage");
                    var rimage = tRImage != null ? Activator.CreateInstance(tRImage) : null;
                    var mi = module.GetType().GetMethod("TryReadNextSimulationImage", BindingFlags.NonPublic | BindingFlags.Static);
                    if (mi == null) Log("转储 回退方法不存在（旧 DLL）");
                    else
                    {
                        object[] args2 = { rimage, null };
                        bool ok = (bool)mi.Invoke(null, args2);
                        Log("转储 TryReadNextSimulationImage=" + ok + " file=" + args2[1] +
                            " baseDir=" + AppContext.BaseDirectory);
                        if (!ok && args2[1] is string path2 && File.Exists(path2))
                        {
                            try
                            {
                                var tOps = FindType("OpenCvDotNet.CvOperatorSet");
                                var readMi = tOps.GetMethod("ReadImage", BindingFlags.Public | BindingFlags.Static);
                                var tTuple = FindType("OpenCvDotNet.CvTuple");
                                object tuple2 = Activator.CreateInstance(tTuple, new object[] { path2 });
                                object[] ri = { null, tuple2 };
                                readMi.Invoke(null, ri);
                                var imgObj = ri[0];
                                bool init = (bool)imgObj.GetType().GetMethod("IsInitialized").Invoke(imgObj, null);
                                Log("转储 CvOperatorSet.ReadImage IsInitialized=" + init + " bytes=" + new FileInfo(path2).Length);
                                try
                                {
                                    byte[] bytes = File.ReadAllBytes(path2);
                                    var tCv2 = FindType("OpenCvSharp.Cv2");
                                    var tModes = FindType("OpenCvSharp.ImreadModes");
                                    var modesObj = Enum.ToObject(tModes, 3); // Unchanged
                                    var decodeMi = tCv2.GetMethods(BindingFlags.Public | BindingFlags.Static)
                                        .First(m => m.Name == "ImDecode" &&
                                                    m.GetParameters().Length == 2 &&
                                                    m.GetParameters()[0].ParameterType == typeof(byte[]));
                                    var mat = decodeMi.Invoke(null, new object[] { bytes, modesObj });
                                    var emptyMi = mat.GetType().GetMethod("Empty", Type.EmptyTypes);
                                    bool empty = (bool)emptyMi.Invoke(mat, null);
                                    Log("转储 ImDecode bytes=" + bytes.Length + " empty=" + empty);
                                }
                                catch (Exception ex4) { Log("转储 ImDecode 异常 " + Unwrap(ex4).Message); }
                            }
                            catch (Exception ex3) { Log("转储 CvOperatorSet.ReadImage 异常 " + Unwrap(ex3).Message); }
                        }
                    }
                }
                catch (Exception ex2) { Log("转储 回退方法调用失败 " + Unwrap(ex2).Message); }
            }
        }
        catch (Exception ex) { Log("转储失败 " + Unwrap(ex).Message); }
    }

    private static void RunModulesStepByStep(object project)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            string name = Convert.ToString(GetValue(GetValue(module, "ModuleParam"), "ModuleName"));
            var exe = module.GetType().GetMethod("ExeModule", flags);
            if (exe == null) { Log("单步 " + name + ": 无 ExeModule"); continue; }
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { exe.Invoke(module, null); }
                catch (Exception ex) { failure = Unwrap(ex); }
            });
            thread.IsBackground = true;
            thread.Start();
            if (!thread.Join(4000))
            {
                Log("单步 " + name + ": 超时 4s，判定为阻塞模块");
                typeof(Thread).GetMethod("Abort", Type.EmptyTypes)?.Invoke(thread, null);
                thread.Join(500);
            }
            else
            {
                Log("单步 " + name + ": 返回" + (failure == null ? "" : " 异常=" + failure.Message));
            }
        }
        Log("单步执行完毕");
    }

    private static void WaitForCycle(object project)
    {
        var runMode = project.GetType().GetProperty("RunMode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        int stable = 0;
        string lastSignature = "";
        int maxWait = 160;
        string timeoutEnv = Environment.GetEnvironmentVariable("FLOWCOMPARE_WAIT_STEPS");
        if (!string.IsNullOrEmpty(timeoutEnv) && int.TryParse(timeoutEnv, out int parsed) && parsed > 0)
            maxWait = parsed;
        for (int i = 0; i < maxWait; i++)
        {
            Thread.Sleep(250);
            // 挂了真实窗体时，流程线程会往主线程 Dispatcher 投递显示操作；
            // 主线程只 Sleep 不泵消息会死锁，这里每轮推一次 WPF 消息帧。
            if (Environment.GetEnvironmentVariable("FLOWCOMPARE_SHOW_WINDOW") == "1")
            {
                try
                {
                    var frame = new System.Windows.Threading.DispatcherFrame();
                    System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                        System.Windows.Threading.DispatcherPriority.Background,
                        new Action(() => frame.Continue = false));
                    System.Windows.Threading.Dispatcher.PushFrame(frame);
                    System.Windows.Forms.Application.DoEvents();
                }
                catch { }
            }
            string mode = runMode?.GetValue(project)?.ToString() ?? "?";
            var outputs = GetValue(project, "OutputMap") as IDictionary;
            string signature = outputs == null ? "0" : outputs.Count.ToString(CultureInfo.InvariantCulture);
            if (mode.IndexOf("None", StringComparison.OrdinalIgnoreCase) >= 0 && signature == lastSignature)
                stable++;
            else stable = 0;
            lastSignature = signature;
            if (i % 20 == 19) Log("等待中 " + ((i + 1) / 4) + "s RunMode=" + mode + " 输出模块=" + signature);
            if (stable >= 8) { Log("流程结束，RunMode=" + mode + "，输出模块=" + signature); return; }
        }
        Log("等待超时，强制继续导出（RunMode=" +
            (runMode?.GetValue(project)?.ToString() ?? "?") + "）");
    }

    private static void DiagnoseModels(object project)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            var model = GetValue(module, "ModelImage");
            if (model == null) continue;
            string initialized = "n/a";
            try
            {
                var m = model.GetType().GetMethod("IsInitialized", flags);
                if (m != null && m.ReturnType == typeof(bool)) initialized = m.Invoke(model, null).ToString();
            }
            catch (Exception ex) { initialized = "err:" + Unwrap(ex).Message; }
            string link = Convert.ToString(GetValue(module, "InputImageLinkText"));
            string imageVar = "n/a";
            try
            {
                var getParam = project.GetType().GetMethod("GetParamByName", flags);
                var varModel = getParam?.Invoke(project, new object[] { link });
                object image = varModel == null ? null : GetValue(varModel, "Value");
                imageVar = image == null ? "null" : image.GetType().FullName;
            }
            catch (Exception ex) { imageVar = "err:" + Unwrap(ex).Message; }
            Log("诊断 " + GetValue(GetValue(module, "ModuleParam"), "ModuleName") +
                " ModelImage=" + model.GetType().FullName + " IsInitialized=" + initialized +
                " InputLink=" + link + " 图像变量类型=" + imageVar);
        }
    }

    /// <summary>
    /// 用指定图片为模板匹配模块重建形状模板（原始 Halcon 模板点集未迁移时的补救验证）。
    /// </summary>
    private static void RebuildShapeModels(object project, string imagePath)
    {
        const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            string fullName = module.GetType().FullName ?? "";
            if (fullName.IndexOf("Plugin.Matching.ViewModels", StringComparison.OrdinalIgnoreCase) < 0) continue;
            try
            {
                // RImage(string fileName) 内部走兼容中文路径的 imdecode 读图
                var tRImage = FindType("VM.OpenCv.Config.RImage");
                object img = Activator.CreateInstance(tRImage, new object[] { imagePath });
                // 设置 DispImage 属性
                var dispProp = module.GetType().GetProperty("DispImage", F);
                if (dispProp != null && dispProp.CanWrite)
                    dispProp.SetValue(module, img);
                else SetMember(module, "DispImage", img);
                Log("重建模板 " + GetValue(GetValue(module, "ModuleParam"), "ModuleName") + " 已装入图片 " + imagePath);

                // 调用模块自身的 CreateModel()
                var cm = module.GetType().GetMethod("CreateModel", F);
                if (cm == null) { Log("重建模板失败：无 CreateModel 方法"); continue; }
                cm.Invoke(module, null);
                Log("重建模板 " + GetValue(GetValue(module, "ModuleParam"), "ModuleName") + " CreateModel 完成");
            }
            catch (Exception ex) { Log("重建模板异常 " + Unwrap(ex).Message); }
        }
    }

    private static int NeutralizeMatching(object project)
    {
        int count = 0;
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            string fullName = module.GetType().FullName ?? "";
            if (fullName.IndexOf("Plugin.Matching", StringComparison.OrdinalIgnoreCase) < 0) continue;
            SetMember(module, "InputImageLinkText", null);
            count++;
        }
        return count;
    }

    private static string ExportJson(string tag, string vmPath, string imagePath, object solution, object project)
    {
        var sb = new StringBuilder();
        sb.Append("{\n");
        sb.Append("  \"tag\": ").Append(Json(tag)).Append(",\n");
        sb.Append("  \"vm\": ").Append(Json(Path.GetFileName(vmPath))).Append(",\n");
        sb.Append("  \"image\": ").Append(Json(Path.GetFileName(imagePath))).Append(",\n");

        // 模块顺序与状态
        sb.Append("  \"modules\": [");
        bool first = true;
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            var mp = GetValue(module, "ModuleParam");
            string name = mp == null ? "" : Convert.ToString(GetValue(mp, "ModuleName"));
            // 真实运行状态在 ModuleParam.Status（枚举 eRunStatus），模块自身没有 Status 属性。
            string status = Convert.ToString(GetValue(mp, "Status"));
            string elapsed = "";
            try
            {
                var sw = GetValue(module, "Stopwatch");
                if (sw != null)
                {
                    var ep = sw.GetType().GetProperty("ElapsedMilliseconds", BindingFlags.Public | BindingFlags.Instance);
                    if (ep != null) elapsed = Convert.ToString(ep.GetValue(sw));
                }
            }
            catch { }
            if (!first) sb.Append(",");
            first = false;
            sb.Append("\n    {\"name\": ").Append(Json(name))
              .Append(", \"status\": ").Append(Json(status))
              .Append(", \"elapsedMs\": ").Append(Json(elapsed))
              .Append(", \"type\": ").Append(Json(module.GetType().FullName)).Append("}");
        }
        sb.Append("\n  ],\n");

        // 模块输出
        var outputs = GetValue(project, "OutputMap") as IDictionary;
        sb.Append("  \"outputs\": {");
        first = true;
        if (outputs != null)
        {
            foreach (DictionaryEntry entry in outputs)
            {
                string moduleName = Convert.ToString(entry.Key);
                if (!first) sb.Append(",");
                first = false;
                sb.Append("\n    ").Append(Json(moduleName)).Append(": {");
                var values = entry.Value as IDictionary;
                bool firstVar = true;
                if (values != null)
                {
                    foreach (DictionaryEntry varEntry in values)
                    {
                        if (!firstVar) sb.Append(",");
                        firstVar = false;
                        string varName = Convert.ToString(varEntry.Key);
                        object varModel = varEntry.Value;
                        sb.Append("\n      ").Append(Json(varName)).Append(": {")
                          .Append("\"value\": ").Append(Json(Scalar(GetValue(varModel, "Value"))))
                          .Append(", \"type\": ").Append(Json(Convert.ToString(GetValue(varModel, "DataType"))))
                          .Append(", \"note\": ").Append(Json(Convert.ToString(GetValue(varModel, "Note"))))
                          .Append("}");
                    }
                }
                sb.Append("\n    }");
            }
        }
        sb.Append("\n  },\n");

        // 全局变量
        sb.Append("  \"globals\": {");
        first = true;
        if (GetValue(solution, "SysVar") is IEnumerable globals)
        {
            foreach (object varModel in globals)
            {
                string name = Convert.ToString(GetValue(varModel, "Name"));
                if (string.IsNullOrEmpty(name)) continue;
                if (!first) sb.Append(",");
                first = false;
                sb.Append("\n    ").Append(Json(name)).Append(": {")
                  .Append("\"value\": ").Append(Json(Scalar(GetValue(varModel, "Value"))))
                  .Append(", \"type\": ").Append(Json(Convert.ToString(GetValue(varModel, "DataType"))))
                  .Append("}");
            }
        }
        sb.Append("\n  }\n}\n");

        // 控制台也打印关键结果，便于人工核对
        Log("---- 输出摘要 ----");
        if (outputs != null)
        {
            foreach (DictionaryEntry entry in outputs)
            {
                var values = entry.Value as IDictionary;
                if (values == null) continue;
                var parts = new List<string>();
                foreach (DictionaryEntry v in values)
                {
                    object value = GetValue(v.Value, "Value");
                    if (value != null && value.GetType().Name.Contains("Image")) continue;
                    parts.Add(v.Key + "=" + Scalar(value));
                }
                Log(entry.Key + ": " + string.Join(", ", parts));
            }
        }
        return sb.ToString();
    }

    private static string Scalar(object value)
    {
        if (value == null) return null;
        if (value is string s) return s;
        if (value is bool || value is byte || value is short || value is ushort || value is int || value is uint ||
            value is long || value is ulong || value is float || value is double || value is decimal)
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        try
        {
            var size = value.GetType().GetMethod("GetImageSize", BindingFlags.Public | BindingFlags.Instance);
            if (size != null && size.GetParameters().Length == 2)
            {
                var args = new object[] { 0, 0 };
                size.Invoke(value, args);
                return "<" + value.GetType().Name + " " + args[0] + "x" + args[1] + ">";
            }
        }
        catch { }
        return "<" + value.GetType().FullName + ">";
    }

    private static string Json(string text)
    {
        if (text == null) return "null";
        var sb = new StringBuilder("\"");
        foreach (char c in text)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\r': sb.Append("\\r"); break;
                case '\n': sb.Append("\\n"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }
}
