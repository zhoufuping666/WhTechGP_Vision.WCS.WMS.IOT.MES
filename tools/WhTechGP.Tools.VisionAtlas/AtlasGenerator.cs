using System;
using System.Collections.Generic;
using System.IO;
using OpenCvSharp;
using ZXing;
using ZXing.Common;

namespace WhTechGP.Tools.VisionAtlas
{
    /// <summary>
    /// 图集生成器：所有测试图都由代码生成，参数写在代码里、结果写进 manifest.json。
    /// <para>
    /// 不用"手工截图"是为了可复现：改一个尺寸/角度，重跑一次 gen，manifest 与验证器一起更新，
    /// 不会出现"图换了、预期还是旧的"这种最难查的假失败。
    /// </para>
    /// </summary>
    internal static class AtlasGenerator
    {
        public static int Run()
        {
            var root = AtlasPaths.AtlasRoot();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
            Directory.CreateDirectory(root);

            var manifest = new AtlasManifest
            {
                GeneratedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"),
                Generator = "tools/WhTechGP.Tools.VisionAtlas gen",
            };

            GenerateCalibration(root, manifest);
            GenerateCodes(root, manifest);
            GenerateStandardParts(root, manifest);
            GenerateMatching(root, manifest);
            GenerateDefects(root, manifest);
            GeneratePreprocess(root, manifest);
            GenerateGeneral(root, manifest);

            ManifestIo.Save(manifest, AtlasPaths.ManifestFile());

            Console.WriteLine($"图集已生成：{root}");
            Console.WriteLine($"共 {manifest.Images.Count} 张图 + manifest.json");
            foreach (var e in manifest.Images)
                Console.WriteLine($"  {e.Kind,-14} {e.File,-40} {e.Width}x{e.Height} ch={e.Channels}  {string.Join(",", e.UsedBy)}");

            return 0;
        }

        #region 标定
        private static void GenerateCalibration(string root, AtlasManifest manifest)
        {
            // 9 点标定板：3×3 实心圆，间距 700，首点 (300,300)，半径 60
            const int size = 2000;
            const double spacing = 700;
            const double first = 300;
            const double radius = 60;

            var img = new Mat(size, size, MatType.CV_8UC1, Scalar.All(0));
            var rows = new List<double>();
            var cols = new List<double>();
            for (var r = 0; r < 3; r++)
            {
                for (var c = 0; c < 3; c++)
                {
                    var row = first + r * spacing;
                    var col = first + c * spacing;
                    rows.Add(row);
                    cols.Add(col);
                    Cv2.Circle(img, new Point((int)col, (int)row), (int)radius, Scalar.All(255), -1, LineTypes.Link8);
                }
            }

            var entry = Save(root, img, "calibration/calib-9pt.png", "calibration",
                "9 点标定板：3×3 实心圆，用于像素↔机械坐标映射",
                new[] { "Plugin.NPointCal", "Plugin.Coordinate", "Plugin.CalculateOffset", "Plugin.RotateNewPoint" });
            entry.Fact("pointCount", 9);
            entry.Fact("radius", radius);
            entry.Fact("spacing", spacing);
            entry.Fact("centersRow", rows);
            entry.Fact("centersCol", cols);
            // 像素 → 机械（mm）的线性映射：1px = 0.1mm，供标定类算子验证
            entry.Fact("scaleMmPerPx", 0.1);
            manifest.Images.Add(entry);

            // 棋盘格：可视化/人工核对用，不参与断言
            const int boardSize = 800;
            const int cell = 100;
            var chess = new Mat(boardSize, boardSize, MatType.CV_8UC1, Scalar.All(0));
            for (var r = 0; r < boardSize / cell; r++)
                for (var c = 0; c < boardSize / cell; c++)
                    if (((r + c) & 1) == 0)
                        Cv2.Rectangle(chess,
                            new Rect(c * cell, r * cell, cell, cell), Scalar.All(255), -1);

            manifest.Images.Add(Save(root, chess, "calibration/calib-chess.png", "calibration",
                "8×8 棋盘格（100px 格），人工核对标定算法用",
                new[] { "Plugin.NPointCal" }));
        }
        #endregion

