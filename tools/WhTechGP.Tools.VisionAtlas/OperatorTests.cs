using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenCvDotNet;
using Plugin.PerProcessing.ViewModels;

namespace WhTechGP.Tools.VisionAtlas
{
    /// <summary>
    /// 图集验证器：按 manifest.json 载入图集，用**插件实际调用的那套算子 API**跑一遍并断言结果。
    /// <para>
    /// 刻意不走"新建一个假 Solution 再跑 ModuleBase.ExeModule()"：那要求 WPF 应用上下文 + 方案对象图，
    /// 无硬件环境下既脆又慢，失败信息还全是空引用。验证算子层能覆盖绝大部分"移植改错"的风险，
    /// 模块层的接线由插件冒烟测试（tools/WhTechGP.Tools.PluginSmokeTest）负责，两者不重叠。
    /// </para>
    /// </summary>
    internal static class OperatorTests
    {
        private sealed class CaseResult
        {
            public string Id;
            public string Plugin;
            public bool Pass;
            public string Detail;
        }

        private sealed class AssertFailed : Exception
        {
            public AssertFailed(string message) : base(message) { }
        }

        private static AtlasManifest _manifest;
        private static string _root;
        private static readonly List<CaseResult> Results = new List<CaseResult>();

        public static int Run()
        {
            _manifest = ManifestIo.Load(AtlasPaths.ManifestFile());
            _root = AtlasPaths.AtlasRoot();

            RegionCases();
            MeasurementCases();
            MatchingCases();
            CodeCases();
            CalibrationCases();
            GeometryCases();
            PreprocessCases();
            ImageCases();

            PrintResults();
            PrintCoverage();

            var failed = Results.Count(r => !r.Pass);
            Console.WriteLine();
            Console.WriteLine(failed == 0
                ? $"=== 全部通过（{Results.Count} 项） ==="
                : $"=== 失败 {failed} / {Results.Count} 项 ===");
            return failed == 0 ? 0 : 1;
        }

        #region 用例
        private static void RegionCases()
        {
            // 连通域计数 + 按面积选最大（Blob 模块的主链路）
            Add("region/connection-count", "Plugin.Blob", () =>
            {
                var img = Load("standard-part/blob-dots.png");
                var region = img.Threshold(1.0, 255.0);
                var conn = region.Connection();
                var areas = conn.Area.DArr;
                Expect(areas.Length == 3, $"连通域个数={areas.Length}，期望 3");
                return $"连通域 3 个，面积={Fmt(areas)}";
            });

            Add("region/select-max-area", "Plugin.Blob", () =>
            {
                var e = Entry("standard-part/blob-dots.png");
                var img = Load(e.File);
                var biggest = img.Threshold(1.0, 255.0).Connection().SelectShapeStd("max_area", 100);
                var area = biggest.Area.D;
                var expect = e.FactD("areaR40");
                Expect(Rel(area, expect) < 0.05, $"最大面积={area:0.##}，期望≈{expect:0.##}");
                return $"最大面积={area:0.##}（期望 {expect:0.##}）";
            });

            // 缺陷判定：ReduceDomain 限定白板后再找暗点，OK=0 个 / NG=1 个
            Add("region/defect-ok", "Plugin.Blob", () =>
            {
                var count = CountDefects("defect/defect-ok.png");
                Expect(count == 0, $"暗点数={count}，期望 0");
                return "暗点 0 个（合格）";
            });

            Add("region/defect-ng", "Plugin.Blob", () =>
            {
                var e = Entry("defect/defect-ng.png");
                var count = CountDefects(e.File);
                Expect(count == e.FactD("defectCount"), $"暗点数={count}，期望 {e.FactD("defectCount")}");
                return "暗点 1 个（检出缺陷）";
            });

            // 区域布尔运算：A 与 B 相交，Union 面积 > Difference 面积，且都非空
            Add("region/union-difference", "Plugin.Blob", () =>
            {
                var a = new CvRegion(10.0, 10.0, 110.0, 110.0);
                var b = new CvRegion(60.0, 60.0, 160.0, 160.0);
                var union = a.Union2(b);
                var diff = a.Difference(b);
                var areaUnion = union.Area.D;
                var areaDiff = diff.Area.D;
                Expect(areaUnion > areaDiff && areaDiff > 0, $"union={areaUnion:0.#} diff={areaDiff:0.#}");
                return $"union={areaUnion:0.#} diff={areaDiff:0.#}";
            });

            // 点是否在区域内
            Add("region/test-point", "Plugin.CreateROI", () =>
            {
                var circle = new CvRegion(512.0, 512.0, 60.0);
                var inside = circle.TestRegionPoint(512, 512) == 1;
                var outside = circle.TestRegionPoint(100, 100) == 0;
                Expect(inside && outside, $"inside={inside} outside={outside}");
                return "内点=1 外点=0";
            });
        }

