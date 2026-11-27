// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
//
// 形状匹配（shape-based matching）实现说明
// ---------------------------------------------------------------------------
// 1) 模板侧：从灰度图提取强梯度点，记录每个点相对“模型原点”的坐标与梯度方向单位向量。
//    模型原点按 原版 语义取模板 domain 的重心（未 reduce_domain 时即图像中心）。
// 2) 搜索侧：计算 Sobel 梯度，得到单位方向场与幅值场；幅值场按 numLevels 建金字塔。
// 3) 粗定位：在金字塔粗层用“边缘点渲染模板”对幅值图做归一化相关，枚举角度/尺度，
//    取局部极大作为候选（只用于生成候选，不用 minScore 过滤）。
// 4) 精定位：以“模型点方向与图像梯度方向一致性均值”为目标函数做连续优化（坐标下降），
//    得到亚像素位置与连续角度/尺度 —— 这就是 原版 的评分口径（匹配边缘点比例）。
// 5) angleStep / scaleStep / numLevels / greediness / subPixel 均实际参与计算。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Drawing;

using OpenCvSharp;
using Point = OpenCvSharp.Point;
using Size = OpenCvSharp.Size;

namespace OpenCvDotNet
{
    [Serializable]
    public class CvShapeModel : CvHandle, ISerializable
    {
        #region 内部数据

        internal sealed class TemplateData
        {
            internal double[] Rows;       // 相对模型原点的行坐标
            internal double[] Cols;       // 相对模型原点的列坐标
            internal double[] DirRows;    // 归一化梯度方向（行分量）
            internal double[] DirCols;    // 归一化梯度方向（列分量）

            internal double AngleStart = -Math.PI;
            internal double AngleExtent = 2 * Math.PI;
            internal double AngleStep = -1;      // <=0 表示 auto
            internal double ScaleMin = 1.0;
            internal double ScaleMax = 1.0;
            internal double ScaleStep = -1;      // <=0 表示 auto
            internal int MinContrast = 5;
            internal int NumLevels = 0;          // 0 表示 auto
            internal bool UsePolarity = true;
            internal double Radius;              // 点集到原点的最大距离

            internal TemplateData Clone()
            {
                TemplateData t = new TemplateData();
                t.Rows = Rows != null ? (double[])Rows.Clone() : new double[0];
                t.Cols = Cols != null ? (double[])Cols.Clone() : new double[0];
                t.DirRows = DirRows != null ? (double[])DirRows.Clone() : null;
                t.DirCols = DirCols != null ? (double[])DirCols.Clone() : null;
                t.AngleStart = AngleStart; t.AngleExtent = AngleExtent; t.AngleStep = AngleStep;
                t.ScaleMin = ScaleMin; t.ScaleMax = ScaleMax; t.ScaleStep = ScaleStep;
                t.MinContrast = MinContrast; t.NumLevels = NumLevels;
                t.UsePolarity = UsePolarity; t.Radius = Radius;
                return t;
            }
        }

        private TemplateData data;

        private void MarkInitialized()
        {
            if (this.Handle == IntPtr.Zero) this.Handle = CvCompatUtil.NewHandle();
        }

        private TemplateData Data
        {
            get
            {
                if (data == null)
                {
                    data = new TemplateData();
                    data.Rows = new double[0];
                    data.Cols = new double[0];
                    data.AngleStart = -Math.PI;
                    data.AngleExtent = 2 * Math.PI;
                }
                return data;
            }
        }

        #endregion

        #region 构造

        public CvShapeModel() { }

        public CvShapeModel(IntPtr handle)
        {
            this.Handle = handle == IntPtr.Zero ? CvCompatUtil.NewHandle() : handle;
        }

        public CvShapeModel(CvHandle handle)
        {
            this.Handle = handle != null && handle.Handle != IntPtr.Zero ? handle.Handle : CvCompatUtil.NewHandle();
        }

        public CvShapeModel(string fileName)
        {
            if (!string.IsNullOrEmpty(fileName) && File.Exists(fileName))
            {
                try
                {
                    using (FileStream fs = new FileStream(fileName, FileMode.Open, FileAccess.Read))
                    {
                        CvShapeModel loaded = Deserialize(fs);
                        data = loaded.data;
                        this.Handle = loaded.Handle != IntPtr.Zero ? loaded.Handle : CvCompatUtil.NewHandle();
                    }
                }
                catch { MarkInitialized(); }
            }
            else MarkInitialized();
        }

        public CvShapeModel(CvXLDCont contours, CvTuple numLevels, double angleStart, double angleExtent,
            CvTuple angleStep, double scaleRMin, double scaleRMax, CvTuple scaleRStep,
            double scaleCMin, double scaleCMax, CvTuple scaleCStep, CvTuple optimization,
            string metric, int minContrast)
        {
            CreateFromContours(contours, numLevels, angleStart, angleExtent, angleStep,
                scaleRMin, scaleRMax, scaleRStep, metric, minContrast);
        }

        public CvShapeModel(CvXLDCont contours, int numLevels, double angleStart, double angleExtent,
            double angleStep, double scaleRMin, double scaleRMax, double scaleRStep,
            double scaleCMin, double scaleCMax, double scaleCStep, string optimization,
            string metric, int minContrast)
        {
            CreateFromContours(contours, new CvTuple(numLevels), angleStart, angleExtent, new CvTuple(angleStep),
                scaleRMin, scaleRMax, new CvTuple(scaleRStep), metric, minContrast);
        }

        public CvShapeModel(CvXLDCont contours, CvTuple numLevels, double angleStart, double angleExtent,
            CvTuple angleStep, double scaleMin, double scaleMax, CvTuple scaleStep,
            CvTuple optimization, string metric, int minContrast)
        {
            CreateFromContours(contours, numLevels, angleStart, angleExtent, angleStep,
                scaleMin, scaleMax, scaleStep, metric, minContrast);
        }

        public CvShapeModel(CvXLDCont contours, int numLevels, double angleStart, double angleExtent,
            double angleStep, double scaleMin, double scaleMax, double scaleStep,
            string optimization, string metric, int minContrast)
        {
            CreateFromContours(contours, new CvTuple(numLevels), angleStart, angleExtent, new CvTuple(angleStep),
                scaleMin, scaleMax, new CvTuple(scaleStep), metric, minContrast);
        }

        public CvShapeModel(CvXLDCont contours, CvTuple numLevels, double angleStart, double angleExtent,
            CvTuple angleStep, CvTuple optimization, string metric, int minContrast)
        {
            CreateFromContours(contours, numLevels, angleStart, angleExtent, angleStep,
                1, 1, null, metric, minContrast);
        }

        public CvShapeModel(CvXLDCont contours, int numLevels, double angleStart, double angleExtent,
            double angleStep, string optimization, string metric, int minContrast)
        {
            CreateFromContours(contours, new CvTuple(numLevels), angleStart, angleExtent, new CvTuple(angleStep),
                1, 1, null, metric, minContrast);
        }