        #region 码图
        private static void GenerateCodes(string root, AtlasManifest manifest)
        {
            AddCode(root, manifest, "code/qr-1.png", BarcodeFormat.QR_CODE, "WHTECH-GP-0001", 600, 600,
                "QR 码（版本自适应，内容 WHTECH-GP-0001）", "Plugin.QRCode");

            AddCode(root, manifest, "code/dm-1.png", BarcodeFormat.DATA_MATRIX, "DM-0001", 420, 420,
                "DataMatrix 码（内容 DM-0001）", "Plugin.QRCode");

            AddCode(root, manifest, "code/barcode128-1.png", BarcodeFormat.CODE_128, "ABC123456", 800, 260,
                "Code128 一维码（内容 ABC123456）", "Plugin.QRCode");
        }

        private static void AddCode(
            string root,
            AtlasManifest manifest,
            string relPath,
            BarcodeFormat format,
            string text,
            int width,
            int height,
            string purpose,
            string usedBy)
        {
            var hints = new Dictionary<EncodeHintType, object>
            {
                { EncodeHintType.MARGIN, format == BarcodeFormat.QR_CODE ? 4 : 10 },
                { EncodeHintType.PURE_BARCODE, true },
            };

            BitMatrix matrix = new MultiFormatWriter().encode(text, format, width, height, hints);

            // 1 模块 = 1 像素，先铺到白底上（模块为黑），再整体放大到目标尺寸
            var canvasW = matrix.Width + 40;
            var canvasH = matrix.Height + 40;
            var canvas = new Mat(canvasH, canvasW, MatType.CV_8UC1, Scalar.All(255));

            for (var y = 0; y < matrix.Height; y++)
            {
                for (var x = 0; x < matrix.Width; x++)
                {
                    if (matrix[x, y])
                        canvas.Set(y + 20, x + 20, (byte)0);
                }
            }

            var entry = Save(root, canvas, relPath, "code", purpose, new[] { usedBy });
            entry.Fact("codeType", format.ToString());
            entry.Fact("text", text);
            manifest.Images.Add(entry);
        }
        #endregion

        #region 标准件
        private static void GenerateStandardParts(string root, AtlasManifest manifest)
        {
            const int size = 1024;

            // 圆 ⌀120（r=60），中心 (512,512)
            var circle = new Mat(size, size, MatType.CV_8UC1, Scalar.All(0));
            Cv2.Circle(circle, new Point(512, 512), 60, Scalar.All(255), -1, LineTypes.Link8);
            var circleEntry = Save(root, circle, "standard-part/circle-d120.png", "standard-part",
                "标准圆件：直径 120px，中心 (512,512)，用于圆测量/圆拟合",
                new[] { "Plugin.MeasureCircle", "Plugin.FitCircle" });
            circleEntry.Fact("centerRow", 512);
            circleEntry.Fact("centerCol", 512);
            circleEntry.Fact("radius", 60);
            circleEntry.Fact("diameter", 120);
            manifest.Images.Add(circleEntry);

            // 旋转矩形 300×200，旋转 15°
            var rect = new Mat(size, size, MatType.CV_8UC1, Scalar.All(0));
            var rotated = new RotatedRect(new Point2f(512, 512), new Size2f(300, 200), 15);
            var pts = rotated.Points();
            var poly = new[]
            {
                new Point((int)Math.Round(pts[0].X), (int)Math.Round(pts[0].Y)),
                new Point((int)Math.Round(pts[1].X), (int)Math.Round(pts[1].Y)),
                new Point((int)Math.Round(pts[2].X), (int)Math.Round(pts[2].Y)),
                new Point((int)Math.Round(pts[3].X), (int)Math.Round(pts[3].Y)),
            };
            Cv2.FillConvexPoly(rect, poly, Scalar.All(255));

            var rectEntry = Save(root, rect, "standard-part/rect-300x200-rot15.png", "standard-part",
                "标准矩形件：300×200，绕中心旋转 15°，用于矩形测量/直线拟合",
                new[] { "Plugin.MeasureRect", "Plugin.MeasureLine", "Plugin.FitLine" });
            rectEntry.Fact("centerRow", 512);
            rectEntry.Fact("centerCol", 512);
            rectEntry.Fact("length1", 300);
            rectEntry.Fact("length2", 200);
            rectEntry.Fact("angleDeg", 15);
            manifest.Images.Add(rectEntry);

            // 斑点图：3 个不同半径的实心圆（r=40 / 25 / 8），用于连通域计数与按面积筛选
            var dots = new Mat(size, size, MatType.CV_8UC1, Scalar.All(0));
            Cv2.Circle(dots, new Point(400, 400), 40, Scalar.All(255), -1, LineTypes.Link8);
            Cv2.Circle(dots, new Point(624, 400), 25, Scalar.All(255), -1, LineTypes.Link8);
            Cv2.Circle(dots, new Point(300, 700), 8, Scalar.All(255), -1, LineTypes.Link8);

            var dotsEntry = Save(root, dots, "standard-part/blob-dots.png", "standard-part",
                "斑点图：3 个实心圆（r=40/25/8），用于连通域计数与按面积筛选",
                new[] { "Plugin.Blob", "Plugin.CreateROI", "Plugin.CreatePoints" });
            dotsEntry.Fact("blobCount", 3);
            dotsEntry.Fact("areaR40", Math.PI * 40 * 40);
            dotsEntry.Fact("areaR25", Math.PI * 25 * 25);
            dotsEntry.Fact("areaR8", Math.PI * 8 * 8);
            manifest.Images.Add(dotsEntry);
        }
        #endregion