        private static void MeasurementCases()
        {
            Add("measure/circle-radius", "Plugin.MeasureCircle", () =>
            {
                var e = Entry("standard-part/circle-d120.png");
                var img = Load(e.File);
                var biggest = img.Threshold(1.0, 255.0).Connection().SelectShapeStd("max_area", 100);
                double row, col, radius;
                biggest.SmallestCircle(out row, out col, out radius);
                Expect(Math.Abs(radius - e.FactD("radius")) <= 1.5, $"半径={radius:0.##}，期望 {e.FactD("radius")}");
                Expect(Math.Abs(row - e.FactD("centerRow")) <= 1.5 && Math.Abs(col - e.FactD("centerCol")) <= 1.5,
                    $"圆心=({row:0.#},{col:0.#})，期望 ({e.FactD("centerRow")},{e.FactD("centerCol")})");
                return $"r={radius:0.##} center=({row:0.#},{col:0.#})";
            });

            Add("measure/rect-size-angle", "Plugin.MeasureRect", () =>
            {
                var e = Entry("standard-part/rect-300x200-rot15.png");
                var img = Load(e.File);
                var biggest = img.Threshold(1.0, 255.0).Connection().SelectShapeStd("max_area", 100);
                double row, col, phi, l1, l2;
                biggest.SmallestRectangle2(out row, out col, out phi, out l1, out l2);

                var shortSide = Math.Min(l1, l2);
                var longSide = Math.Max(l1, l2);
                var phiDeg = Math.Abs(phi * 180.0 / Math.PI);

                // HALCON 约定：smallest_rectangle2 的 Length1/Length2 是**半长**，
                // 所以 300×200 的件应得到 150/100（模块里要乘 2 才是尺寸）。
                // 容差 3px：兼容层按"含端点像素"口径每边 +0.5，旋转后栅格化再差 ~1.5px，
                // 实测 302.5（偏大 0.8%）；这是口径差异，不是算法错，收紧反而会变成假失败。
                Expect(Math.Abs(longSide * 2 - e.FactD("length1")) <= 3.0, $"长边={longSide * 2:0.##}，期望 {e.FactD("length1")}");
                Expect(Math.Abs(shortSide * 2 - e.FactD("length2")) <= 3.0, $"短边={shortSide * 2:0.##}，期望 {e.FactD("length2")}");
                Expect(Math.Abs(phiDeg - e.FactD("angleDeg")) <= 1.0, $"角度={phiDeg:0.##}°，期望 {e.FactD("angleDeg")}°");
                return $"{longSide * 2:0.#}×{shortSide * 2:0.#} φ={phiDeg:0.##}°";
            });
        }