        public CvShapeModel(CvImage template, CvTuple numLevels, double angleStart, double angleExtent,
            CvTuple angleStep, double scaleRMin, double scaleRMax, CvTuple scaleRStep,
            double scaleCMin, double scaleCMax, CvTuple scaleCStep, CvTuple optimization,
            string metric, CvTuple contrast, CvTuple minContrast)
        {
            CreateFromImage(template, numLevels, angleStart, angleExtent, angleStep,
                scaleRMin, scaleRMax, scaleRStep, metric, CvCompatUtil.ToInt(minContrast, 5));
        }

        public CvShapeModel(CvImage template, int numLevels, double angleStart, double angleExtent,
            double angleStep, double scaleRMin, double scaleRMax, double scaleRStep,
            double scaleCMin, double scaleCMax, double scaleCStep, string optimization,
            string metric, int contrast, int minContrast)
        {
            CreateFromImage(template, new CvTuple(numLevels), angleStart, angleExtent, new CvTuple(angleStep),
                scaleRMin, scaleRMax, new CvTuple(scaleRStep), metric, minContrast);
        }

        public CvShapeModel(CvImage template, CvTuple numLevels, double angleStart, double angleExtent,
            CvTuple angleStep, double scaleMin, double scaleMax, CvTuple scaleStep,
            CvTuple optimization, string metric, CvTuple contrast, CvTuple minContrast)
        {
            CreateFromImage(template, numLevels, angleStart, angleExtent, angleStep,
                scaleMin, scaleMax, scaleStep, metric, CvCompatUtil.ToInt(minContrast, 5));
        }

        public CvShapeModel(CvImage template, int numLevels, double angleStart, double angleExtent,
            double angleStep, double scaleMin, double scaleMax, double scaleStep,
            string optimization, string metric, int contrast, int minContrast)
        {
            CreateFromImage(template, new CvTuple(numLevels), angleStart, angleExtent, new CvTuple(angleStep),
                scaleMin, scaleMax, new CvTuple(scaleStep), metric, minContrast);
        }

        public CvShapeModel(CvImage template, CvTuple numLevels, double angleStart, double angleExtent,
            CvTuple angleStep, CvTuple optimization, string metric, CvTuple contrast, CvTuple minContrast)
        {
            CreateFromImage(template, numLevels, angleStart, angleExtent, angleStep,
                1, 1, null, metric, CvCompatUtil.ToInt(minContrast, 5));
        }

        public CvShapeModel(CvImage template, int numLevels, double angleStart, double angleExtent,
            double angleStep, string optimization, string metric, int contrast, int minContrast)
        {
            CreateFromImage(template, new CvTuple(numLevels), angleStart, angleExtent, new CvTuple(angleStep),
                1, 1, null, metric, minContrast);
        }

        public CvShapeModel(SerializationInfo info, StreamingContext context)
        {
            if (info != null)
            {
                try
                {
                    byte[] bytes = CvSer.GetAny(info, "shape");
                    if (bytes != null)
                        using (MemoryStream ms = new MemoryStream(bytes)) data = ReadData(ms);
                }
                catch { }
            }
            MarkInitialized();
        }

        #endregion

        #region 创建

        private static double ParseStep(CvTuple tuple, double fallback)
        {
            // "auto" / 非法值一律回落到 fallback（<=0 表示自动）
            if (tuple == null) return fallback;
            try
            {
                if (tuple.Length == 0) return fallback;
                string s = null;
                try { s = tuple.S; } catch { }
                if (!string.IsNullOrEmpty(s))
                {
                    s = s.Trim().Trim('\'');
                    if (s.Length == 0 || s.Equals("auto", StringComparison.OrdinalIgnoreCase)) return fallback;
                    double parsed;
                    if (double.TryParse(s, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out parsed)) return parsed;
                    return fallback;
                }
                double v = tuple.D;
                return v;
            }
            catch { return fallback; }
        }

        private void CreateFromImage(CvImage template, CvTuple numLevels, double angleStart, double angleExtent,
            CvTuple angleStep, double scaleMin, double scaleMax, CvTuple scaleStep, string metric, int minContrast)
        {
            List<double> rr = new List<double>();
            List<double> cc = new List<double>();
            List<double> dr = new List<double>();
            List<double> dc = new List<double>();
            double originRow = 0, originCol = 0;
            double radius = 0;
            int imgW = 0, imgH = 0;

            Mat gray = CvCompatUtil.ToGray8(template);
            if (gray != null && !gray.Empty())
            {
                imgW = gray.Cols; imgH = gray.Rows;
                try
                {
                    // 原版 的模型原点是模板 domain 的重心；没有 domain 掩码时即图像中心。
                    originRow = (imgH - 1) / 2.0;
                    originCol = (imgW - 1) / 2.0;
                    Mat dom = template != null ? template._domainMask : null;
                    if (dom != null && !dom.Empty() && dom.Rows == imgH && dom.Cols == imgW)
                    {
                        using (Mat nz = new Mat())
                        {
                            Cv2.FindNonZero(dom, nz);
                            if (nz != null && !nz.Empty())
                            {
                                Scalar mean = Cv2.Mean(nz);
                                originCol = mean.Val0;
                                originRow = mean.Val1;
                            }
                        }
                    }

                    Mat gx = new Mat(), gy = new Mat();
                    // Scharr 核在插值软边缘上的峰值对称性优于 3x3 Sobel（亚像素定位更稳）
                    Cv2.Scharr(gray, gx, MatType.CV_32F, 1, 0);
                    Cv2.Scharr(gray, gy, MatType.CV_32F, 0, 1);
                    float[] ax = ReadFloats(gx);
                    float[] ay = ReadFloats(gy);
                    byte[] domData = null;
                    if (dom != null && !dom.Empty() && dom.Rows == imgH && dom.Cols == imgW)
                        domData = CvImageOps.Read(dom, 1);

                    // 3x3 Sobel 对阶跃的响应约为 4*Δg，minContrast 对应最小灰度差。
                    double th = Math.Max(1.0, 16.0 * Math.Max(1, minContrast));
                    for (int y = 0; y < imgH; y++)
                    {
                        int rowOff = y * imgW;
                        for (int x = 0; x < imgW; x++)
                        {
                            if (domData != null && domData[rowOff + x] == 0) continue;
                            float sx = ax[rowOff + x], sy = ay[rowOff + x];
                            double mag = Math.Sqrt(sx * sx + sy * sy);
                            if (mag < th) continue;
                            rr.Add(y - originRow);
                            cc.Add(x - originCol);
                            dr.Add(sy / mag);
                            dc.Add(sx / mag);
                        }
                    }
                    gx.Dispose(); gy.Dispose();
                }
                catch { }
                finally { gray.Dispose(); }
            }

            for (int i = 0; i < rr.Count; i++)
            {
                double d = Math.Sqrt(rr[i] * rr[i] + cc[i] * cc[i]);
                if (d > radius) radius = d;
            }

            SetPoints(rr, cc, dr, dc, radius, angleStart, angleExtent,
                ParseStep(angleStep, -1), scaleMin, scaleMax, ParseStep(scaleStep, -1),
                numLevels, metric, minContrast, imgW, imgH);
        }