        #region 匹配
        private static void GenerateMatching(string root, AtlasManifest manifest)
        {
            // 模板：黑底 + 开口圆环 + 不等长十字 + 偏心小圆。
            // 刻意做成"非旋转对称"：环+正十字在 90° 旋转下几乎一样，NCC 会给出同样高的分数，
            // 角度断言就形同虚设 —— 那种模板只能测"找得到"，测不出"角度对不对"。
            const int tplSize = 240;
            var tpl = new Mat(tplSize, tplSize, MatType.CV_8UC1, Scalar.All(0));
            Cv2.Ellipse(tpl, new Point(120, 120), new Size(60, 60), 0, 30, 330, Scalar.All(255), 8, LineTypes.Link8);
            Cv2.Line(tpl, new Point(20, 120), new Point(220, 120), Scalar.All(255), 6, LineTypes.Link8);
            Cv2.Line(tpl, new Point(120, 120), new Point(120, 40), Scalar.All(255), 6, LineTypes.Link8);
            Cv2.Circle(tpl, new Point(170, 70), 12, Scalar.All(255), -1, LineTypes.Link8);

            var tplEntry = Save(root, tpl, "matching/match-template.png", "matching",
                "匹配模板：开口圆环（30°~330°）+ 长横线 + 短竖线 + 偏心小圆的非对称图形，用于创建 NCC/形状模型",
                new[] { "Plugin.Matching", "Plugin.Matching1" });
            tplEntry.Fact("templateSize", tplSize);
            tplEntry.Fact("asymmetricReason", "环+正十字在 90° 旋转下近似自同构，NCC 会给出同样高的分数，测不出角度正确性");
            manifest.Images.Add(tplEntry);

            // 场景：模板粘贴到 (512+37, 512-23) 并旋转 10°
            const int sceneSize = 1024;
            var scene = new Mat(sceneSize, sceneSize, MatType.CV_8UC1, Scalar.All(0));

            // 绕模板自身中心旋转（旋转矩阵已保证中心不动），再整体贴到目标位置。
            // 注意别再叠加平移：warp 的输出就是 240×240，平移会把内容推出画布，得到一张全黑图。
            var m = Cv2.GetRotationMatrix2D(new Point2f(tplSize / 2f, tplSize / 2f), 10, 1);

            var warped = new Mat();
            Cv2.WarpAffine(tpl, warped, m, new Size(tplSize, tplSize),
                InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(0));

            var targetRow = 489;
            var targetCol = 549;
            using (var roi = new Mat(scene, new Rect(targetCol - tplSize / 2, targetRow - tplSize / 2, tplSize, tplSize)))
            {
                Cv2.Max(roi, warped, roi);
            }

            var sceneEntry = Save(root, scene, "matching/match-scene.png", "matching",
                "匹配场景：模板位于 (489,549)，内容按 OpenCV +10° 旋转（框架答案角见 frameworkAngleDeg）",
                new[] { "Plugin.Matching", "Plugin.Matching1" });
            sceneEntry.Fact("targetRow", targetRow);
            sceneEntry.Fact("targetCol", targetCol);
            sceneEntry.Fact("targetAngleDeg", 10);
            // 关键：图像内容按 OpenCV 的 +10° 生成，但框架下游（vector_angle_to_rigid /
            // hom_mat2d_rotate，矩阵 [[cos,sin],[-sin,cos]]）要的是"内容旋转角"的逆，
            // 也就是 -10°。匹配类算子必须回报 -10° 才能把模型轮廓/ROI 跟随到正确姿态。
            // 判定方法：把模板偏心圆点相对中心的偏移 (-50,+50) 用 HomMat2dRotate 转 -10°，
            // 落点灰度 255（压在白点上）；转 +10° 落点灰度 0（黑底）。
            sceneEntry.Fact("frameworkAngleDeg", -10);
            sceneEntry.Fact("angleConvention", "frameworkAngleDeg = -内容旋转角；匹配类算子回报该值供 hommat 直接使用");
            manifest.Images.Add(sceneEntry);
        }
        #endregion

