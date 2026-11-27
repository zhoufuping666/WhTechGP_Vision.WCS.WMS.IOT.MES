using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows;

// 批量创建 10 类机器视觉演示方案（.vm）。
// 用法：
//   DemoFlowBuilder.exe <roi-config.json> <baseDir> <outDir> [runtimeDir] [pluginsDir]
// baseDir 下需放两个基座方案：template.vm（采集+模板匹配）、circle.vm（圆管测量完整流程）。
// 全反射实现，不直接引用 VM.Start / 插件程序集，避免版本绑定问题。
internal static class Program
{
    private static readonly BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly List<string> SearchDirs = new List<string>();
    private static TextWriter _log;
    private static string _baseDir, _outDir, _runtimeDir, _pluginsDir;

    // 基座：template=采集+模板匹配，circle=采集+双圆测量（已裁剪为纯圆测量）
    private static readonly Dictionary<string, string> BaseByCategory = new Dictionary<string, string>
    {
        { "01_template_match", "template" },
        { "09_mark", "template" },
        { "10_calibration", "template" },
        { "02_circle_measure", "circle" },
        { "08_pipe_wall", "circle" },
        { "03_line_measure", "template" },
        { "04_rect_measure", "template" },
        { "05_qrcode", "template" },
        { "06_blob_count", "template" },
        { "07_defect", "template" },
    };

    // 需要替换为专用功能模块的类别（在 template 基座上删掉匹配模块后重建）
    private static readonly Dictionary<string, string> ModuleByCategory = new Dictionary<string, string>
    {
        { "03_line_measure", "Plugin.MeasureLine.ViewModels.MeasureLineViewModel" },
        { "04_rect_measure", "Plugin.MeasureRect.ViewModels.MeasureRectViewModel" },
        { "05_qrcode", "Plugin.CRCode.ViewModels.QRCodeViewModel" },
        { "06_blob_count", "Plugin.Blob.ViewModels.BlobViewModel" },
        { "07_defect", "Plugin.Blob.ViewModels.BlobViewModel" },
    };