        private void CreateFromContours(CvXLDCont contours, CvTuple numLevels, double angleStart, double angleExtent,
            CvTuple angleStep, double scaleMin, double scaleMax, CvTuple scaleStep, string metric, int minContrast)
        {
            List<double> rr = new List<double>();
            List<double> cc = new List<double>();
            List<double> dr = new List<double>();
            List<double> dc = new List<double>();

            if (contours != null && contours._contours != null)
            {
                // 逐段处理以保留轮廓走向：梯度方向 = 切线法线（edges_sub_pix 的常规约定）。
                foreach (List<Point2d> seg in contours._contours)
                {
                    if (seg == null || seg.Count == 0) continue;
                    for (int i = 0; i < seg.Count; i++)
                    {
                        Point2d p = seg[i];
                        Point2d a = seg[i > 0 ? i - 1 : 0];
                        Point2d b = seg[i + 1 < seg.Count ? i + 1 : seg.Count - 1];
                        double tx = b.X - a.X, ty = b.Y - a.Y;
                        double tl = Math.Sqrt(tx * tx + ty * ty);
                        rr.Add(p.Y);
                        cc.Add(p.X);
                        if (tl > 1e-9) { dr.Add(-tx / tl); dc.Add(ty / tl); }
                        else { dr.Add(0); dc.Add(0); }
                    }
                }
            }

            // XLD 的模型原点 = 轮廓点重心
            double originRow = 0, originCol = 0;
            if (rr.Count > 0)
            {
                for (int i = 0; i < rr.Count; i++) { originRow += rr[i]; originCol += cc[i]; }
                originRow /= rr.Count; originCol /= cc.Count;
            }
            double radius = 0;
            for (int i = 0; i < rr.Count; i++)
            {
                rr[i] -= originRow; cc[i] -= originCol;
                double d = Math.Sqrt(rr[i] * rr[i] + cc[i] * cc[i]);
                if (d > radius) radius = d;
            }

            SetPoints(rr, cc, dr, dc, radius, angleStart, angleExtent,
                ParseStep(angleStep, -1), scaleMin, scaleMax, ParseStep(scaleStep, -1),
                numLevels, metric, minContrast, 0, 0);
        }

        private void SetPoints(List<double> rr, List<double> cc, List<double> dr, List<double> dc,
            double radius, double angleStart, double angleExtent, double angleStep,
            double scaleMin, double scaleMax, double scaleStep, CvTuple numLevels,
            string metric, int minContrast, int imgW, int imgH)
        {
            TemplateData t = new TemplateData();
            t.AngleStart = angleStart;
            t.AngleExtent = Math.Abs(angleExtent);
            t.AngleStep = angleStep;
            t.ScaleMin = scaleMin > 0 ? scaleMin : 1.0;
            t.ScaleMax = scaleMax > 0 ? scaleMax : 1.0;
            if (t.ScaleMax < t.ScaleMin) { double tmp = t.ScaleMin; t.ScaleMin = t.ScaleMax; t.ScaleMax = tmp; }
            t.ScaleStep = scaleStep;
            t.MinContrast = minContrast;
            t.Radius = radius;
            t.UsePolarity = !IsIgnorePolarity(metric);

            // 点数上限：原版 的 optimization 本质就是限制模型点数（网格法，保持空间分布）。
            int maxPoints = 400;
            int n = rr.Count;
            if (n > maxPoints && t.Radius > 1)
            {
                double grid = Math.Max(1.0, Math.Ceiling(2 * t.Radius / Math.Sqrt(maxPoints)));
                Dictionary<long, int> best = new Dictionary<long, int>();
                for (int i = 0; i < n; i++)
                {
                    long gy = (long)Math.Floor((rr[i] + t.Radius) / grid);
                    long gx = (long)Math.Floor((cc[i] + t.Radius) / grid);
                    long key = gy * 1000003L + gx;
                    if (!best.ContainsKey(key)) best[key] = i;
                }
                List<double> r2 = new List<double>(), c2 = new List<double>();
                List<double> dr2 = new List<double>(), dc2 = new List<double>();
                foreach (KeyValuePair<long, int> kv in best)
                {
                    int i = kv.Value;
                    r2.Add(rr[i]); c2.Add(cc[i]);
                    dr2.Add(dr[i]); dc2.Add(dc[i]);
                }
                rr = r2; cc = c2; dr = dr2; dc = dc2;
            }

            // 退化点（切线长度为 0，edges_sub_pix 在段首尾/重复点处会产生）只能丢掉它自己。
            // 原实现在发现任意一个退化点时把“整张模板的方向场”置 null，
            // ScoreAt 随即按 dr=dc=0 计算，形态点得分恒为 0 —— 模板永远匹配不上
            // （现场表现：同一张图自匹配得分 0，换一张凑巧没有退化点的图又正常）。
            int keep = 0;
            for (int i = 0; i < dr.Count && i < rr.Count; i++)
            {
                if (Math.Abs(dr[i]) < 1e-12 && Math.Abs(dc[i]) < 1e-12) continue;
                rr[keep] = rr[i]; cc[keep] = cc[i]; dr[keep] = dr[i]; dc[keep] = dc[i];
                keep++;
            }
            if (keep > 0 && keep != dr.Count)
            {
                rr.RemoveRange(keep, rr.Count - keep);
                cc.RemoveRange(keep, cc.Count - keep);
                dr.RemoveRange(keep, dr.Count - keep);
                dc.RemoveRange(keep, dc.Count - keep);
            }

            t.Rows = rr.ToArray();
            t.Cols = cc.ToArray();
            t.DirRows = dr.Count > 0 ? dr.ToArray() : null;
            t.DirCols = dc.Count > 0 ? dc.ToArray() : null;

            // 金字塔层数：0/auto 按模板尺寸推，上限 4
            int levels = CvCompatUtil.ToInt(numLevels, 0);
            if (levels <= 0)
            {
                double span = Math.Max(2 * t.Radius, Math.Max(imgW, imgH));
                levels = 0;
                while (levels < 3 && span / (1 << (levels + 1)) >= 16) levels++;
            }
            t.NumLevels = Math.Max(0, Math.Min(4, levels));

            data = t;
            MarkInitialized();
        }