        #region 缺陷
        private static void GenerateDefects(string root, AtlasManifest manifest)
        {
            const int size = 1024;
            var plate = new Rect(112, 212, 800, 600);

            Mat MakePlate(bool withDefect)
            {
                var img = new Mat(size, size, MatType.CV_8UC1, Scalar.All(0));
                Cv2.Rectangle(img, plate, Scalar.All(255), -1);
                if (withDefect)
                    Cv2.Circle(img, new Point(512, 512), 10, Scalar.All(0), -1, LineTypes.Link8);
                return img;
            }

            var ok = Save(root, MakePlate(false), "defect/defect-ok.png", "defect",
                "合格样图：白板无暗点（Blob/阈值判定应为 0 个缺陷）",
                new[] { "Plugin.Blob", "Plugin.PerProcessing" });
            ok.Fact("plateX", plate.X);
            ok.Fact("plateY", plate.Y);
            ok.Fact("plateW", plate.Width);
            ok.Fact("plateH", plate.Height);
            ok.Fact("defectCount", 0);
            manifest.Images.Add(ok);

            var ng = Save(root, MakePlate(true), "defect/defect-ng.png", "defect",
                "缺陷样图：白板上一个 ⌀20 暗点（判定应为 1 个缺陷）",
                new[] { "Plugin.Blob", "Plugin.PerProcessing" });
            ng.Fact("plateX", plate.X);
            ng.Fact("plateY", plate.Y);
            ng.Fact("plateW", plate.Width);
            ng.Fact("plateH", plate.Height);
            ng.Fact("defectCount", 1);
            ng.Fact("defectArea", Math.PI * 10 * 10);
            manifest.Images.Add(ng);
        }
        #endregion

        #region 预处理
        private static void GeneratePreprocess(string root, AtlasManifest manifest)
        {
            // 水平灰度渐变 0→255：自动阈值应落在中值附近
            const int gw = 512, gh = 512;
            var grad = new Mat(gh, gw, MatType.CV_8UC1, Scalar.All(0));
            for (var y = 0; y < gh; y++)
            {
                for (var x = 0; x < gw; x++)
                {
                    var v = (byte)Math.Round(x * 255.0 / (gw - 1));
                    grad.Set(y, x, v);
                }
            }

            var gradEntry = Save(root, grad, "preprocess/gray-gradient.png", "preprocess",
                "水平灰度渐变 0→255，用于阈值/自动阈值验证",
                new[] { "Plugin.PerProcessing", "Plugin.Blob" });
            gradEntry.Fact("minGray", 0);
            gradEntry.Fact("maxGray", 255);
            gradEntry.Fact("midGray", 128);
            manifest.Images.Add(gradEntry);

            // 三通道色条：R/G/B/白/黑/中灰 各一条
            const int bw = 640, bh = 360;
            var b = new Mat(bh, bw, MatType.CV_8UC1, Scalar.All(0));
            var g = new Mat(bh, bw, MatType.CV_8UC1, Scalar.All(0));
            var r = new Mat(bh, bw, MatType.CV_8UC1, Scalar.All(0));
            var bars = new[]
            {
                new { X = 0,   R = 255, G = 0,   B = 0 },
                new { X = 107, R = 0,   G = 255, B = 0 },
                new { X = 214, R = 0,   G = 0,   B = 255 },
                new { X = 321, R = 255, G = 255, B = 255 },
                new { X = 428, R = 0,   G = 0,   B = 0 },
                new { X = 535, R = 128, G = 128, B = 128 },
            };
            foreach (var bar in bars)
            {
                var rect = new Rect(bar.X, 0, 105, bh);
                Cv2.Rectangle(r, rect, Scalar.All(bar.R), -1);
                Cv2.Rectangle(g, rect, Scalar.All(bar.G), -1);
                Cv2.Rectangle(b, rect, Scalar.All(bar.B), -1);
            }

            var color = new Mat();
            Cv2.Merge(new[] { b, g, r }, color);

            var colorEntry = Save(root, color, "preprocess/rgb-bars.png", "preprocess",
                "三通道色条（R/G/B/白/黑/灰），用于通道分解与颜色筛选",
                new[] { "Plugin.PerProcessing", "Plugin.Blob" });
            colorEntry.Fact("barWidth", 105);
            colorEntry.Fact("redBarX", 0);
            colorEntry.Fact("greenBarX", 107);
            colorEntry.Fact("blueBarX", 214);
            manifest.Images.Add(colorEntry);

            // 椒盐噪声（固定种子，保证可复现）
            const int nw = 512, nh = 512;
            var noise = new Mat(nh, nw, MatType.CV_8UC1, Scalar.All(128));
            var rng = new RNG(20261123);
            var noiseCount = 0;
            for (var i = 0; i < 2600; i++)
            {
                var x = rng.Uniform(0, nw);
                var y = rng.Uniform(0, nh);
                var v = (rng.Uniform(0.0, 1.0) > 0.5) ? (byte)255 : (byte)0;
                noise.Set(y, x, v);
                noiseCount++;
            }

            var noiseEntry = Save(root, noise, "preprocess/salt-pepper.png", "preprocess",
                "椒盐噪声图（底灰 128，固定种子），用于滤波验证",
                new[] { "Plugin.PerProcessing" });
            noiseEntry.Fact("baseGray", 128);
            noiseEntry.Fact("noiseCount", noiseCount);
            manifest.Images.Add(noiseEntry);

            // 细线网格：1px 线，形态学腐蚀后应大幅减少面积
            const int lw = 512, lh = 512;
            var lines = new Mat(lh, lw, MatType.CV_8UC1, Scalar.All(0));
            for (var x = 16; x < lw; x += 32)
                Cv2.Line(lines, new Point(x, 0), new Point(x, lh - 1), Scalar.All(255), 1);
            for (var y = 16; y < lh; y += 32)
                Cv2.Line(lines, new Point(0, y), new Point(lw - 1, y), Scalar.All(255), 1);

            var linesEntry = Save(root, lines, "preprocess/thin-lines.png", "preprocess",
                "1px 细线网格，用于腐蚀/膨胀与形态学验证",
                new[] { "Plugin.PerProcessing" });
            linesEntry.Fact("lineSpacing", 32);
            manifest.Images.Add(linesEntry);
        }
        #endregion

