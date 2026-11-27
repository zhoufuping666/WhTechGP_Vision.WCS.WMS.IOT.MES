using System;
using System.IO;
using OpenCvDotNet;

namespace WhTechGP.Tools.VisionAtlas
{
    /// <summary>
    /// 真实素材探测：直接对 VS2022MachineVision/TestFiles 下的图片调用视觉域算子，
    /// 打印实际输出（尺寸、二值化、连通域、模板匹配得分/角度），
    /// 用于确定"识别出来"的可检验标准，而不是凭空写断言。
    /// </summary>
    internal static class RealProbe
    {
        private static string TestRoot()
        {
            var root = Path.Combine(AtlasPaths.RepoRoot(), "..", "VS2022MachineVision", "TestFiles");
            return Path.GetFullPath(root);
        }

        public static int Run()
        {
            var root = TestRoot();
            Console.WriteLine("TestFiles 根：" + root);
            Console.WriteLine("存在：" + Directory.Exists(root));

            ProbeMetal(root);
            ProbeMark(root);
            ProbeLed(root);

            return 0;
        }

        private static void ProbeMetal(string root)
        {
            Console.WriteLine();
            Console.WriteLine("===== 金属圆板 circle_plate_01..05 =====");
            string dir = Path.Combine(root, "Image", "metal-parts");
            CvImage first = null;
            for (int i = 1; i <= 5; i++)
            {
                var p = Path.Combine(dir, string.Format("circle_plate_{0:00}.png", i));
                if (!File.Exists(p)) { Console.WriteLine("缺失 " + p); continue; }
                try
                {
                    var img = new CvImage(p);
                    int w, h; img.GetImageSize(out w, out h);
                    // 板体灰度 3~20，形状 176~209，背景渐变 125~245。
                    // 阈值必须落在 (20,176) 之间才能只取形状；用 1.0 会把整图选中。
                    var region = img.Threshold(40.0, 255.0);
                    var conn = region.Connection();
                    var areas = Array.FindAll(conn.Area.DArr, a => a >= 300);
                    Console.WriteLine(string.Format(
                        "{0}: {1}x{2} ch={3} 形状数(面积>=300)={4} 面积=[{5}]",
                        Path.GetFileName(p), w, h, img.CountChannels().I, areas.Length,
                        string.Join(",", System.Linq.Enumerable.Select(System.Linq.Enumerable.OrderBy(areas, a => a), a => a.ToString("0")))));
                    if (first == null) first = img;
                }
                catch (Exception e) { Console.WriteLine(Path.GetFileName(p) + " 异常 " + e.GetType().Name + ": " + e.Message); }
            }

            // 用真实图片上裁下来的"齿轮"局部作模板，全角度搜索，在 01..05 上匹配
            string tplPath = Path.Combine(AtlasPaths.RepoRoot(), "testdata", "real-templates", "tpl-gear.png");
            if (File.Exists(tplPath))
            {
                Console.WriteLine("-- NCC 模板(01裁出的齿轮) 在 01..05 上全角度匹配 --");
                try
                {
                    var tpl = new CvImage(tplPath);
                    var model = tpl.CreateNccModel(1, -Math.PI, 2 * Math.PI, "auto", "use_polarity");
                    for (int i = 1; i <= 5; i++)
                    {
                        var p = Path.Combine(dir, string.Format("circle_plate_{0:00}.png", i));
                        if (!File.Exists(p)) continue;
                        var scene = new CvImage(p);
                        CvTuple row, col, angle, score;
                        scene.FindNccModel(model, -Math.PI, 2 * Math.PI, 0.5, 1, 0.5, "true", 1,
                            out row, out col, out angle, out score);
                        var s = score.DArr.Length > 0 ? score.DArr[0] : double.NaN;
                        var a = angle.DArr.Length > 0 ? angle.DArr[0] * 180.0 / Math.PI : double.NaN;
                        var rr = row.DArr.Length > 0 ? row.DArr[0] : double.NaN;
                        var cc = col.DArr.Length > 0 ? col.DArr[0] : double.NaN;
                        Console.WriteLine(string.Format("  {0}: 命中={1} 最高分={2:0.###} 位置=({3:0},{4:0}) 角度={5:0.#}°",
                            Path.GetFileName(p), score.DArr.Length, s, rr, cc, a));
                    }
                }
                catch (Exception e) { Console.WriteLine("NCC 异常 " + e.GetType().Name + ": " + e.Message); }
            }
        }

        private static void ProbeMark(string root)
        {
            Console.WriteLine();
            Console.WriteLine("===== Mark 定位 1..5 =====");
            string dir = Path.Combine(root, "Image", "Mark定位");
            for (int i = 1; i <= 5; i++)
            {
                var p = Path.Combine(dir, i + ".bmp");
                if (!File.Exists(p)) { Console.WriteLine("缺失 " + p); continue; }
                try
                {
                    var img = new CvImage(p);
                    int w, h; img.GetImageSize(out w, out h);
                    int used;
                    var br = img.BinaryThreshold("max_separability", "light", out used);
                    var areas = br.Connection().Area.DArr;
                    var big = Array.FindAll(areas, a => a >= 100);
                    Console.WriteLine(string.Format("{0}: {1}x{2} 阈值={3} 亮域连通={4} 面积>=100的=[{5}]",
                        i + ".bmp", w, h, used, areas.Length,
                        string.Join(",", System.Linq.Enumerable.Select(big, a => a.ToString("0")))));
                }
                catch (Exception e) { Console.WriteLine(i + ".bmp 异常 " + e.GetType().Name + ": " + e.Message); }
            }
        }

        private static void ProbeLed(string root)
        {
            Console.WriteLine();
            Console.WriteLine("===== LED 1..8 =====");
            string dir = Path.Combine(root, "Image", "LED");
            for (int i = 1; i <= 8; i++)
            {
                var p = Path.Combine(dir, i + ".bmp");
                if (!File.Exists(p)) { Console.WriteLine("缺失 " + p); continue; }
                try
                {
                    var img = new CvImage(p);
                    int w, h; img.GetImageSize(out w, out h);
                    int used;
                    var br = img.BinaryThreshold("max_separability", "dark", out used);
                    var areas = br.Connection().Area.DArr;
                    Array.Sort(areas);
                    var top5 = areas.Length >= 5
                        ? new ArraySegment<double>(areas, areas.Length - 5, 5).ToArray()
                        : areas;
                    Console.WriteLine(string.Format("{0}: {1}x{2} 阈值={3} 暗域连通={4} 最大5面积=[{5}]",
                        i + ".bmp", w, h, used, areas.Length,
                        string.Join(",", System.Linq.Enumerable.Select(top5, a => a.ToString("0")))));
                }
                catch (Exception e) { Console.WriteLine(i + ".bmp 异常 " + e.GetType().Name + ": " + e.Message); }
            }
        }
    }
}