        private static void MatchingCases()
        {
            Add("matching/ncc-find", "Plugin.Matching", () =>
            {
                var tplEntry = Entry("matching/match-template.png");
                var sceneEntry = Entry("matching/match-scene.png");

                var tpl = Load(tplEntry.File);
                var scene = Load(sceneEntry.File);

                var model = tpl.CreateNccModel(1, -0.39, 0.79, "auto", "use_polarity");
                CvTuple row, col, angle, score;
                scene.FindNccModel(model, -0.39, 0.79, 0.3, 1, 0.5, "true", 1,
                    out row, out col, out angle, out score);

                var r = row.DArr.FirstOrDefault();
                var c = col.DArr.FirstOrDefault();
                var a = angle.DArr.FirstOrDefault();
                var s = score.DArr.FirstOrDefault();

                Expect(s >= 0.3, $"匹配得分={s:0.###}，低于 0.3（未命中）");
                Expect(Math.Abs(r - sceneEntry.FactD("targetRow")) <= 4, $"行={r:0.#}，期望 {sceneEntry.FactD("targetRow")}");
                Expect(Math.Abs(c - sceneEntry.FactD("targetCol")) <= 4, $"列={c:0.#}，期望 {sceneEntry.FactD("targetCol")}");

                // 断言的是**框架口径**角（frameworkAngleDeg = -内容旋转角），不是图像内容旋转角。
                // 带符号比较：之前这里取了 Abs，把"符号反了"当成通过，掩盖了真 bug。
                var angleDeg = a * 180.0 / Math.PI;
                // NCC 的角度搜索是 10° 步进（兼容层 Math.PI/18），离散误差最多 ±5°，故给 6° 容差
                Expect(Math.Abs(angleDeg - sceneEntry.FactD("frameworkAngleDeg")) <= 6,
                    $"角度={angleDeg:0.##}°，期望 {sceneEntry.FactD("frameworkAngleDeg")}°（±6°，带符号）");

                return $"score={s:0.###} pos=({r:0.#},{c:0.#}) angle={angleDeg:0.##}°";
            });

            // 形状模板（边缘梯度）：与 NCC 是两条完全不同的实现，Plugin.Matching1 选「形状模板」时走这里。
            // 只测 NCC 会漏掉整条 TemplateSearch 的 shape 分支。
            Add("matching/shape-model", "Plugin.Matching1", () =>
            {
                var tplEntry = Entry("matching/match-template.png");
                var sceneEntry = Entry("matching/match-scene.png");

                var tpl = Load(tplEntry.File);
                var scene = Load(sceneEntry.File);

                var model = tpl.CreateShapeModel(0, -0.39, 0.79, 0.1, "auto", "use_polarity", 30, 10);
                CvTuple row, col, angle, scale, score;
                model.FindScaledShapeModel(scene, -0.39, 0.79, 1.0, 1.0, 0.3, 1, 0.5,
                    "least_squares", 0, 0.9, out row, out col, out angle, out scale, out score);

                var r = row.DArr.FirstOrDefault();
                var c = col.DArr.FirstOrDefault();
                var a = angle.DArr.FirstOrDefault();
                var s = score.DArr.FirstOrDefault();

                Expect(s >= 0.3, $"形状匹配得分={s:0.###}，低于 0.3（未命中）");
                Expect(Math.Abs(r - sceneEntry.FactD("targetRow")) <= 4, $"行={r:0.#}，期望 {sceneEntry.FactD("targetRow")}");
                Expect(Math.Abs(c - sceneEntry.FactD("targetCol")) <= 4, $"列={c:0.#}，期望 {sceneEntry.FactD("targetCol")}");

                var angleDeg = a * 180.0 / Math.PI;
                Expect(Math.Abs(angleDeg - sceneEntry.FactD("frameworkAngleDeg")) <= 8,
                    $"角度={angleDeg:0.##}°，期望 {sceneEntry.FactD("frameworkAngleDeg")}°（±8°，带符号）");

                return $"score={s:0.###} pos=({r:0.#},{c:0.#}) angle={angleDeg:0.##}°";
            });
        }

        private static void CodeCases()
        {
            Add("code/qr", "Plugin.QRCode", () =>
            {
                var e = Entry("code/qr-1.png");
                var text = ReadDataCode(e.File, "QR Code");
                Expect(text == e.FactS("text"), $"解码='{text}'，期望='{e.FactS("text")}'");
                return $"QR='{text}'";
            });

            Add("code/datamatrix", "Plugin.QRCode", () =>
            {
                var e = Entry("code/dm-1.png");
                var text = ReadDataCode(e.File, "Data Matrix ECC 200");
                Expect(text == e.FactS("text"), $"解码='{text}'，期望='{e.FactS("text")}'");
                return $"DM='{text}'";
            });

            Add("code/code128", "Plugin.QRCode", () =>
            {
                var e = Entry("code/barcode128-1.png");
                var img = Load(e.File);
                CvObject symbols;
                CvTuple texts;
                CvOperatorSet.FindBarCode(img, out symbols, new CvTuple(""), new CvTuple("128"), out texts);
                var text = texts.SArr.FirstOrDefault() ?? "";
                Expect(text == e.FactS("text"), $"解码='{text}'，期望='{e.FactS("text")}'");
                return $"Code128='{text}'";
            });
        }

        private static void CalibrationCases()
        {
            Add("calibration/9pt-hommat", "Plugin.NPointCal", () =>
            {
                var e = Entry("calibration/calib-9pt.png");
                var px = e.FactDArr("centersCol");
                var py = e.FactDArr("centersRow");
                var scale = e.FactD("scaleMmPerPx");
                var qx = px.Select(v => v * scale).ToArray();
                var qy = py.Select(v => v * scale).ToArray();

                CvTuple homMat;
                CvOperatorSet.VectorToHomMat2d(
                    new CvTuple(px), new CvTuple(py), new CvTuple(qx), new CvTuple(qy), out homMat);

                // 用一个不在标定点里的像素验证映射：col=300,row=1000 → (30,100)mm
                CvTuple outX, outY;
                CvOperatorSet.AffineTransPoint2d(homMat, new CvTuple(300.0), new CvTuple(1000.0), out outX, out outY);

                var mx = outX.D;
                var my = outY.D;
                Expect(Math.Abs(mx - 30.0) <= 0.5 && Math.Abs(my - 100.0) <= 0.5,
                    $"映射=(col={mx:0.##},row={my:0.##})，期望 (30,100)");
                return $"9 点标定 → col=300,row=1000 ⇒ ({mx:0.##},{my:0.##})mm";
            });
        }