        #region 通用
        private static void GenerateGeneral(string root, AtlasManifest manifest)
        {
            const int w = 1024, h = 768;
            var b = new Mat(h, w, MatType.CV_8UC1, Scalar.All(30));
            var g = new Mat(h, w, MatType.CV_8UC1, Scalar.All(30));
            var r = new Mat(h, w, MatType.CV_8UC1, Scalar.All(30));

            for (var y = 0; y < h; y += 2)
            {
                for (var x = 0; x < w; x += 2)
                {
                    var v = (byte)((x * 255 / (w - 1) + y * 255 / (h - 1)) / 2);
                    r.Set(y, x, v);
                }
            }

            Cv2.Circle(g, new Point(300, 300), 120, Scalar.All(220), -1, LineTypes.Link8);
            Cv2.Rectangle(b, new Rect(560, 180, 320, 220), Scalar.All(200), -1);
            Cv2.Line(r, new Point(100, 650), new Point(920, 650), Scalar.All(255), 6);
            Cv2.Circle(b, new Point(700, 550), 70, Scalar.All(255), 3, LineTypes.Link8);

            var img = new Mat();
            Cv2.Merge(new[] { b, g, r }, img);

            var entry = Save(root, img, "general/general-1024x768.png", "general",
                "通用彩色图（渐变+圆+矩形+线），用于取图/存图/显示/脚本类模块",
                new[] { "Plugin.GrabImage", "Plugin.SaveImage", "Plugin.ShowImage", "Plugin.ImageScript", "Plugin.DiplayData" });
            entry.Fact("width", w);
            entry.Fact("height", h);
            entry.Fact("channels", 3);
            manifest.Images.Add(entry);
        }
        #endregion

        #region 工具
        private static AtlasEntry Save(string root, Mat img, string relPath, string kind, string purpose, string[] usedBy)
        {
            var full = Path.Combine(root, relPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            Cv2.ImWrite(full, img);

            return new AtlasEntry
            {
                File = relPath,
                Kind = kind,
                Width = img.Width,
                Height = img.Height,
                Channels = img.Channels(),
                Purpose = purpose,
                UsedBy = new List<string>(usedBy),
            };
        }
        #endregion
    }
}