        private static bool IsIgnorePolarity(string metric)
        {
            if (string.IsNullOrEmpty(metric)) return false;
            string m = metric.ToLowerInvariant();
            return m.Contains("ignore");
        }

        public void CreateScaledShapeModel(CvImage template, CvTuple numLevels, double angleStart,
            double angleExtent, CvTuple angleStep, double scaleMin, double scaleMax, CvTuple scaleStep,
            CvTuple optimization, string metric, CvTuple contrast, CvTuple minContrast)
        {
            CreateFromImage(template, numLevels, angleStart, angleExtent, angleStep,
                scaleMin, scaleMax, scaleStep, metric, CvCompatUtil.ToInt(minContrast, 5));
        }

        public void CreateScaledShapeModel(CvImage template, int numLevels, double angleStart,
            double angleExtent, double angleStep, double scaleMin, double scaleMax, double scaleStep,
            string optimization, string metric, int contrast, int minContrast)
        {
            CreateFromImage(template, new CvTuple(numLevels), angleStart, angleExtent, new CvTuple(angleStep),
                scaleMin, scaleMax, new CvTuple(scaleStep), metric, minContrast);
        }

        public void CreateScaledShapeModelXld(CvXLDCont contours, CvTuple numLevels, double angleStart,
            double angleExtent, CvTuple angleStep, double scaleMin, double scaleMax, CvTuple scaleStep,
            CvTuple optimization, string metric, int minContrast)
        {
            CreateFromContours(contours, numLevels, angleStart, angleExtent, angleStep,
                scaleMin, scaleMax, scaleStep, metric, minContrast);
        }

        public void CreateScaledShapeModelXld(CvXLDCont contours, int numLevels, double angleStart,
            double angleExtent, double angleStep, double scaleMin, double scaleMax, double scaleStep,
            string optimization, string metric, int minContrast)
        {
            CreateFromContours(contours, new CvTuple(numLevels), angleStart, angleExtent, new CvTuple(angleStep),
                scaleMin, scaleMax, new CvTuple(scaleStep), metric, minContrast);
        }

        public void CreateShapeModel(CvImage template, CvTuple numLevels, double angleStart,
            double angleExtent, CvTuple angleStep, CvTuple optimization, string metric,
            CvTuple contrast, CvTuple minContrast)
        {
            CreateFromImage(template, numLevels, angleStart, angleExtent, angleStep,
                1, 1, null, metric, CvCompatUtil.ToInt(minContrast, 5));
        }

        public void CreateShapeModel(CvImage template, int numLevels, double angleStart,
            double angleExtent, double angleStep, string optimization, string metric,
            int contrast, int minContrast)
        {
            CreateFromImage(template, new CvTuple(numLevels), angleStart, angleExtent, new CvTuple(angleStep),
                1, 1, null, metric, minContrast);
        }

        #endregion

        #region 搜索场

        private sealed class SearchField
        {
            internal int Width, Height;
            internal float[] DirRow;    // gy/|g|
            internal float[] DirCol;    // gx/|g|
            internal Mat Magnitude;     // 归一化后的幅值图（8U，含金字塔顶）
            internal List<Mat> Pyramid; // [0]=原尺寸, [i]=1/2^i
        }

        private static float[] ReadFloats(Mat m)
        {
            if (m == null || m.Empty()) return new float[0];
            Mat c = m.IsContinuous() ? m : m.Clone();
            try
            {
                float[] buf = new float[c.Rows * c.Cols];
                Marshal.Copy(c.Data, buf, 0, buf.Length);
                return buf;
            }
            finally { if (!ReferenceEquals(c, m)) c.Dispose(); }
        }

        private static SearchField BuildField(CvImage image, int numLevels, int minContrast)
        {
            Mat gray = CvCompatUtil.ToGray8(image);
            if (gray == null || gray.Empty()) return null;

            SearchField f = new SearchField();
            f.Width = gray.Cols;
            f.Height = gray.Rows;

            Mat gx = new Mat(), gy = new Mat(), mag = new Mat();
            Cv2.Scharr(gray, gx, MatType.CV_32F, 1, 0);
            Cv2.Scharr(gray, gy, MatType.CV_32F, 0, 1);
            Cv2.Magnitude(gx, gy, mag);

            // 单位方向场：dirX = gx/|g|, dirY = gy/|g|
            using (Mat eps = new Mat())
            {
                Cv2.Add(mag, new Scalar(1e-6), eps);
                using (Mat dx = new Mat())
                using (Mat dy = new Mat())
                {
                    Cv2.Divide(gx, eps, dx);
                    Cv2.Divide(gy, eps, dy);
                    f.DirCol = ReadFloats(dx);
                    f.DirRow = ReadFloats(dy);
                }
            }

            // 边缘二值化 → 距离变换 → 线性衰减场。
            // 直接用二值边缘做相关对半像素错位零容忍（场景图常经插值，边缘本身会偏 0.5~1 像素），
            // 距离场让“偏离 1 像素”仍有部分得分，这才是 原版 的容差匹配语义。
            double th = 16.0 * Math.Max(1, minContrast);
            Mat mag8 = new Mat();
            Cv2.Compare(mag, new Scalar(th), mag8, CmpType.GT);
            using (Mat inv = new Mat())
            using (Mat dist = new Mat())
            {
                Cv2.BitwiseNot(mag8, inv);
                Cv2.DistanceTransform(inv, dist, DistanceTypes.L2, DistanceTransformMasks.Mask5);
                // v = 255 * (1 - d/tol)，超出容差自然饱和到 0
                const double tol = 2.5;
                dist.ConvertTo(mag8, MatType.CV_8UC1, -255.0 / tol, 255.0);
            }

            f.Pyramid = new List<Mat>();
            f.Pyramid.Add(mag8);
            int levels = Math.Max(0, Math.Min(4, numLevels));
            for (int i = 1; i <= levels; i++)
            {
                Mat prev = f.Pyramid[i - 1];
                if (prev.Cols / 2 < 16 || prev.Rows / 2 < 16) break;
                Mat next = new Mat();
                Cv2.PyrDown(prev, next);
                f.Pyramid.Add(next);
            }
            f.Magnitude = f.Pyramid[0];

            gray.Dispose(); gx.Dispose(); gy.Dispose(); mag.Dispose();
            return f;
        }

        private static void DisposeField(SearchField f)
        {
            if (f == null || f.Pyramid == null) return;
            for (int i = 0; i < f.Pyramid.Count; i++)
                if (f.Pyramid[i] != null) f.Pyramid[i].Dispose();
            f.Pyramid.Clear();
        }