        private static void GeometryCases()
        {
            Add("geometry/fit-circle", "Plugin.FitCircle", () =>
            {
                var cx = 400.0;
                var cy = 500.0;
                var radius = 80.0;
                var rows = new List<double>();
                var cols = new List<double>();
                for (var i = 0; i < 360; i += 5)
                {
                    var t = i * Math.PI / 180.0;
                    rows.Add(cy + radius * Math.Sin(t));
                    cols.Add(cx + radius * Math.Cos(t));
                }

                CvObject contour;
                CvOperatorSet.GenContourPolygonXld(out contour, new CvTuple(rows.ToArray()), new CvTuple(cols.ToArray()));

                CvTuple fr, fc, frad, sp, ep, order;
                CvOperatorSet.FitCircleContourXld(contour, new CvTuple("algebraic"), new CvTuple(-1),
                    new CvTuple(0), new CvTuple(0), new CvTuple(0), new CvTuple(0),
                    out fr, out fc, out frad, out sp, out ep, out order);

                Expect(Math.Abs(frad.D - radius) <= 0.5, $"拟合半径={frad.D:0.##}，期望 {radius}");
                Expect(Math.Abs(fr.D - cy) <= 0.5 && Math.Abs(fc.D - cx) <= 0.5,
                    $"拟合圆心=({fr.D:0.#},{fc.D:0.#})，期望 ({cy},{cx})");
                return $"r={frad.D:0.##} center=({fr.D:0.#},{fc.D:0.#})";
            });

            Add("geometry/fit-line", "Plugin.FitLine", () =>
            {
                // 15° 直线上的点
                var rows = new List<double>();
                var cols = new List<double>();
                for (var x = 100; x <= 900; x += 20)
                {
                    cols.Add(x);
                    rows.Add(500 + (x - 100) * Math.Tan(15 * Math.PI / 180.0));
                }

                CvObject contour;
                CvOperatorSet.GenContourPolygonXld(out contour, new CvTuple(rows.ToArray()), new CvTuple(cols.ToArray()));

                CvTuple rb, cb, re, ce, nr, nc, dist;
                CvOperatorSet.FitLineContourXld(contour, new CvTuple("tukey"), new CvTuple(-1),
                    new CvTuple(0), new CvTuple(0), new CvTuple(0),
                    out rb, out cb, out re, out ce, out nr, out nc, out dist);

                var angle = Math.Abs(Math.Atan2(re.D - rb.D, ce.D - cb.D) * 180.0 / Math.PI);
                Expect(Math.Abs(angle - 15) <= 0.5, $"拟合角度={angle:0.##}°，期望 15°");
                return $"角度={angle:0.##}°";
            });

            Add("geometry/distance", "Plugin.DistancePP", () =>
            {
                CvTuple d1, d2;
                CvOperatorSet.DistancePp(new CvTuple(0.0), new CvTuple(0.0), new CvTuple(3.0), new CvTuple(4.0), out d1);
                // 点 (0,0) 到直线 y=10 的距离 = 10
                CvOperatorSet.DistancePl(new CvTuple(0.0), new CvTuple(0.0),
                    new CvTuple(10.0), new CvTuple(0.0), new CvTuple(10.0), new CvTuple(100.0), out d2);
                Expect(Math.Abs(d1.D - 5) <= 1e-6, $"两点距离={d1.D}，期望 5");
                Expect(Math.Abs(d2.D - 10) <= 1e-6, $"点到线距离={d2.D}，期望 10");
                return $"pp={d1.D} pl={d2.D}";
            });

            // 点到线垂足 + 点线距：Plugin.DistancePL 的 PLPedal 就是这两步拼出来的，
            // 模块里只做了 out 值搬运，所以断言算子等于断言模块。
            Add("geometry/projection-pl", "Plugin.DistancePL", () =>
            {
                // 全部按 (row, col) 传参（兼容层签名如此，插件的 X/Y 命名只是历史包袱）
                double pr, pc;
                CvMisc.ProjectionPl(300.0, 300.0, 100.0, 100.0, 100.0, 500.0, out pr, out pc);
                var dis = CvMisc.DistancePl(300.0, 300.0, 100.0, 100.0, 100.0, 500.0);
                Expect(Math.Abs(pr - 100) <= 1e-6 && Math.Abs(pc - 300) <= 1e-6,
                    $"垂足=({pr:0.##},{pc:0.##})，期望 (100,300)");
                Expect(Math.Abs(dis - 200) <= 1e-6, $"点线距={dis:0.##}，期望 200");
                return $"垂足=({pr:0.#},{pc:0.#}) 距离={dis:0.#}";
            });

            // 斜线上的点线距：Plugin.LinesDistance 逐点求 max/min/avg 的底层算子。
            // 轴对齐的线测不出 dr/dc 写反，45° 线才能。
            Add("geometry/distance-pl-oblique", "Plugin.LinesDistance", () =>
            {
                // 直线 (0,0)→(100,100)，点 (0,100)：距离 = 100/√2 ≈ 70.711
                var dis = CvMisc.DistancePl(0.0, 100.0, 0.0, 0.0, 100.0, 100.0);
                var expect = 100 / Math.Sqrt(2);
                Expect(Math.Abs(dis - expect) <= 1e-3, $"点线距={dis:0.####}，期望 {expect:0.####}");
                return $"点线距={dis:0.###}（期望 {expect:0.###}）";
            });

            // 两直线交点 + 平行判定：Plugin.BuildLl 的全部计算
            Add("geometry/intersection-ll", "Plugin.BuildLl", () =>
            {
                double row, col;
                int parallel;
                CvMisc.IntersectionLl(0.0, 0.0, 100.0, 100.0, 0.0, 100.0, 100.0, 0.0, out row, out col, out parallel);
                Expect(parallel == 0 && Math.Abs(row - 50) <= 1e-6 && Math.Abs(col - 50) <= 1e-6,
                    $"交点=({row:0.##},{col:0.##}) 平行={parallel}，期望 (50,50) 且不平行");

                // 两条水平线 row=0 与 row=50（dr 都为 0）→ 必须判平行
                double row2, col2;
                int parallel2;
                CvMisc.IntersectionLl(0.0, 0.0, 0.0, 100.0, 50.0, 0.0, 50.0, 100.0, out row2, out col2, out parallel2);
                Expect(parallel2 == 1, $"平行判定={parallel2}，期望 1");
                return $"交点=({row:0.#},{col:0.#}) 平行判定 {parallel}/{parallel2}";
            });

            // 刚体变换：VectorAngleToRigid + AffineTransPoint2d，Plugin.Coordinate 的核心链路
            Add("geometry/vector-angle-rigid", "Plugin.Coordinate", () =>
            {
                CvTuple hom;
                CvOperatorSet.VectorAngleToRigid(new CvTuple(0.0), new CvTuple(0.0), new CvTuple(0.0),
                    new CvTuple(100.0), new CvTuple(200.0), new CvTuple(Math.PI / 2), out hom);

                CvTuple qr, qc;
                CvOperatorSet.AffineTransPoint2d(hom, new CvTuple(0.0), new CvTuple(0.0), out qr, out qc);
                Expect(Math.Abs(qr.D - 100) <= 1e-6 && Math.Abs(qc.D - 200) <= 1e-6,
                    $"原点映射到 ({qr.D:0.##},{qc.D:0.##})，期望 (100,200)");

                CvTuple qr2, qc2;
                CvOperatorSet.AffineTransPoint2d(hom, new CvTuple(100.0), new CvTuple(0.0), out qr2, out qc2);
                Expect(Math.Abs(qr2.D - 100) <= 1e-6 && Math.Abs(qc2.D - 100) <= 1e-6,
                    $"点 (100,0) 映射到 ({qr2.D:0.##},{qc2.D:0.##})，期望 (100,100)");
                return $"原点→({qr.D:0.#},{qc.D:0.#}) 点(100,0)→({qr2.D:0.#},{qc2.D:0.#})";
            });

            // 绕指定中心旋转：Plugin.CalculateOffset 在 EnableRotateCenter 时走的就是这条路。
            // 中心必须自己不动，否则算出来的 OffsetR 会把整件产品带偏。
            Add("geometry/rotate-about-center", "Plugin.CalculateOffset", () =>
            {
                CvTuple hom, rot;
                CvOperatorSet.HomMat2dIdentity(out hom);
                CvOperatorSet.HomMat2dRotate(hom, new CvTuple(Math.PI / 2),
                    new CvTuple(500.0), new CvTuple(500.0), out rot);

                CvTuple cr, cc;
                CvOperatorSet.AffineTransPoint2d(rot, new CvTuple(500.0), new CvTuple(500.0), out cr, out cc);
                Expect(Math.Abs(cr.D - 500) <= 1e-6 && Math.Abs(cc.D - 500) <= 1e-6,
                    $"中心被移动了：({cr.D:0.##},{cc.D:0.##})，期望 (500,500)");

                // 相对中心 (dr=100, dc=200)，旋转约定 row'=col / col'=-row ⇒ 相对变 (200,-100)
                CvTuple qr, qc;
                CvOperatorSet.AffineTransPoint2d(rot, new CvTuple(600.0), new CvTuple(700.0), out qr, out qc);
                Expect(Math.Abs(qr.D - 700) <= 1e-6 && Math.Abs(qc.D - 400) <= 1e-6,
                    $"点 (600,700) 旋转后=({qr.D:0.##},{qc.D:0.##})，期望 (700,400)");
                return $"中心不动，点(600,700)→({qr.D:0.#},{qc.D:0.#})";
            });
        }