    private static readonly Dictionary<string, string> DisplayByCategory = new Dictionary<string, string>
    {
        { "03_line_measure", "直线测量" },
        { "04_rect_measure", "矩形测量" },
        { "05_qrcode", "二维码识别" },
        { "06_blob_count", "Blob计数" },
        { "07_defect", "缺陷检测" },
    };

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("usage: DemoFlowBuilder <roi-config.json> <baseDir> <outDir> [runtimeDir] [pluginsDir]");
            return 2;
        }
        string cfgPath = Path.GetFullPath(args[0]);
        _baseDir = Path.GetFullPath(args[1]);
        _outDir = Path.GetFullPath(args[2]);

        // 二维码算子探针：DemoFlowBuilder.exe --qrprobe <图片> <runtime> <plugins>
        if (args[0] == "--qrprobe")
        {
            _runtimeDir = args.Length > 2 ? Path.GetFullPath(args[2])
                : @"D:\WorkBuddy\WhTechGP\src\WhTechGP.Presentation\bin\Debug\net8.0-windows";
            _pluginsDir = args.Length > 3 ? Path.GetFullPath(args[3]) : Path.Combine(_runtimeDir, "Plugins");
            _log = Console.Out;
            if (Application.Current == null) new Application();
            SearchDirs.Add(_runtimeDir);
            SearchDirs.Add(_pluginsDir);
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            LoadAll(_runtimeDir, false);
            LoadAll(_pluginsDir, true);
            return QrProbe(Path.GetFullPath(args[1]));
        }

        // 自检模式：DemoFlowBuilder.exe --selftest <图片> <runtime> <plugins>
        if (args[0] == "--selftest")
        {
            _runtimeDir = args.Length > 2 ? Path.GetFullPath(args[2])
                : @"D:\WorkBuddy\WhTechGP\src\WhTechGP.Presentation\bin\Debug\net8.0-windows";
            _pluginsDir = args.Length > 3 ? Path.GetFullPath(args[3]) : Path.Combine(_runtimeDir, "Plugins");
            _log = Console.Out;
            if (Application.Current == null) new Application();
            SearchDirs.Add(_runtimeDir);
            SearchDirs.Add(_pluginsDir);
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            LoadAll(_runtimeDir, false);
            LoadAll(_pluginsDir, true);
            string search = args.Length > 4 ? Path.GetFullPath(args[4]) : null;
            return SelfTest(Path.GetFullPath(args[1]), search);
        }
        _runtimeDir = args.Length > 3 ? Path.GetFullPath(args[3])
            : @"D:\WorkBuddy\WhTechGP\src\WhTechGP.Presentation\bin\Debug\net8.0-windows";
        _pluginsDir = args.Length > 4 ? Path.GetFullPath(args[4]) : Path.Combine(_runtimeDir, "Plugins");

        Directory.CreateDirectory(_outDir);
        _log = new StreamWriter(Path.Combine(_outDir, "build.log"), false, Encoding.UTF8) { AutoFlush = true };
        Log("cfg=" + cfgPath + " base=" + _baseDir + " out=" + _outDir);

        try
        {
            if (Application.Current == null) new Application();
            SearchDirs.Add(_runtimeDir);
            SearchDirs.Add(_pluginsDir);
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            LoadAll(_runtimeDir, false);
            LoadAll(_pluginsDir, true);

            var tSolution = FindType("VM.Start.Services.Solution");
            var tHelper = FindType("VM.Start.Common.Helper.SerializeHelp");
            if (tSolution == null || tHelper == null) throw new InvalidOperationException("缺少 Solution / SerializeHelp");
            var deserialize = tHelper.GetMethod("BinDeserialize", F | BindingFlags.Static);
            var save = tHelper.GetMethod("BinSerializeAndSaveFile", F | BindingFlags.Static);
            if (deserialize == null || save == null) throw new InvalidOperationException("SerializeHelp 方法缺失");

            string json = File.ReadAllText(cfgPath);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            int built = 0, failed = 0;
            foreach (var category in root.EnumerateObject())
            {
                string cat = category.Name;
                var images = category.Value.EnumerateArray().ToList();
                if (images.Count == 0) { Log("跳过空类别 " + cat); continue; }

                BaseByCategory.TryGetValue(cat, out string baseKey);
                if (string.IsNullOrEmpty(baseKey)) baseKey = "template";
                string baseVm = Path.Combine(_baseDir, baseKey + ".vm");
                if (!File.Exists(baseVm)) { Log("基座缺失 " + baseVm); failed++; continue; }

                for (int i = 0; i < images.Count; i++)
                {
                    var img = images[i];
                    string name = img.GetProperty("name").GetString() ?? ("img" + i);
                    string simPath = img.TryGetProperty("simPath", out var sp) ? sp.GetString() : null;
                    if (string.IsNullOrEmpty(simPath) || !File.Exists(simPath))
                    { Log("仿真图缺失 " + cat + "/" + name); failed++; continue; }

                    try
                    {
                        object solution = deserialize.MakeGenericMethod(tSolution).Invoke(null, new object[] { baseVm });
                        if (solution == null) throw new InvalidOperationException("基座反序列化失败");
                        SetStatic(tSolution, "Ins", solution);
                        SetMember(solution, "QuickMode", true);

                        var project = ResolveProject(solution);
                        if (project == null) throw new InvalidOperationException("无法取得主流程");

                        // 圆测量类：裁剪掉模板匹配/坐标补正/逻辑模块，
                        // 只保留采集 + 圆形测量，避免模板 0 分时坐标补正把 ROI 移出图外。
                        if (baseKey == "circle")
                            PruneToCircleMeasure(project);

                        // 1) 采集模块改为指定图像
                        //    默认存**相对路径** ConfigFile\DemoImages\<类>\<文件名>：
                        //    视觉运行时会把 CurrentDirectory 锚定到 exe 目录，
                        //    客户机器只需把图片拷到安装目录下同名位置，换机器无需重做方案。
                        //    设 DEMO_ABS_PATH=1 可退回绝对路径（仅本机调试用）。
                        string storedPath = Path.Combine("ConfigFile", "DemoImages", cat, Path.GetFileName(simPath));
                        if (Environment.GetEnvironmentVariable("DEMO_ABS_PATH") == "1") storedPath = simPath;
                        int grab = RetargetGrab(project, storedPath);
                        Log(cat + "/" + name + " 采集模块=" + grab + " 图片=" + storedPath);

                        // 2) 按类别配置模块
                        // 单张图可用 config 里的 "module" 字段覆盖类别默认模块
                        // （例如标定板整幅是周期性棋盘格，形状模板存在多解，
                        //   改用直线测量提取网格线更符合标定取点场景）。
                        string forceModule = null;
                        if (img.TryGetProperty("module", out var moElem) &&
                            moElem.ValueKind == JsonValueKind.String)
                            forceModule = moElem.GetString();
                        if (forceModule != null)
                        {
                            string forcedType =
                                forceModule == "line" ? "Plugin.MeasureLine.ViewModels.MeasureLineViewModel" :
                                forceModule == "rect" ? "Plugin.MeasureRect.ViewModels.MeasureRectViewModel" :
                                forceModule == "blob" ? "Plugin.Blob.ViewModels.BlobViewModel" :
                                forceModule == "qr" ? "Plugin.CRCode.ViewModels.QRCodeViewModel" : null;
                            if (forcedType != null)
                            {
                                PruneToGrab(project);
                                string disp = forceModule == "line" ? "直线测量"
                                            : forceModule == "rect" ? "矩形测量"
                                            : forceModule == "qr" ? "二维码识别" : "Blob计数";
                                object fmod = AddModule(project, forcedType, disp);
                                if (forceModule == "line") ConfigureLine(fmod, img);
                                else if (forceModule == "rect") ConfigureRect(fmod, img);
                                else if (forceModule == "qr") ConfigureQrcode(fmod, img);
                                else ConfigureBlob(fmod, img);
                                Log("  已挂载模块 " + disp + "（按图片覆盖）");
                            }
                            else if (forceModule == "circle")
                            {
                                PruneToCircleMeasure(project);
                                ConfigureCircle(project, cat, img);
                                Log("  已按图片覆盖为圆测量");
                            }
                            else
                            {
                                ConfigureTemplate(project, cat, img, simPath);
                                Log("  已按图片覆盖为模板匹配");
                            }
                        }
                        else if (ModuleByCategory.TryGetValue(cat, out string modType))
                        {
                            // 专用功能模块：线/矩形/二维码/Blob，先只留采集，再挂正确模块
                            PruneToGrab(project);

                            // 缺陷检测：实拍金属表面光照严重不均，全局阈值必然误检整片亮区。
                            // 挂「预先处理（均值二值化）」压平光照后再送 Blob，形成两级流程。
                            if (cat == "07_defect")
                            {
                                object pp = AddModule(project,
                                    "Plugin.PerProcessing.ViewModels.PerProcessingViewModel", "预先处理");
                                ConfigurePreprocess(pp, img);
                                object dblob = AddModule(project,
                                    "Plugin.Blob.ViewModels.BlobViewModel", DisplayByCategory[cat]);
                                SetMember(dblob, "InputImageLinkText", "&预先处理.预处理图像");
                                ConfigureBlob(dblob, img, true);
                                Log("  已挂载两级流程 预先处理 → " + DisplayByCategory[cat]);
                            }
                            else
                            {
                                object mod = AddModule(project, modType, DisplayByCategory[cat]);
                                if (cat == "03_line_measure") ConfigureLine(mod, img);
                                else if (cat == "04_rect_measure") ConfigureRect(mod, img);
                                else if (cat == "05_qrcode") ConfigureQrcode(mod, img);
                                else ConfigureBlob(mod, img);
                                Log("  已挂载模块 " + DisplayByCategory[cat] + " (" + modType + ")");
                            }
                        }
                        else if (baseKey == "template")
                            ConfigureTemplate(project, cat, img, simPath);
                        else
                            ConfigureCircle(project, cat, img);

                        // 3) 重命名流程，便于 UI 识别
                        RenameProject(project, cat + "_" + name);

                        // 4) 补齐反序列化后为 null 的声明式集合字段。
                        // 基座 vm 由更早版本的类结构保存，流里没有 mHRoi 字段，
                        // BinaryFormatter 不跑字段初始化器 → 加载后为 null，
                        // 模块一进 ClearRoiAndText() 就空引用，表现为耗时 0、状态 NG。
                        EnsureModuleLists(project);

                        string outVm = Path.Combine(_outDir, SafeFileName(cat + "_" + name) + ".vm");
                        save.MakeGenericMethod(tSolution).Invoke(null, new object[] { solution, outVm });
                        Log("生成 " + outVm);
                        built++;
                    }
                    catch (Exception ex)
                    {
                        Log("FAIL " + cat + "/" + name + " :: " + Unwrap(ex));
                        failed++;
                    }
                }
            }

            Log("完成 built=" + built + " failed=" + failed);
            File.WriteAllText(Path.Combine(_outDir, "build-summary.txt"),
                "built=" + built + " failed=" + failed + "\n", Encoding.UTF8);
            Console.WriteLine("built=" + built + " failed=" + failed);
            return failed == 0 ? 0 : 1;
        }
        catch (Exception ex)
        {
            Log("FATAL " + ex);
            Console.Error.WriteLine("FATAL " + Unwrap(ex));
            return 1;
        }
    }

    // ---------- 圆测量基座裁剪：只留采集 + 圆测量 ----------
    private static void PruneToCircleMeasure(object project)
    {
        var list = GetValue(project, "ModuleList") as IList;
        if (list == null) return;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            string full = list[i]?.GetType().FullName ?? "";
            bool keep = full.IndexOf("GrabImage", StringComparison.OrdinalIgnoreCase) >= 0
                     || full.IndexOf("MeasureCircle", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!keep)
            {
                Log("  裁剪模块 " + moduleName(list[i]) + " (" + full + ")");
                list.RemoveAt(i);
            }
        }
    }

    // ---------- 模板自匹配自检 ----------
    private static int SelfTest(string imagePath, string searchPath = null)
    {
        try
        {
            Log("模板图 " + imagePath);
            object img = NewImage(imagePath);
            object searchImg = string.IsNullOrEmpty(searchPath) ? img : NewImage(searchPath);
            Log("模板 init=" + ImgInit(img) + " 搜索图=" + (searchPath ?? "(同模板)"));

            var tShape = FindType("OpenCvDotNet.CvShapeModel");
            object model = Activator.CreateInstance(tShape, new object[]
            {
                img, 3, -Math.PI, 2 * Math.PI, 0.072,
                "normalization", "use_polarity", 20, 1
            });
            int pts = ModelPointCount(model);
            Log("模型点数=" + pts);

            // 在整图上搜索自身
            var tTuple = FindType("OpenCvDotNet.CvTuple");
            var mi = tShape.GetMethod("FindScaledShapeModel", F, null, new[]
            {
                FindType("OpenCvDotNet.CvImage"), typeof(double), typeof(double),
                typeof(double), typeof(double), typeof(double), typeof(int), typeof(double),
                typeof(string), typeof(int), typeof(double),
                tTuple.MakeByRefType(), tTuple.MakeByRefType(), tTuple.MakeByRefType(),
                tTuple.MakeByRefType(), tTuple.MakeByRefType()
            }, null);
            if (mi == null) { Log("未找到 FindScaledShapeModel 重载"); return 3; }

            object a1 = null, a2 = null, a3 = null, a4 = null, a5 = null;
            object[] call = { searchImg, -Math.PI, 2 * Math.PI, 0.8, 1.1, 0.3, 1, 0.5,
                              "least_squares", 0, 0.9, a1, a2, a3, a4, a5 };
            mi.Invoke(model, call);
            Log("自匹配 score=" + (call[15]?.ToString() ?? "null") +
                " row=" + (call[11]?.ToString() ?? "-") +
                " col=" + (call[12]?.ToString() ?? "-"));
            return 0;
        }
        catch (Exception ex)
        {
            Log("自检失败 " + ex);
            return 1;
        }
    }

    // ---------- 二维码算子探针 ----------
    private static int QrProbe(string imagePath)
    {
        try
        {
            var tOps = FindType("OpenCvDotNet.CvOperatorSet");
            var tTuple = FindType("OpenCvDotNet.CvTuple");
            var tObj = FindType("OpenCvDotNet.CvObject");
            var tImage = FindType("OpenCvDotNet.CvImage");
            if (tOps == null || tTuple == null || tObj == null || tImage == null)
            {
                Log("缺少 OpenCvDotNet 类型");
                return 3;
            }
            Log("探针图 " + imagePath);
            object img = NewImage(imagePath);
            Log("图像类型=" + img.GetType().Name + " init=" + ImgInit(img));

            object handle = Activator.CreateInstance(tTuple);
            var create = tOps.GetMethod("CreateDataCode2dModel", F | BindingFlags.Static, null,
                new[] { tTuple, tTuple, tTuple, tTuple.MakeByRefType() }, null);
            if (create == null) { Log("未找到 CreateDataCode2dModel"); return 3; }
            object[] ca = { new CvTupleOf(tTuple, "QR Code").Value, new CvTupleOf(tTuple, "default_parameters").Value,
                            new CvTupleOf(tTuple, "maximum_recognition").Value, handle };
            create.Invoke(null, ca);
            handle = ca[3];
            Log("句柄创建完成 " + (handle == null ? "null" : "ok"));

            var find = tOps.GetMethod("FindDataCode2d", F | BindingFlags.Static, null,
                new[] { tObj, tObj.MakeByRefType(), tTuple, tTuple, tTuple,
                        tTuple.MakeByRefType(), tTuple.MakeByRefType() }, null);
            if (find == null) { Log("未找到 FindDataCode2d"); return 3; }
            object xld = null, rh = null, ds = null;
            object[] fa = { img, xld, handle, Activator.CreateInstance(tTuple), Activator.CreateInstance(tTuple), rh, ds };
            find.Invoke(null, fa);
            var str = fa[6];
            object len = str?.GetType().GetProperty("Length")?.GetValue(str);
            object s = str?.GetType().GetProperty("S")?.GetValue(str);
            Log("解码结果长度=" + len + " 内容=" + (s ?? "(空)"));
            return 0;
        }
        catch (Exception ex) { Log("探针失败 " + Unwrap(ex)); return 1; }
    }

    // 简化构造 CvTuple（字符串/数字）
    private struct CvTupleOf
    {
        public object Value;
        public CvTupleOf(Type t, string text)
        {
            Value = Activator.CreateInstance(t, new object[] { text });
        }
    }

    // ---------- 真值位姿打分探针 ----------
    private static string ProbeScoreAt(object module, string simPath, double truthRow, double truthCol)
    {
        try
        {
            object model = GetValue(module, "ModelImage");
            if (model == null) return "模型为空";
            var mt = model.GetType();
            object data = GetValue(model, "data");
            if (data == null) return "模板数据为空";
            var dt = data.GetType();
            var mr = dt.GetField("Rows", F)?.GetValue(data) as double[];
            var mc = dt.GetField("Cols", F)?.GetValue(data) as double[];
            var mdr = dt.GetField("DirRows", F)?.GetValue(data) as double[];
            var mdc = dt.GetField("DirCols", F)?.GetValue(data) as double[];
            int minC = Convert.ToInt32(dt.GetField("MinContrast", F)?.GetValue(data) ?? 5);
            if (mr == null || mr.Length == 0) return "模板点集为空";

            object img = NewImage(simPath);
            var bf = mt.GetMethod("BuildField", F | BindingFlags.Static);
            if (bf == null) return "BuildField 不存在";
            object field = bf.Invoke(null, new object[] { img, 0, minC });
            if (field == null) return "搜索场构建失败（图像未初始化）";

            var sa = mt.GetMethod("ScoreAt", F);
            if (sa == null) return "ScoreAt 不存在";
            double s0 = Convert.ToDouble(sa.Invoke(model,
                new object[] { truthRow, truthCol, 0.0, 1.0, field, mr, mc, mdr, mdc }));
            return "score=" + s0.ToString("F4") + " 点数=" + mr.Length + " 搜索场=" + field.GetType().Name;
        }
        catch (Exception ex) { return "探针异常 " + Unwrap(ex); }
    }

    // ---------- 补齐模块上的声明式集合字段 ----------
    private static void EnsureModuleLists(object project)
    {
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            if (module == null) continue;
            foreach (var f in module.GetType().GetFields(F))
            {
                if (f.IsStatic) continue;
                if (!typeof(IList).IsAssignableFrom(f.FieldType)) continue;
                if (f.GetValue(module) != null) continue;
                try
                {
                    f.SetValue(module, Activator.CreateInstance(f.FieldType));
                    Log("  补齐字段 " + moduleName(module) + "." + f.Name);
                }
                catch { }
            }
        }
    }

    // ---------- 只保留采集模块 ----------
    private static void PruneToGrab(object project)
    {
        var list = GetValue(project, "ModuleList") as IList;
        if (list == null) return;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            string full = list[i]?.GetType().FullName ?? "";
            if (full.IndexOf("GrabImage", StringComparison.OrdinalIgnoreCase) < 0)
            {
                Log("  裁剪模块 " + moduleName(list[i]));
                list.RemoveAt(i);
            }
        }
    }

    // ---------- 新增专用模块 ----------
    private static object AddModule(object project, string typeFullName, string displayName)
    {
        var t = FindType(typeFullName);
        if (t == null) throw new InvalidOperationException("模块类型未找到: " + typeFullName);
        object mod = Activator.CreateInstance(t);

        var tParam = FindType("VM.Start.Models.ModuleParam");
        object mp = Activator.CreateInstance(tParam);
        var pi = GetValue(project, "ProjectInfo");
        int pid = 0;
        if (pi != null)
        {
            try { pid = Convert.ToInt32(GetValue(pi, "ProjectID")); } catch { }
        }
        SetMember(mp, "ProjectID", pid);
        SetMember(mp, "PluginName", t.Assembly.GetName().Name);
        SetMember(mp, "ModuleName", displayName);
        SetMember(mp, "ModuleEncode", NextEncode(project));
        SetMember(mp, "Remarks", displayName + " —— WhTechGP 演示");
        SetMember(mod, "ModuleParam", mp);

        // 输入图像链接到采集模块
        SetMember(mod, "InputImageLinkText", "&采集图像.图像");
        // 清空可能继承的仿射矩阵
        SetMember(mod, "HomMat2D", null);
        SetMember(mod, "HomMat2D_Inverse", null);

        try { t.GetMethod("Init", F)?.Invoke(mod, null); } catch { }
        try { t.GetMethod("AddOutputParams", F)?.Invoke(mod, null); } catch { }

        var list = GetValue(project, "ModuleList") as IList;
        list.Add(mod);
        return mod;
    }

    private static int NextEncode(object project)
    {
        int max = 0;
        var list = GetValue(project, "ModuleList") as IEnumerable;
        if (list != null)
            foreach (object m in list)
            {
                try
                {
                    object v = GetValue(GetValue(m, "ModuleParam"), "ModuleEncode");
                    if (v != null) max = Math.Max(max, Convert.ToInt32(v));
                }
                catch { }
            }
        return max + 1;
    }

    // ---------- 直线测量 ----------
    private static void ConfigureLine(object mod, JsonElement img)
    {
        if (!img.TryGetProperty("line", out var ln)) return;
        var temp = GetValue(mod, "TempLine");
        if (temp == null) { Log("  TempLine 为空"); return; }
        SetMember(temp, "StartX", (double)GetInt(ln, "x1"));
        SetMember(temp, "StartY", (double)GetInt(ln, "y1"));
        SetMember(temp, "EndX", (double)GetInt(ln, "x2"));
        SetMember(temp, "EndY", (double)GetInt(ln, "y2"));
        Log("  直线ROI (" + GetInt(ln, "x1") + "," + GetInt(ln, "y1") + ")-(" +
            GetInt(ln, "x2") + "," + GetInt(ln, "y2") + ")");
    }

    // ---------- 矩形测量 ----------
    private static void ConfigureRect(object mod, JsonElement img)
    {
        if (!img.TryGetProperty("rect", out var rc)) return;
        var temp = GetValue(mod, "TempRect");
        if (temp == null) { Log("  TempRect 为空"); return; }
        int r1 = GetInt(rc, "row1"), c1 = GetInt(rc, "col1");
        int r2 = GetInt(rc, "row2"), c2 = GetInt(rc, "col2");
        SetMember(temp, "MidR", (r1 + r2) / 2.0);
        SetMember(temp, "MidC", (c1 + c2) / 2.0);
        SetMember(temp, "Phi", 0.0);
        SetMember(temp, "Length1", Math.Abs(r2 - r1) / 2.0);
        SetMember(temp, "Length2", Math.Abs(c2 - c1) / 2.0);
        Log("  矩形ROI 中心=(" + (r1 + r2) / 2 + "," + (c1 + c2) / 2 + ") L1=" +
            Math.Abs(r2 - r1) / 2 + " L2=" + Math.Abs(c2 - c1) / 2);
    }

    // ---------- 二维码 ----------
    private static void ConfigureQrcode(object mod, JsonElement img)
    {
        // 全图搜索即可；若配置里有 qr 区域，写入 RoiList（若有该字段）
        try
        {
            var roiField = mod.GetType().GetField("RoiList", F);
            var rois = roiField?.GetValue(mod) as IDictionary;
            if (rois == null) return;
            if (img.TryGetProperty("qr", out var qr))
            {
                int r1 = GetInt(qr, "row1"), c1 = GetInt(qr, "col1");
                int r2 = GetInt(qr, "row2"), c2 = GetInt(qr, "col2");
                string key = moduleName(mod);
                if (!rois.Contains(key)) rois[key] = Activator.CreateInstance(FindType("VM.OpenCv.Model.ROIRectangle1"));
                SetRectRoi(rois, key, r1, c1, r2, c2);
                Log("  二维码ROI " + r1 + "," + c1 + "-" + r2 + "," + c2);
            }
        }
        catch (Exception ex) { Log("  二维码ROI异常 " + Unwrap(ex)); }
    }

    // ---------- 预先处理（自适应二值化，抑制光照不均）----------
    /// <summary>
    /// 缺陷检测不能直接用全局阈值：实拍金属表面有强烈光照渐变，全局阈值会把整片亮区
    /// 当成缺陷。这里挂「预先处理」模块，用均值二值化（局部均值+标准差动态定阈）
    /// 先压平光照，输出“白缺陷/黑背景”的二值图，再交给 Blob 取最大区域。
    /// </summary>
    private static void ConfigurePreprocess(object pp, JsonElement img)
    {
        SetMember(pp, "InputImageLinkText", "&采集图像.图像");

        var t = pp.GetType();
        // m_ToolList 是自动属性（界面里绑定的集合），先取属性再兜底取字段
        var listProp = t.GetProperty("m_ToolList", F);
        var listField = t.GetField("m_ToolList", F);
        Type collType = listProp?.PropertyType ?? listField?.FieldType;
        object coll = listProp != null ? listProp.GetValue(pp) : listField?.GetValue(pp);
        if (collType == null) { Log("  预先处理: 未找到 m_ToolList"); return; }

        // 反序列化后集合可能为 null，显式构造
        if (coll == null)
        {
            coll = Activator.CreateInstance(collType);
            if (listProp != null) listProp.SetValue(pp, coll);
            else listField.SetValue(pp, coll);
        }

        Type mdType = FindType("Plugin.PerProcessing.Models.ModelData");
        if (mdType == null) { Log("  预先处理: 未找到 ModelData"); return; }
        object md = Activator.CreateInstance(mdType);

        var nameProp = mdType.GetProperty("m_name", F);
        if (nameProp != null)
            nameProp.SetValue(md, Enum.Parse(nameProp.PropertyType, "均值二值化"));
        SetMember(md, "m_enable", true);
        SetMember(md, "m_VarThresholdWidth", 51);
        SetMember(md, "m_VarThresholdHeight", 51);
        // 界面单位是百分之一：150 → 内部 skew=1.5
        SetMember(md, "m_VarThresholdSkew", 150);
        var typeProp = mdType.GetProperty("m_VarThresholdType", F);
        if (typeProp != null)
            typeProp.SetValue(md, Enum.Parse(typeProp.PropertyType, "大于等于")); // 亮缺陷

        var add = collType.GetMethod("Add");
        add?.Invoke(coll, new[] { md });
        Log("  预先处理: 均值二值化 51x51 skew=150 检出亮缺陷");
    }

    // ---------- Blob（计数 / 缺陷）----------
    private static void ConfigureBlob(object mod, JsonElement img, bool binaryInput = false)
    {
        int otsu = 128;
        string polarity = "dark";
        if (img.TryGetProperty("blob", out var bl))
        {
            if (bl.TryGetProperty("otsu", out var ot)) otsu = ot.GetInt32();
            if (bl.TryGetProperty("polarity", out var pl)) polarity = pl.GetString() ?? "dark";
        }

        // 直接写私有字段：ThresholdMin/Max 的 setter 会触发 ThresholdChanged()
        // → mWindowH.ClearROI()，在无窗口的生成进程里必空引用。
        var t = mod.GetType();
        int tmin, tmax;
        if (binaryInput)
        {
            // 输入已是「白缺陷/黑背景」二值图：直接取 128~255，并只输出最大区域，
            // 避免把细碎噪点全部画出来。
            tmin = 128; tmax = 255;
            // 默认输出「全部缺陷像素」，面积即缺陷总面积（判 OK/NG 的自然依据），
            // 且省掉逐连通域求面积，耗时从 5.9s 降到 ~25ms。
            // 需要只框最大缺陷时设 DEMO_DEFECT_MAXAREA=1。
            if (Environment.GetEnvironmentVariable("DEMO_DEFECT_MAXAREA") == "1")
                SetMember(mod, "OutPutMaxArea", true);
        }
        else if (polarity == "bright") { tmin = otsu; tmax = 255; }
        else { tmin = 0; tmax = otsu; }
        t.GetField("_ThresholdMin", F)?.SetValue(mod, tmin);
        t.GetField("_ThresholdMax", F)?.SetValue(mod, tmax);

        // ROI 覆盖全图：直接构造 ROIRectangle2 写入私有字段，避开 getter 的窗口依赖。
        // 注意 GenRectangle2 的参数是 (Row, Column, Phi, Length1, Length2)，
        // 其中 Length1 沿 Phi 方向（水平=半宽），Length2 垂直方向（半高）。
        // 写反会让 ROI 变成「宽=高、高=宽」，右侧被裁掉一列目标——计数会少数。
        int h = GetInt(img, "height"), w = GetInt(img, "width");
        var tRect = FindType("VM.OpenCv.Model.ROIRectangle2");
        object rr = Activator.CreateInstance(tRect);
        tRect.GetField("_MidR", F)?.SetValue(rr, h / 2.0);
        tRect.GetField("_MidC", F)?.SetValue(rr, w / 2.0);
        tRect.GetField("_Phi", F)?.SetValue(rr, 0.0);
        tRect.GetField("_Length1", F)?.SetValue(rr, w / 2.0);   // 半宽
        tRect.GetField("_Length2", F)?.SetValue(rr, h / 2.0);   // 半高
        t.GetField("_Rectangle2Region", F)?.SetValue(mod, rr);
        Log("  Blob阈值 " + tmin + "~" + tmax + " (" + polarity + ") ROI=" + w + "x" + h);
    }

    // ---------- 采集模块 ----------
    private static int RetargetGrab(object project, string imagePath)
    {
        int count = 0;
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            string full = module.GetType().FullName ?? "";
            if (full.IndexOf("GrabImage", StringComparison.OrdinalIgnoreCase) < 0) continue;
            var sourceProp = module.GetType().GetProperty("ImageSource", F);
            if (sourceProp != null && sourceProp.CanWrite)
                sourceProp.SetValue(module, Enum.ToObject(sourceProp.PropertyType, 0)); // 指定图像
            SetMember(module, "ImagePath", imagePath);
            count++;
        }
        return count;
    }

    // ---------- 模板类配置（模板匹配 / Mark / 标定 / 二维码 / Blob / 缺陷）----------
    private static void ConfigureTemplate(object project, string cat, JsonElement img, string simPath)
    {
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            string full = module.GetType().FullName ?? "";
            if (full.IndexOf("Plugin.Matching.ViewModels", StringComparison.OrdinalIgnoreCase) < 0) continue;
            try
            {
                // 设置输入图像
                object disp = NewImage(simPath);
                var dispProp = module.GetType().GetProperty("DispImage", F);
                if (dispProp != null && dispProp.CanWrite) dispProp.SetValue(module, disp);
                else SetMember(module, "DispImage", disp);
                int dw = ImgWidth(disp), dh = ImgHeight(disp);
                Log("  模板输入图 " + Path.GetFileName(simPath) + " " + dw + "x" + dh + " init=" + ImgInit(disp));

                // 该形状匹配引擎对实拍图的归一化得分普遍在 0.35~0.45，
                // 默认 MinScore=0.5 会导致永远 NG；演示方案放宽到 0.3 保证流程可跑通。
                try { SetMember(module, "MinScore", 0.3); } catch { }
                var roiField = module.GetType().GetField("RoiList", F);
                var rois = roiField?.GetValue(module) as IDictionary;
                string moduleName = GetString(GetValue(GetValue(module, "ModuleParam"), "ModuleName"));
                if (rois == null || string.IsNullOrEmpty(moduleName)) continue;

                JsonElement roiElem;
                if (cat == "05_qrcode") roiElem = img.GetProperty("qr");
                else if (cat == "07_defect") roiElem = img.GetProperty("defect");
                else roiElem = img.GetProperty("template");

                int r1 = GetInt(roiElem, "row1"), c1 = GetInt(roiElem, "col1");
                int r2 = GetInt(roiElem, "row2"), c2 = GetInt(roiElem, "col2");
                SetRectRoi(rois, moduleName + "Templet", r1, c1, r2, c2);
                int h = GetInt(img, "height"), w = GetInt(img, "width");

                // 搜索范围收窄到“模板四周留 50% 余量”：全图搜索时角度×尺度组合要扫几十万次，
                // 实测单次匹配 24 秒；限定范围后既能演示“在视野内找目标”，又把耗时降到秒级。
                int padR = Math.Max(40, (r2 - r1) / 2), padC = Math.Max(40, (c2 - c1) / 2);
                int sr1 = Math.Max(0, r1 - padR), sc1 = Math.Max(0, c1 - padC);
                int sr2 = Math.Min(h, r2 + padR), sc2 = Math.Min(w, c2 + padC);
                SetRectRoi(rois, moduleName + "Search", sr1, sc1, sr2, sc2);

                // 角度/尺度范围决定耗时：引擎对每个角度×尺度组合都要撒点+扫描。
                // 演示场景是“同一工位、同一朝向取放料”，固定尺度 + 小角度即可，
                // 覆盖 ±3° 已能体现形状匹配对轻微旋转的鲁棒性，同时把单次匹配压到秒级。
                object edit = GetValue(module, "editViewModel");
                if (edit != null)
                {
                    try
                    {
                        double ang = double.TryParse(Environment.GetEnvironmentVariable("DEMO_ANGLE"), out double av) ? av : 0.0;
                        SetMember(edit, "StartPhi", ang == 0 ? 0.0 : -ang);
                        SetMember(edit, "EndPhi", ang);
                        SetMember(edit, "MinScale", 1.0);
                        SetMember(edit, "MaxScale", 1.0);
                    }
                    catch { }
                }

                // 重训练模板：用模块自身的 CreateModel()。Runner 的 RebuildShapeModels
                // 已验证这条路径能得到真实点数（前提：ROI 用 CreateRectangle1 正确构建）。
                var cm = module.GetType().GetMethod("CreateModel", F);
                cm?.Invoke(module, null);
                object modelNow = GetValue(module, "ModelImage");
                int pts = ModelPointCount(modelNow);
                // CreateModel() 内部建完模板会立刻自匹配一次并把结果写进 ModeCoord，
                // 这个分数就是“同一张图自己找自己”的引擎真实得分，用于判断方案能否演示。
                string selfScore = "?";
                try
                {
                    object mc = GetValue(module, "ModeCoord");
                    if (mc != null)
                    {
                        var mct = mc.GetType();
                        object sc = mct.GetField("Score", F)?.GetValue(mc)
                                 ?? mct.GetProperty("Score", F)?.GetValue(mc);
                        object st = mct.GetField("Status", F)?.GetValue(mc);
                        object mx = mct.GetField("X", F)?.GetValue(mc);
                        object my = mct.GetField("Y", F)?.GetValue(mc);
                        selfScore = (sc?.ToString() ?? "?") + "/" + (st?.ToString() ?? "?") +
                                    " @X=" + mx + " Y=" + my;
                    }
                }
                catch { }
                Log("  模板已重训练 " + moduleName + " 点数=" + pts + " 自匹配=" + selfScore +
                    " ROI=" + r1 + "," + c1 + "-" + r2 + "," + c2);

                // DEMO_PROBE_SCORE=1：在“真值位姿”直接调用引擎打分函数，
                // 区分“搜索没找到”和“打分本身就低”两种失败原因。
                if (Environment.GetEnvironmentVariable("DEMO_PROBE_SCORE") == "1")
                    Log("  真值打分 " + ProbeScoreAt(module, simPath, (r1 + r2) / 2.0, (c1 + c2) / 2.0));
            }
            catch (Exception ex) { Log("  模板配置异常 " + Unwrap(ex)); }
        }
    }

    // ---------- 圆测量类配置 ----------
    private static void ConfigureCircle(object project, string cat, JsonElement img)
    {
        if (!img.TryGetProperty("circles", out var circles) || circles.GetArrayLength() == 0)
        {
            Log("  无圆特征，跳过圆 ROI 设置 " + cat);
            return;
        }
        var list = circles.EnumerateArray().ToList();
        int mi = 0;
        foreach (object module in Modules(project) ?? Enumerable.Empty<object>())
        {
            string full = module.GetType().FullName ?? "";
            if (full.IndexOf("Plugin.MeasureCircle", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (mi >= list.Count) break;
            var c = list[mi++];
            double cx = c.GetProperty("cx").GetDouble();
            double cy = c.GetProperty("cy").GetDouble();
            double r = c.GetProperty("r").GetDouble();
            // 清空残留仿射矩阵：否则 ExeModule 走仿射变换分支，
            // 把种子圆按旧的坐标补正矩阵平移到图外，测量返回 0。
            SetMember(module, "HomMat2D", null);
            SetMember(module, "HomMat2D_Inverse", null);
            // 种子圆用检测到的圆作为初始 ROI
            var temp = GetValue(module, "TempCircle");
            if (temp != null)
            {
                SetMember(temp, "CenterX", cx);
                SetMember(temp, "CenterY", cy);
                SetMember(temp, "Radius", r);
            }
            // 降低边缘阈值：默认 30 对小尺寸/柔和边缘的实拍图会采不到测量点。
            var meas = GetValue(module, "MeasInfo");
            if (meas != null)
            {
                SetMember(meas, "Threshold", 8);
                SetMember(meas, "Length1", 15);
            }
            Log("  圆 ROI " + moduleName(module) + " center=" + cx + "," + cy + " r=" + r);
        }
    }

    // ---------- 辅助 ----------
    private static void SetRectRoi(IDictionary rois, string key, int r1, int c1, int r2, int c2)
    {
        object roi;
        if (!rois.Contains(key))
        {
            var t = FindType("VM.OpenCv.Model.ROIRectangle1");
            roi = Activator.CreateInstance(t);
            rois[key] = roi;
        }
        else roi = rois[key];
        // 必须调用 CreateRectangle1 更新 ROI 内部几何状态，
        // 只设 row1/col1 字段会导致 GetRegion() 返回空域→模板点数=0。
        var create = roi.GetType().GetMethod("CreateRectangle1", F);
        if (create != null)
            create.Invoke(roi, new object[] { (double)r1, (double)c1, (double)r2, (double)c2 });
        else
        {
            SetMember(roi, "row1", (double)r1);
            SetMember(roi, "col1", (double)c1);
            SetMember(roi, "row2", (double)r2);
            SetMember(roi, "col2", (double)c2);
            SetMember(roi, "midR", (double)(r1 + r2) / 2);
            SetMember(roi, "midC", (double)(c1 + c2) / 2);
        }
    }

    private static object NewImage(string path)
    {
        var t = FindType("VM.OpenCv.Config.RImage");
        // RImage 构造内部按 CvImageIo 读图，需绝对路径；相对路径在当前工作目录下会失败。
        string full = Path.GetFullPath(path);
        object img = Activator.CreateInstance(t, new object[] { full });
        if (!ImgInit(img))
        {
            // 兜底：先读入内存字节再走 ImDecode 路径（兼容中文/特殊路径）
            try
            {
                var tCv = FindType("OpenCvDotNet.CvImageIo");
                var m = tCv?.GetMethod("ReadImage", BindingFlags.Public | BindingFlags.Static);
                if (m != null) img = m.Invoke(null, new object[] { full });
            }
            catch { }
        }
        return img;
    }

    private static void RenameProject(object project, string name)
    {
        try
        {
            var pi = GetValue(project, "ProjectInfo");
            if (pi == null) return;
            SetMember(pi, "ProcessName", name);
            SetMember(pi, "Remarks", "WhTechGP 演示方案 - " + name);
        }
        catch { }
    }

    private static string moduleName(object m)
    {
        try { return GetString(GetValue(GetValue(m, "ModuleParam"), "ModuleName")); }
        catch { return "?"; }
    }

    private static bool ImgInit(object img)
    {
        if (img == null) return false;
        try { var m = img.GetType().GetMethod("IsInitialized", F); return (bool)m.Invoke(img, null); }
        catch { return false; }
    }

    private static int ImgWidth(object img)
    {
        try
        {
            var m = img.GetType().GetMethod("GetImageSize", F);
            var args = new object[] { 0, 0 };
            m.Invoke(img, args);
            return (int)args[0];
        }
        catch { return -1; }
    }

    private static int ImgHeight(object img)
    {
        try
        {
            var m = img.GetType().GetMethod("GetImageSize", F);
            var args = new object[] { 0, 0 };
            m.Invoke(img, args);
            return (int)args[1];
        }
        catch { return -1; }
    }

    private static int ModelPointCount(object model)
    {
        if (model == null) return -1;
        try
        {
            var t = model.GetType();
            var dataF = t.GetField("data", F);
            var data = dataF?.GetValue(model);
            if (data == null) return 0;
            var rowsF = data.GetType().GetField("Rows", F);
            var rows = rowsF?.GetValue(data) as Array;
            return rows?.Length ?? 0;
        }
        catch { return -2; }
    }

    private static int GetInt(JsonElement e, string name)
    {
        if (e.TryGetProperty(name, out var v)) return v.GetInt32();
        return 0;
    }

    private static string SafeFileName(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s;
    }

    private static IEnumerable Modules(object project)
    {
        return GetValue(project, "ModuleList") as IEnumerable;
    }

    private static object ResolveProject(object solution)
    {
        var current = GetValue(solution, "CurrentProject");
        if (current != null) return current;
        var list = GetValue(solution, "ProjectList") as IList;
        if (list != null && list.Count > 1) return list[1];
        if (list != null && list.Count > 0) return list[0];
        return null;
    }

    private static object GetValue(object obj, string name)
    {
        if (obj == null) return null;
        var t = obj.GetType();
        var p = t.GetProperty(name, F);
        if (p != null) return p.GetValue(obj);
        var f = t.GetField(name, F);
        return f?.GetValue(obj);
    }

    private static void SetMember(object obj, string name, object value)
    {
        if (obj == null) return;
        var t = obj.GetType();
        var p = t.GetProperty(name, F);
        if (p != null && p.CanWrite) { p.SetValue(obj, value); return; }
        var f = t.GetField(name, F);
        if (f != null) f.SetValue(obj, value);
    }

    private static void SetStatic(Type t, string name, object value)
    {
        var p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
        if (p != null && p.CanWrite) { p.SetValue(null, value); return; }
        var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (f != null) f.SetValue(null, value);
    }

    private static string GetString(object o) => o?.ToString() ?? "";

    private static Type FindType(string fullName)
    {
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = a.GetType(fullName, false);
            if (t != null) return t;
        }
        return null;
    }

    private static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        string simple = new AssemblyName(args.Name).Name;
        foreach (string dir in SearchDirs)
            foreach (string ext in new[] { ".dll", ".exe" })
            {
                string c = Path.Combine(dir, simple + ext);
                if (File.Exists(c)) { try { return Assembly.LoadFrom(c); } catch { } }
            }
        return null;
    }

    private static void LoadAll(string dir, bool pluginsOnly)
    {
        if (!Directory.Exists(dir)) return;
        foreach (string f in Directory.GetFiles(dir, "*.dll")
            .Where(f => pluginsOnly == Path.GetFileName(f).StartsWith("Plugin.", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase))
        {
            try { Assembly.LoadFrom(f); }
            catch (BadImageFormatException) { }
            catch (Exception ex) { Log("跳过 " + Path.GetFileName(f) + ": " + Unwrap(ex)); }
        }
    }

    private static string Unwrap(Exception ex)
    {
        if (ex is TargetInvocationException && ex.InnerException != null) return Unwrap(ex.InnerException);
        return ex.GetType().Name + ": " + ex.Message;
    }

    private static void Log(string s)
    {
        _log?.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + s);
        Console.WriteLine(s);
    }
}