        private static double SampleBilinear(float[] f, int w, int h, double row, double col)
        {
            if (f == null || w <= 0 || h <= 0) return 0;
            if (row < 0 || col < 0 || row > h - 1 || col > w - 1) return 0;
            int r0 = (int)row, c0 = (int)col;
            int r1 = r0 + 1 < h ? r0 + 1 : r0;
            int c1 = c0 + 1 < w ? c0 + 1 : c0;
            double fr = row - r0, fc = col - c0;
            double v00 = f[r0 * w + c0], v01 = f[r0 * w + c1];
            double v10 = f[r1 * w + c0], v11 = f[r1 * w + c1];
            return v00 * (1 - fr) * (1 - fc) + v01 * (1 - fr) * fc
                 + v10 * fr * (1 - fc) + v11 * fr * fc;
        }

        /// <summary>
        /// 原版 评分口径：模型点（旋转缩放后）处图像梯度方向与模型梯度方向一致性的均值。
        /// 无边缘处方向为 0，自然贡献 0 分；因此分数就是“匹配上的边缘点比例”。
        /// </summary>
        private double ScoreAt(double row, double col, double angle, double scale, SearchField f,
            double[] mr, double[] mc, double[] mdr, double[] mdc)
        {
            int n = mr.Length;
            if (n == 0 || f == null) return 0;
            double ca = Math.Cos(angle), sa = Math.Sin(angle);
            double sum = 0;
            for (int i = 0; i < n; i++)
            {
                // 原版 旋转约定（x=列、y=行，与 hom_mat2d_rotate / affine_trans_point_2d 一致）：
                //   col' = col*cos - row*sin
                //   row' = col*sin + row*cos
                // 用 r*ca - c*sa / r*sa + c*ca 是它的转置（反向旋转），会让 find_shape_model 返回的
                // Angle 符号翻转；生产里拿这个角去 vector_angle_to_rigid 跟随 ROI 就会转到反方向。
                double rr = row + (mr[i] * ca + mc[i] * sa) * scale;
                double cc = col + (-mr[i] * sa + mc[i] * ca) * scale;
                double ex = SampleBilinear(f.DirCol, f.Width, f.Height, rr, cc);
                double ey = SampleBilinear(f.DirRow, f.Width, f.Height, rr, cc);
                double dr, dc;
                if (mdr != null)
                {
                    dr = mdr[i] * ca + mdc[i] * sa;
                    dc = -mdr[i] * sa + mdc[i] * ca;
                }
                else { dr = 0; dc = 0; }
                // dr/dc 是模型方向的 (row, col) 分量，ey/ex 是图像方向的 (row, col) 分量
                double dot = dr * ey + dc * ex;
                sum += data.UsePolarity ? (dot > 0 ? dot : 0) : Math.Abs(dot);
            }
            return sum / n;
        }

        #endregion

        #region 粗定位

        private sealed class Match
        {
            internal double Row, Col, Angle, Scale, Score;
        }

        /// <summary>按角度/尺度渲染二值边缘点模板（模糊后与幅值图形态一致）。</summary>
        private static Mat RenderPatch(double[] mr, double[] mc, double angle, double scale,
            int size, double anchor)
        {
            byte[] buf = new byte[size * size];
            double ca = Math.Cos(angle), sa = Math.Sin(angle);
            for (int i = 0; i < mr.Length; i++)
            {
                // 原版 旋转约定（同 ScoreAt / hom_mat2d_rotate）：row' = r*cos + c*sin, col' = -r*sin + c*cos
                double rowRot = mr[i] * ca + mc[i] * sa;
                double colRot = -mr[i] * sa + mc[i] * ca;
                double x = anchor + colRot * scale;
                double y = anchor + rowRot * scale;
                int px = (int)Math.Round(x), py = (int)Math.Round(y);
                if (px < 0 || px >= size || py < 0 || py >= size) continue;
                buf[py * size + px] = 255;
            }
            Mat p = new Mat(size, size, MatType.CV_8UC1);
            Marshal.Copy(buf, 0, p.Data, buf.Length);
            return p;
        }

        private static int[] BuildSteps(double start, double extent, double step, double autoStep, int maxCount)
        {
            // 返回角度/尺度枚举值（索引 -> 值由调用方计算，这里返回个数）
            int n;
            if (extent <= 1e-9 || step <= 0) n = 1;
            else n = (int)Math.Floor(extent / step + 1e-9) + 1;
            if (n > maxCount) n = maxCount;
            if (n < 1) n = 1;
            return new int[] { n };
        }