        private static void PreprocessCases()
        {
            Add("preprocess/decompose3", "Plugin.PerProcessing", () =>
            {
                var img = Load("preprocess/rgb-bars.png");
                var channels = img.CountChannels().I;
                CvImage g, b;
                var r = img.Decompose3(out g, out b);
                Expect(channels == 3, $"原图通道数={channels}，期望 3");
                Expect(r.CountChannels().I == 1 && g.CountChannels().I == 1 && b.CountChannels().I == 1,
                    "分解后通道数不为 1");
                // 红色条上 R=255/G=0/B=0
                var barRed = Entry("preprocess/rgb-bars.png").FactD("redBarX") + 50;
                var gv = new[] { r.GetGrayval(180, (int)barRed).D, g.GetGrayval(180, (int)barRed).D, b.GetGrayval(180, (int)barRed).D };
                Expect(gv[0] == 255 && gv[1] == 0 && gv[2] == 0, $"红条处 RGB=({gv[0]},{gv[1]},{gv[2]})，期望 (255,0,0)");
                return $"通道分解 R/G/B 红条=({gv[0]},{gv[1]},{gv[2]})";
            });

            Add("preprocess/binary-threshold-auto", "Plugin.PerProcessing", () =>
            {
                var img = Load("preprocess/gray-gradient.png");
                int used;
                var region = img.BinaryThreshold("max_separability", "light", out used);
                var mid = Entry("preprocess/gray-gradient.png").FactD("midGray");
                Expect(Math.Abs(used - mid) <= 10, $"自动阈值={used}，期望≈{mid}");
                int w, h;
                img.GetImageSize(out w, out h);
                var ratio = region.Area.D / (w * h);
                Expect(Rel(ratio, 0.5) < 0.05, $"亮区占比={ratio:0.###}，期望≈0.5");
                return $"used={used} 亮区占比={ratio:0.###}";
            });

            Add("preprocess/gray-erosion", "Plugin.PerProcessing", () =>
            {
                var help = new PretreatHelp();
                var img = Load("preprocess/thin-lines.png");
                CvImage eroded;
                help.GrayErosion(img, out eroded, 3, 3);
                var before = BrightPixels(img);
                var after = BrightPixels(eroded);
                Expect(after < before, $"腐蚀后亮像素 {after} 未少于原图 {before}");
                return $"亮像素 {before} → {after}";
            });

            Add("preprocess/invert", "Plugin.PerProcessing", () =>
            {
                var help = new PretreatHelp();
                var img = Load("preprocess/gray-gradient.png");
                CvImage inverted;
                // 注意参数语义：A=true 表示"不反相"（透传），A=false 才真正取反。
                // 这是原插件 UI 的绑定方式（勾选=保持原样），不是这里能改的接口约定。
                help.InvertImage(img, out inverted, false);
                var left = inverted.GetGrayval(256, 0).D;
                Expect(left >= 250, $"反相后左端灰度={left}，期望≈255");
                return $"反相左端={left}";
            });
        }

        private static void ImageCases()
        {
            Add("image/size-channels", "Plugin.GrabImage", () =>
            {
                var e = Entry("general/general-1024x768.png");
                var img = Load(e.File);
                int w, h;
                img.GetImageSize(out w, out h);
                var ch = img.CountChannels().I;
                Expect(w == e.Width && h == e.Height, $"尺寸={w}x{h}，期望 {e.Width}x{e.Height}");
                Expect(ch == e.FactD("channels"), $"通道数={ch}，期望 {e.FactD("channels")}");
                return $"{w}x{h} ch={ch}";
            });

            Add("image/gray-range", "Plugin.GrabImage", () =>
            {
                var e = Entry("preprocess/gray-gradient.png");
                var img = Load(e.File);
                int w, h;
                img.GetImageSize(out w, out h);
                var min = img.GetGrayval(256, 0).D;
                var max = img.GetGrayval(256, w - 1).D;
                Expect(min == e.FactD("minGray"), $"左端灰度={min}，期望 {e.FactD("minGray")}");
                Expect(max == e.FactD("maxGray"), $"右端灰度={max}，期望 {e.FactD("maxGray")}");
                return $"灰度范围 {min}..{max}";
            });

            Add("image/save-reload", "Plugin.SaveImage", () =>
            {
                var e = Entry("standard-part/circle-d120.png");
                var img = Load(e.File);

                var temp = Path.Combine(Path.GetTempPath(), "vision-atlas-roundtrip.png");
                img.WriteImage("png", 0, temp);
                var reloaded = new CvImage(temp);
                var area1 = img.Threshold(1.0, 255.0).Area.D;
                var area2 = reloaded.Threshold(1.0, 255.0).Area.D;
                TryDelete(temp);
                Expect(Math.Abs(area1 - area2) < 1, $"存盘前后面积 {area1:0.#} vs {area2:0.#}");
                return $"存盘重载面积一致={area1:0.#}";
            });
        }
        #endregion