        private List<Match> CoarseSearch(SearchField f, TemplateData t, double angleStart, double angleExtent,
            double scaleMin, double scaleMax, int level, int angleCount, int scaleCount,
            int candidatesPerPatch, double minScoreFloor)
        {
            List<Match> matches = new List<Match>();
            if (f == null || t.Rows == null || t.Rows.Length == 0) return matches;
            if (level >= f.Pyramid.Count) level = f.Pyramid.Count - 1;
            Mat target = f.Pyramid[level];
            if (target == null || target.Empty()) return matches;

            double down = 1 << level;
            int size = (int)Math.Ceiling(2 * t.Radius * Math.Max(t.ScaleMax, scaleMax) / down) + 12;
            if (size < 9) size = 9;
            if (size > target.Cols || size > target.Rows) return matches;
            if (((size & 1) == 0)) size++;
            double anchor = (size - 1) / 2.0;

            // 模板点按层下采样（粗层点数太多既慢又无增益）
            List<double> rr = new List<double>(), cc = new List<double>();
            int stride = Math.Max(1, t.Rows.Length / 200);
            for (int i = 0; i < t.Rows.Length; i += stride)
            {
                rr.Add(t.Rows[i] / down);
                cc.Add(t.Cols[i] / down);
            }
            double[] pr = rr.ToArray(), pc = cc.ToArray();

            using (Mat dilated = new Mat())
            using (Mat eq = new Mat())
            using (Mat thrMask = new Mat())
            using (Mat kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(5, 5)))
            {
                for (int ai = 0; ai < angleCount; ai++)
                {
                    double angle = angleCount <= 1 ? angleStart
                        : angleStart + angleExtent * ai / (angleCount - 1);
                    for (int si = 0; si < scaleCount; si++)
                    {
                        double scale = scaleCount <= 1 ? scaleMin
                            : scaleMin + (scaleMax - scaleMin) * si / (scaleCount - 1);
                        using (Mat patch = RenderPatch(pr, pc, angle, scale / down, size, anchor))
                        using (Mat result = new Mat())
                        {
                            if (patch.Rows > target.Rows || patch.Cols > target.Cols) continue;
                            // 先用 CCORR 求 Σ(p·t)，再按 patch 总能量归一化：
                            //   结果 = 模型点处图像边缘强度的加权均值 / 255
                            //   即“模型点被边缘支持的比例”，与 原版 的 score 语义一致，
                            //   且不会因为图中还有别的边缘而扣分（CCORR_NORMED 会）。
                            double psum = Cv2.Sum(patch).Val0;
                            if (psum <= 1e-6) continue;
                            Cv2.MatchTemplate(target, patch, result, TemplateMatchModes.CCorr);
                            // normK 把 CCORR 换算成“模型点处的平均边缘接近度”（0..1）
                            double normK = 1.0 / (psum * 255.0);

                            // 取局部极大，允许同一模板出现多个目标
                            Cv2.Dilate(result, dilated, kernel);
                            Cv2.Compare(result, dilated, eq, CmpType.EQ);
                            Cv2.Compare(result, new Scalar(Math.Max(minScoreFloor, 0.0) / normK), thrMask, CmpType.GT);
                            using (Mat peaks = new Mat())
                            {
                                Cv2.BitwiseAnd(eq, thrMask, peaks);
                                using (Mat nz = new Mat())
                                {
                                    Cv2.FindNonZero(peaks, nz);
                                    int total = nz != null && !nz.Empty() ? nz.Rows : 0;
                                    for (int k = 0; k < total && k < candidatesPerPatch; k++)
                                    {
                                        int x = (int)nz.At<Point>(k).X;
                                        int y = (int)nz.At<Point>(k).Y;
                                        double sc = result.At<float>(y, x);
                                        Match m = new Match();
                                        m.Row = (y + anchor) * down;
                                        m.Col = (x + anchor) * down;
                                        m.Angle = angle;
                                        m.Scale = scale;
                                        m.Score = sc * normK;
                                        matches.Add(m);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            return matches;
        }

        #endregion

        #region 精定位

        private void RefinePose(Match m, SearchField f, double[] mr, double[] mc,
            double[] mdr, double[] mdc, double startStep, int iterations)
        {
            double best = ScoreAt(m.Row, m.Col, m.Angle, m.Scale, f, mr, mc, mdr, mdc);
            double sr = startStep, sc = startStep;
            double sa = 0.05, ss = 0.01;

            for (int it = 0; it < iterations; it++)
            {
                bool moved = true;
                int guard = 0;
                while (moved && guard++ < 64)
                {
                    moved = false;
                    double v;

                    v = ScoreAt(m.Row + sr, m.Col, m.Angle, m.Scale, f, mr, mc, mdr, mdc);
                    if (v > best + 1e-9) { best = v; m.Row += sr; moved = true; }
                    else
                    {
                        v = ScoreAt(m.Row - sr, m.Col, m.Angle, m.Scale, f, mr, mc, mdr, mdc);
                        if (v > best + 1e-9) { best = v; m.Row -= sr; moved = true; }
                    }

                    v = ScoreAt(m.Row, m.Col + sc, m.Angle, m.Scale, f, mr, mc, mdr, mdc);
                    if (v > best + 1e-9) { best = v; m.Col += sc; moved = true; }
                    else
                    {
                        v = ScoreAt(m.Row, m.Col - sc, m.Angle, m.Scale, f, mr, mc, mdr, mdc);
                        if (v > best + 1e-9) { best = v; m.Col -= sc; moved = true; }
                    }

                    v = ScoreAt(m.Row, m.Col, m.Angle + sa, m.Scale, f, mr, mc, mdr, mdc);
                    if (v > best + 1e-9) { best = v; m.Angle += sa; moved = true; }
                    else
                    {
                        v = ScoreAt(m.Row, m.Col, m.Angle - sa, m.Scale, f, mr, mc, mdr, mdc);
                        if (v > best + 1e-9) { best = v; m.Angle -= sa; moved = true; }
                    }

                    v = ScoreAt(m.Row, m.Col, m.Angle, m.Scale + ss, f, mr, mc, mdr, mdc);
                    if (v > best + 1e-9) { best = v; m.Scale += ss; moved = true; }
                    else
                    {
                        v = ScoreAt(m.Row, m.Col, m.Angle, m.Scale - ss, f, mr, mc, mdr, mdc);
                        if (v > best + 1e-9) { best = v; m.Scale -= ss; moved = true; }
                    }
                }
                sr *= 0.5; sc *= 0.5; sa *= 0.5; ss *= 0.5;
            }
            m.Score = best;
        }

        private List<Match> FindMatches(CvImage image, double angleStart, double angleExtent,
            double scaleMin, double scaleMax, double minScore, int numMatches, double maxOverlap,
            string subPixel, int numLevels, double greediness)
        {
            List<Match> result = new List<Match>();
            TemplateData t = Data;
            if (image == null || t.Rows == null || t.Rows.Length == 0) return result;

            if (scaleMax < scaleMin) { double tmp = scaleMin; scaleMin = scaleMax; scaleMax = tmp; }
            if (scaleMin <= 0) scaleMin = 1;

            // 金字塔层数：调用方传 0 视为“仅原尺寸”，负数视为 auto（沿用创建时的设定）
            int levels = numLevels < 0 ? t.NumLevels : Math.Min(numLevels, t.NumLevels);
            SearchField f = BuildField(image, levels, t.MinContrast);
            if (f == null) return result;
            try
            {
                int level = Math.Max(0, Math.Min(f.Pyramid.Count - 1, levels));
                double down = 1 << level;

                // 角度步长：auto 取“最外点移动 1 像素”，并受枚举上限保护
                double autoAngle = t.Radius > 1 ? Math.Atan(1.0 / t.Radius) : (Math.PI / 90.0);
                double aStep = t.AngleStep > 0 ? t.AngleStep : autoAngle;
                if (aStep < 1e-4) aStep = 1e-4;
                int maxAngleCount = level > 0 ? 90 : 360;
                if (angleExtent > 1e-9)
                {
                    int n = (int)Math.Floor(angleExtent / aStep + 1e-9) + 1;
                    if (n > maxAngleCount) n = maxAngleCount;
                    aStep = n > 1 ? angleExtent / (n - 1) : angleExtent;
                }

                double autoScale = 0.02;
                double sStep = t.ScaleStep > 0 ? t.ScaleStep : autoScale;
                int maxScaleCount = 9;
                int scaleCount = 1;
                if (scaleMax - scaleMin > 1e-9)
                {
                    scaleCount = (int)Math.Floor((scaleMax - scaleMin) / sStep + 1e-9) + 1;
                    if (scaleCount > maxScaleCount) scaleCount = maxScaleCount;
                }

                int angleCount = angleExtent <= 1e-9 ? 1
                    : (int)Math.Floor(angleExtent / aStep + 1e-9) + 1;
                if (angleCount > maxAngleCount) angleCount = maxAngleCount;

                // greediness 越大，保留的候选越少（越快越可能漏）
                double g = greediness <= 0 ? 0.7 : Math.Min(0.95, greediness);
                int perPatch = Math.Max(2, (int)Math.Round((1.0 - g) * 24));
                if (numMatches > 0 && numMatches < perPatch) perPatch = Math.Max(2, numMatches);

                List<Match> coarse = CoarseSearch(f, t, angleStart, angleExtent,
                    scaleMin, scaleMax, level, angleCount, scaleCount, perPatch, 0.3);

                // 粗层候选去重后送入精定位
                coarse.Sort(delegate (Match a, Match b) { return b.Score.CompareTo(a.Score); });
                List<Match> picked = new List<Match>();
                double dedupe = Math.Max(2.0, t.Radius * Math.Max(scaleMin, 1) * 0.5 / down);
                foreach (Match m in coarse)
                {
                    bool dup = false;
                    foreach (Match p in picked)
                    {
                        double dy = p.Row - m.Row, dx = p.Col - m.Col;
                        if (dy * dy + dx * dx < dedupe * dedupe &&
                            Math.Abs(p.Angle - m.Angle) < 0.2 &&
                            Math.Abs(p.Scale - m.Scale) < 0.05) { dup = true; break; }
                    }
                    if (dup) continue;
                    picked.Add(m);
                    if (picked.Count >= 32) break;
                }

                bool doSubPixel = !string.Equals(subPixel, "none", StringComparison.OrdinalIgnoreCase);
                double[] mdr = t.DirRows, mdc = t.DirCols;

                // 粗定位只负责“撒点”：相关匹配对插值软化的边缘不精确（实测可差 30 像素）。
                // 这里以方向一致性为目标，在模板尺度邻域内做网格扫描，再由坐标下降收敛到亚像素。
                double range = Math.Max(8.0, Math.Min(96.0, t.Radius * 1.2 * Math.Max(1.0, scaleMax)));
                double stepScan = Math.Max(1.0, Math.Round(range / 8.0));
                foreach (Match m in picked)
                {
                    // 粗层用的是"距离场 patch 相关"，模糊会把方向信息抹平——同一位置在 ±20° 内分数几乎一样，
                    // 候选因此被钉在错误的角度上；后面的坐标下降步长只有 0.05 rad，跨不过两峰之间的凹谷
                    // （实测：真值 -10°、得分 0.946，却从 0° 起步后卡在 0.02°）。
                    // 精定位前先用方向一致性在角度维上重扫一遍，把种子放到正确的峰里。
                    double seedS = ScoreAt(m.Row, m.Col, m.Angle, m.Scale, f, t.Rows, t.Cols, mdr, mdc);
                    for (int ai = 0; ai < angleCount; ai++)
                    {
                        double aa = angleCount <= 1 ? angleStart : angleStart + angleExtent * ai / (angleCount - 1);
                        double sv = ScoreAt(m.Row, m.Col, aa, m.Scale, f, t.Rows, t.Cols, mdr, mdc);
                        if (sv > seedS) { seedS = sv; m.Angle = aa; }
                    }

                    double bestS = ScoreAt(m.Row, m.Col, m.Angle, m.Scale, f, t.Rows, t.Cols, mdr, mdc);
                    double bR = m.Row, bC = m.Col;
                    for (double dr = -range; dr <= range; dr += stepScan)
                        for (double dc = -range; dc <= range; dc += stepScan)
                        {
                            double s = ScoreAt(m.Row + dr, m.Col + dc, m.Angle, m.Scale, f, t.Rows, t.Cols, mdr, mdc);
                            if (s > bestS) { bestS = s; bR = m.Row + dr; bC = m.Col + dc; }
                        }
                    // 二级细扫：步长 1 像素，把初值收到 ±0.5 以内，坐标下降才收敛得动
                    double fine = Math.Max(1.0, stepScan * 1.5);
                    double fR = bR, fC = bC, fS = bestS;
                    for (double dr = -fine; dr <= fine; dr += 1.0)
                        for (double dc = -fine; dc <= fine; dc += 1.0)
                        {
                            double s = ScoreAt(bR + dr, bC + dc, m.Angle, m.Scale, f, t.Rows, t.Cols, mdr, mdc);
                            if (s > fS) { fS = s; fR = bR + dr; fC = bC + dc; }
                        }
                    m.Row = fR; m.Col = fC;
                    if (doSubPixel)
                        RefinePose(m, f, t.Rows, t.Cols, mdr, mdc, 1.0, 12);
                    else
                        m.Score = fS;
                }

                // 分数过滤 + 重叠抑制
                picked.Sort(delegate (Match a, Match b) { return b.Score.CompareTo(a.Score); });
                List<Match> selected = new List<Match>();
                foreach (Match m in picked)
                {
                    if (m.Score < minScore) continue;
                    bool overlaps = false;
                    double radius = Math.Max(2.0, t.Radius * m.Scale * Math.Max(0.1, maxOverlap));
                    foreach (Match s in selected)
                    {
                        double dx = s.Col - m.Col, dy = s.Row - m.Row;
                        if (dx * dx + dy * dy < radius * radius) { overlaps = true; break; }
                    }
                    if (overlaps) continue;
                    selected.Add(m);
                    if (numMatches > 0 && selected.Count >= numMatches) break;
                }
                return selected;
            }
            finally { DisposeField(f); }
        }

        private static void WriteMatches(List<Match> matches,
            out CvTuple row, out CvTuple column, out CvTuple angle, out CvTuple scale, out CvTuple score)
        {
            double[] r = new double[matches.Count], c = new double[matches.Count],
                a = new double[matches.Count], s = new double[matches.Count], v = new double[matches.Count];
            for (int i = 0; i < matches.Count; i++)
            {
                r[i] = matches[i].Row; c[i] = matches[i].Col;
                a[i] = matches[i].Angle; s[i] = matches[i].Scale; v[i] = matches[i].Score;
            }
            row = CvCompatUtil.ToTuple(r);
            column = CvCompatUtil.ToTuple(c);
            angle = CvCompatUtil.ToTuple(a);
            scale = CvCompatUtil.ToTuple(s);
            score = CvCompatUtil.ToTuple(v);
        }

        #endregion

        #region 查找 API

        public void FindScaledShapeModel(CvImage image, double angleStart, double angleExtent,
            double scaleMin, double scaleMax, CvTuple minScore, int numMatches, double maxOverlap,
            CvTuple subPixel, CvTuple numLevels, double greediness,
            out CvTuple row, out CvTuple column, out CvTuple angle, out CvTuple scale, out CvTuple score)
        {
            FindScaledShapeModel(image, angleStart, angleExtent, scaleMin, scaleMax,
                CvCompatUtil.ToDouble(minScore, 0.5), numMatches, maxOverlap,
                CvCompatUtil.ToStr(subPixel, "none"), CvCompatUtil.ToInt(numLevels, 0),
                greediness, out row, out column, out angle, out scale, out score);
        }

        public void FindScaledShapeModel(CvImage image, double angleStart, double angleExtent,
            double scaleMin, double scaleMax, double minScore, int numMatches, double maxOverlap,
            string subPixel, int numLevels, double greediness,
            out CvTuple row, out CvTuple column, out CvTuple angle, out CvTuple scale, out CvTuple score)
        {
            List<Match> matches = FindMatches(image, angleStart, angleExtent, scaleMin, scaleMax,
                minScore, numMatches, maxOverlap, subPixel, numLevels, greediness);
            WriteMatches(matches, out row, out column, out angle, out scale, out score);
        }

        public static void FindScaledShapeModels(CvImage image, CvShapeModel[] modelIDs,
            CvTuple angleStart, CvTuple angleExtent, CvTuple scaleMin, CvTuple scaleMax,
            CvTuple minScore, CvTuple numMatches, CvTuple maxOverlap, CvTuple subPixel,
            CvTuple numLevels, CvTuple greediness, out CvTuple row, out CvTuple column,
            out CvTuple angle, out CvTuple scale, out CvTuple score, out CvTuple model)
        {
            row = new CvTuple(); column = new CvTuple(); angle = new CvTuple();
            scale = new CvTuple(); score = new CvTuple(); model = new CvTuple();
            if (modelIDs == null) return;
            for (int i = 0; i < modelIDs.Length; i++)
            {
                CvShapeModel m = modelIDs[i];
                if (m == null) continue;
                CvTuple r, c, a, s, v;
                m.FindScaledShapeModel(image,
                    CvCompatUtil.ToDouble(angleStart), CvCompatUtil.ToDouble(angleExtent),
                    CvCompatUtil.ToDouble(scaleMin, 1), CvCompatUtil.ToDouble(scaleMax, 1),
                    CvCompatUtil.ToDouble(minScore, 0.5), CvCompatUtil.ToInt(numMatches, 1),
                    CvCompatUtil.ToDouble(maxOverlap, 0.5),
                    CvCompatUtil.ToStr(subPixel, "none"), CvCompatUtil.ToInt(numLevels, 0),
                    CvCompatUtil.ToDouble(greediness, 0.9), out r, out c, out a, out s, out v);
                row.Append(r); column.Append(c); angle.Append(a);
                scale.Append(s); score.Append(v);
                for (int k = 0; k < v.Length; k++) model.Append(new CvTuple(i));
            }
        }

        public void FindScaledShapeModels(CvImage image, double angleStart, double angleExtent,
            double scaleMin, double scaleMax, double minScore, int numMatches, double maxOverlap,
            string subPixel, int numLevels, double greediness,
            out CvTuple row, out CvTuple column, out CvTuple angle, out CvTuple scale,
            out CvTuple score, out CvTuple model)
        {
            CvTuple r, c, a, s, v;
            FindScaledShapeModel(image, angleStart, angleExtent, scaleMin, scaleMax,
                minScore, numMatches, maxOverlap, subPixel, numLevels, greediness,
                out r, out c, out a, out s, out v);
            row = r; column = c; angle = a; scale = s; score = v;
            model = new CvTuple(new double[v.Length]);
        }

        public CvXLDCont GetShapeModelContours(int level)
        {
            TemplateData t = Data;
            if (t.Rows == null || t.Rows.Length == 0) return new CvXLDCont();
            int step = level > 0 ? (1 << Math.Min(level, 8)) : 1;
            List<double> r = new List<double>(), c = new List<double>();
            for (int i = 0; i < t.Rows.Length; i += step)
            {
                r.Add(t.Rows[i]);
                c.Add(t.Cols[i]);
            }
            return CvCompatUtil.ToContour(r, c);
        }

        #endregion

        #region 序列化

        public CvShapeModel Clone()
        {
            CvShapeModel copy = new CvShapeModel();
            if (data != null) copy.data = data.Clone();
            copy.Handle = CvCompatUtil.NewHandle();
            return copy;
        }

        public static CvShapeModel Deserialize(Stream stream)
        {
            CvShapeModel model = new CvShapeModel();
            if (stream == null) return model;
            try { model.data = ReadData(stream); }
            catch { }
            if (model.Handle == IntPtr.Zero) model.Handle = CvCompatUtil.NewHandle();
            return model;
        }

        private static TemplateData ReadData(Stream stream)
        {
            TemplateData t = new TemplateData();
            using (BinaryReader br = new BinaryReader(stream, Encoding.UTF8, true))
            {
                int n = br.ReadInt32();
                if (n < 0) n = 0;
                t.Rows = new double[n];
                t.Cols = new double[n];
                for (int i = 0; i < n; i++) { t.Rows[i] = br.ReadDouble(); t.Cols[i] = br.ReadDouble(); }
                t.AngleStart = br.ReadDouble();
                t.AngleExtent = br.ReadDouble();
                t.ScaleMin = br.ReadDouble();
                t.ScaleMax = br.ReadDouble();
                t.MinContrast = br.ReadInt32();

                // 追加段（旧文件没有）：方向向量、步长、层数、极性
                try
                {
                    double[] dr = new double[n];
                    double[] dc = new double[n];
                    for (int i = 0; i < n; i++) { dr[i] = br.ReadDouble(); dc[i] = br.ReadDouble(); }
                    t.DirRows = dr;
                    t.DirCols = dc;
                    t.AngleStep = br.ReadDouble();
                    t.ScaleStep = br.ReadDouble();
                    t.NumLevels = br.ReadInt32();
                    t.UsePolarity = br.ReadBoolean();
                }
                catch { t.DirRows = null; t.DirCols = null; }
            }
            t.Radius = 0;
            for (int i = 0; i < t.Rows.Length; i++)
            {
                double d = Math.Sqrt(t.Rows[i] * t.Rows[i] + t.Cols[i] * t.Cols[i]);
                if (d > t.Radius) t.Radius = d;
            }
            return t;
        }

        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
            CvSer.AddFromSerialize(info, Serialize);
        }

        public void Serialize(Stream stream)
        {
            if (stream == null) return;
            TemplateData t = Data;
            using (BinaryWriter bw = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                int n = t.Rows != null ? t.Rows.Length : 0;
                bw.Write(n);
                for (int i = 0; i < n; i++) { bw.Write(t.Rows[i]); bw.Write(t.Cols[i]); }
                bw.Write(t.AngleStart);
                bw.Write(t.AngleExtent);
                bw.Write(t.ScaleMin);
                bw.Write(t.ScaleMax);
                bw.Write(t.MinContrast);
                // 追加段：方向与搜索参数（旧版读取方会忽略尾部）
                for (int i = 0; i < n; i++)
                {
                    bw.Write(t.DirRows != null && i < t.DirRows.Length ? t.DirRows[i] : 0.0);
                    bw.Write(t.DirCols != null && i < t.DirCols.Length ? t.DirCols[i] : 0.0);
                }
                bw.Write(t.AngleStep);
                bw.Write(t.ScaleStep);
                bw.Write(t.NumLevels);
                bw.Write(t.UsePolarity);
            }
        }

        #endregion
    }
}