        #region 覆盖率
        private static void PrintCoverage()
        {
            var plugins = ScanPlugins();
            var categories = new Dictionary<string, List<string>>
            {
                { "图像算子（图集验证）", new List<string>() },
                { "设备类（虚拟设备验证）", new List<string>() },
                { "逻辑/变量（无需图像）", new List<string>() },
                { "未分类", new List<string>() },
            };

            foreach (var p in plugins)
                categories[Classify(p)].Add(p);

            Console.WriteLine();
            Console.WriteLine("=== 插件无硬件覆盖盘点（需求原口径：62 个算子） ===");
            foreach (var kv in categories)
            {
                Console.WriteLine($"{kv.Key}：{kv.Value.Count} 个");
                if (kv.Value.Count == 0) continue;

                if (kv.Key != "图像算子（图集验证）")
                {
                    Console.WriteLine("  " + string.Join("、", kv.Value.Select(ShortName)));
                    continue;
                }

                // 图像算子组再切一刀：哪些插件被用例直接点名断言，哪些只是走同一套底层算子间接受益。
                // 混在一起报"26 个已覆盖"会掩盖"12 个其实没人测"这个事实。
                var asserted = new HashSet<string>(Results.Select(r => r.Plugin), StringComparer.OrdinalIgnoreCase);
                var direct = kv.Value.Where(p => asserted.Contains(p)).ToList();
                var indirect = kv.Value.Where(p => !asserted.Contains(p)).ToList();
                Console.WriteLine($"  有直接断言用例：{direct.Count} 个（对应用例 {Results.Count} 条）");
                Console.WriteLine("    " + string.Join("、", direct.Select(ShortName)));
                if (indirect.Count > 0)
                    Console.WriteLine($"  仅间接覆盖（后续补用例）：{indirect.Count} 个 → "
                                      + string.Join("、", indirect.Select(ShortName)));
            }

            Console.WriteLine($"合计 {plugins.Count} 个插件工程。");
        }

        private static List<string> ScanPlugins()
        {
            // 视觉源码已从 plugins/Vision 迁移到 src/WhTechGP.Vision；
            // 兼容旧布局，保证迁移前后测试工具都能运行。
            var root = AtlasPaths.RepoRoot();
            var dir = Path.Combine(root, "src", "WhTechGP.Vision", "Plugins");
            if (!Directory.Exists(dir)) dir = Path.Combine(root, "plugins", "Vision", "Plugins");
            if (!Directory.Exists(dir)) return new List<string>();
            return Directory.GetFiles(dir, "*.csproj", SearchOption.AllDirectories)
                .Select(Path.GetFileNameWithoutExtension)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s)
                .ToList();
        }

        private static readonly HashSet<string> ImagePlugins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Plugin.Blob", "Plugin.Matching", "Plugin.Matching1",
            "Plugin.MeasureCircle", "Plugin.MeasureLine", "Plugin.MeasureRect", "Plugin.QRCode",
            "Plugin.PerProcessing", "Plugin.CreateROI", "Plugin.CreatePoints",
            "Plugin.FitCircle", "Plugin.FitLine", "Plugin.BuildLl",
            "Plugin.DistancePL", "Plugin.DistancePP", "Plugin.LinesDistance",
            "Plugin.NPointCal", "Plugin.Coordinate", "Plugin.CalculateOffset", "Plugin.RotateNewPoint",
            "Plugin.GrabImage", "Plugin.SaveImage", "Plugin.ShowImage", "Plugin.ImageScript",
            "Plugin.DiplayData", "Plugin.ShowPoint",
        };

        private static readonly HashSet<string> DevicePlugins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Plugin.CameraBasler", "Plugin.CameraDaHeng", "Plugin.CameraHikVision",
            "Plugin.CameraMindVision", "Plugin.CameraOPT", "Plugin.CameraVirtual",
            "Plugin.ZMotion", "Plugin.MotionVirtual", "Plugin.LaserVirtual",
            "Plugin.StartLaser", "Plugin.WaitLaserFinish",
            "Plugin.PLCCommunicate", "Plugin.PLCRead", "Plugin.PLCWrite",
            "Plugin.HKSetOutPut", "Plugin.ReceiveStr", "Plugin.SendStr",
        };

        private static string Classify(string plugin)
        {
            if (ImagePlugins.Contains(plugin)) return "图像算子（图集验证）";
            if (DevicePlugins.Contains(plugin)) return "设备类（虚拟设备验证）";
            if (plugin.StartsWith("Plugin.", StringComparison.OrdinalIgnoreCase)) return "逻辑/变量（无需图像）";
            return "未分类";
        }

        private static string ShortName(string plugin)
        {
            return plugin.StartsWith("Plugin.", StringComparison.OrdinalIgnoreCase) ? plugin.Substring(7) : plugin;
        }
        #endregion

        #region 工具
        private static void Add(string id, string plugin, Func<string> body)
        {
            try
            {
                var detail = body();
                Results.Add(new CaseResult { Id = id, Plugin = plugin, Pass = true, Detail = detail });
                Console.WriteLine($"PASS {id,-34} {detail}");
            }
            catch (Exception ex)
            {
                var msg = ex is AssertFailed ? ex.Message : ex.GetType().Name + ": " + ex.Message;
                Results.Add(new CaseResult { Id = id, Plugin = plugin, Pass = false, Detail = msg });
                Console.WriteLine($"FAIL {id,-34} {msg}");
            }
        }

        private static void Expect(bool condition, string message)
        {
            if (!condition) throw new AssertFailed(message);
        }

        private static double Rel(double actual, double expect)
        {
            if (Math.Abs(expect) < 1e-9) return Math.Abs(actual);
            return Math.Abs(actual - expect) / Math.Abs(expect);
        }

        private static string Fmt(IEnumerable<double> values)
        {
            return string.Join(",", values.Select(v => v.ToString("0.#")));
        }

        private static AtlasEntry Entry(string relFile)
        {
            var e = _manifest.Images.FirstOrDefault(i => i.File == relFile);
            if (e == null)
                throw new AssertFailed($"manifest.json 里没有 {relFile}，请先执行 gen");
            return e;
        }

        private static CvImage Load(string relFile)
        {
            var path = Path.Combine(_root, relFile.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
                throw new AssertFailed($"图集文件缺失：{relFile}");
            return new CvImage(path);
        }

        private static int CountDefects(string relFile)
        {
            var e = Entry(relFile);
            var img = Load(relFile);

            // 只在白板范围内找暗点：白板外的黑底必须排除，否则永远"有缺陷"。
            // GenRectangle1 的 row2/col2 是**闭区间**（HALCON 约定），所以这里要 -1，
            // 否则多带进白板右/下各 1px 的黑边，被判成一整条 L 形缺陷（面积 1401）。
            var plate = new CvRegion(
                e.FactD("plateY"), e.FactD("plateX"),
                e.FactD("plateY") + e.FactD("plateH") - 1,
                e.FactD("plateX") + e.FactD("plateW") - 1);

            var dark = img.ReduceDomain(plate).Threshold(0.0, 80.0);
            var areas = dark.Connection().Area.DArr;
            // 面积过小的噪点不算缺陷
            return areas.Count(a => a >= 20);
        }

        private static double BrightPixels(CvImage img)
        {
            return img.Threshold(1.0, 255.0).Area.DArr.Sum();
        }

        private static string ReadDataCode(string relFile, string symbolType)
        {
            var img = Load(relFile);

            CvTuple handle;
            CvOperatorSet.CreateDataCode2dModel(new CvTuple(symbolType), new CvTuple(""), new CvTuple(""), out handle);

            CvObject symbols;
            CvTuple resultHandles, texts;
            CvOperatorSet.FindDataCode2d(img, out symbols, handle, new CvTuple(""), new CvTuple(""),
                out resultHandles, out texts);

            return texts.SArr.FirstOrDefault() ?? "";
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // 临时文件删不掉不影响结论
            }
        }

        private static void PrintResults()
        {
            Console.WriteLine();
            Console.WriteLine($"=== 用例结果：{Results.Count(r => r.Pass)}/{Results.Count} 通过 ===");
        }
        #endregion
    }
}
