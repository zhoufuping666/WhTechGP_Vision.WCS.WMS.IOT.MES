// AUTO-GENERATED stub, now implemented with OpenCvSharp as a 原版 compatibility layer.
// All public static operator signatures are preserved; implementations are approximate
// where 原版-specific semantics (metrology, matching pyramids) differ from OpenCV.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Drawing;
using OpenCvSharp;
using Point = OpenCvSharp.Point;
using Size = OpenCvSharp.Size;

namespace OpenCvDotNet
{
    public class CvOperatorSet
    {
        public CvOperatorSet() { }

        #region ---------------- 内部数据结构 ----------------
        private class ObjData { public List<CvObject> Items = new List<CvObject>(); }
        private class XldData { public List<Point2d[]> Contours = new List<Point2d[]>(); }
        private class NccData
        {
            public Mat Template; public double AngleStart, AngleExtent, AngleStep; public int NumLevels;
        }
        private class ShapeData
        {
            public List<Point2d[]> Contours = new List<Point2d[]>(); public Mat EdgeTemplate;
            public double AngleStart, AngleExtent, AngleStep, ScaleMin = 1, ScaleMax = 1;
            /// <summary>模型参考点（原版 中 find_shape_model 返回的就是这个点）：
            /// 由图像创建的模型取模板图像中心；由 XLD 创建的模型取 (0,0)。</summary>
            public double RefRow, RefCol;
            /// <summary>true = 由图像创建（用灰度模板的 Canny 边缘做匹配）；false = 由 XLD 创建。</summary>
            public bool FromImage;
            public Mat EdgeMap;   // 缓存的模板边缘图
        }
        private class MeasureData
        {
            public double Row, Column, Phi, Length1, Length2; public int Width, Height; public string Interpolation;
        }
        private class MetObject
        {
            public string Shape = "rectangle2";
            public double[] P = new double[5];                 // line: r1,c1,r2,c2 | circle: r,c,rad | ellipse: r,c,phi,r1,r2 | rect2: r,c,phi,l1,l2
            public int PCount = 5;
            public double MeasureLength1 = 20, MeasureLength2 = 3, MeasureSigma = 1, MeasureThreshold = 30;
            public string Transition = "all", Select = "all";
            public double MeasureDistance = 0;                 // 0 = 自动
            public int NumMeasures = 0;                        // 0 = 由 distance/边长自动决定
            public double MinScore = 0.5;
            public Dictionary<string, string> Params = new Dictionary<string, string>();
            public List<Point2d[]> Corners = new List<Point2d[]>();   // 卡尺边缘点（供 get_metrology_object_measures）
            public double[] Fitted;                                   // 拟合结果（供 get_metrology_object_result）
            public List<Point2d[]> ResultContour = new List<Point2d[]>();
            public bool HasResult;
        }
        private class MetData
        {
            public int Width, Height; public List<MetObject> Objects = new List<MetObject>();
        }
        private class CodeData { public string SymbolType; public Dictionary<string, object> Params = new Dictionary<string, object>(); }
        private class WinState { public int Row, Column, Width, Height; public string Draw = "margin", Color = "black", Font = ""; }
        #endregion

        #region ---------------- 静态存储 ----------------
        private static readonly ConditionalWeakTable<object, object> DataStore = new ConditionalWeakTable<object, object>();
        private static readonly Dictionary<long, object> Handles = new Dictionary<long, object>();
        private static readonly Dictionary<string, string> SysParams = new Dictionary<string, string>();
        private static readonly Dictionary<long, WinState> WinStates = new Dictionary<long, WinState>();
        private static readonly Dictionary<long, Mat> WinImages = new Dictionary<long, Mat>();
        private static long _nextHandle = 1000;
        private static readonly object _lock = new object();

        private static void SetD(object o, object d)
        {
            if (o == null) return;
            lock (_lock) { DataStore.Remove(o); DataStore.Add(o, d); }
        }
        private static T GetD<T>(object o) where T : class
        {
            object d; return o != null && DataStore.TryGetValue(o, out d) ? d as T : null;
        }
        private static long Hid(CvTuple t) { double[] a = TD(t); return a.Length > 0 ? (long)Math.Round(a[0]) : 0; }
        private static CvTuple NewHandle(object data)
        {
            long id; lock (_lock) { id = ++_nextHandle; Handles[id] = data; }
            return new CvTuple((double)id);
        }
        private static T CvData<T>(CvTuple t) where T : class
        {
            object d; return Handles.TryGetValue(Hid(t), out d) ? d as T : null;
        }
        #endregion

        #region ---------------- CvTuple / 句柄辅助 ----------------
        private static double[] TD(CvTuple t)
        {
            if (t == null) return new double[0];
            try { double[] a = t.DArr; if (a != null) return a; } catch { }
            try { int[] a = t.IArr; if (a != null) { var r = new double[a.Length]; for (int i = 0; i < a.Length; i++) r[i] = a[i]; return r; } } catch { }
            try { long[] a = t.LArr; if (a != null) { var r = new double[a.Length]; for (int i = 0; i < a.Length; i++) r[i] = a[i]; return r; } } catch { }
            try { string[] a = t.SArr; if (a != null) { var r = new double[a.Length]; for (int i = 0; i < a.Length; i++) { double v; double.TryParse(a[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v); r[i] = v; } return r; } } catch { }
            try { double[] a = t.ToDArr(); if (a != null) return a; } catch { }
            return new double[0];
        }
        private static double D0(CvTuple t, double def = 0.0) { double[] a = TD(t); return a.Length > 0 ? a[0] : def; }
        private static string[] TS(CvTuple t)
        {
            if (t == null) return new string[0];
            try { string[] a = t.SArr; if (a != null) return a; } catch { }
            try { string s = t.ToString(); if (s != null) return new string[] { s }; } catch { }
            double[] d = TD(t); var r = new string[d.Length];
            for (int i = 0; i < d.Length; i++) r[i] = d[i].ToString(CultureInfo.InvariantCulture);
            return r;
        }
        private static string S0(CvTuple t, string def = "") { string[] a = TS(t); return a.Length > 0 ? a[0] : def; }
        private static bool B0(CvTuple t)
        {
            double[] a = TD(t); if (a.Length > 0) return a[0] != 0;
            string s = S0(t).ToLowerInvariant(); return s == "true" || s == "1" || s == "yes";
        }
        private static int I0(CvTuple t, int def = 0) { return (int)Math.Round(D0(t, def)); }
        private static CvTuple CvD(double[] a) { return new CvTuple(a ?? new double[0]); }
        private static CvTuple CvI(int[] a) { return new CvTuple(a ?? new int[0]); }
        private static CvTuple CvS(string[] a) { return new CvTuple(a ?? new string[0]); }
        private static CvTuple H1(double v) { return new CvTuple(v); }
        #endregion

        #region ---------------- 图像 / 区域 / XLD 辅助 ----------------
        private static Mat M(object o)
        {
            if (o == null) return new Mat();
            var h = o as CvObject;
            if (h != null) { var m = h.FirstMat(); if (m != null && !m.Empty()) return m; }
            Mat d = GetD<Mat>(o); if (d != null) return d;
            Type ty = o.GetType();
            while (ty != null)
            {
                foreach (var f in ty.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    if (typeof(Mat).IsAssignableFrom(f.FieldType))
                    { try { var v = f.GetValue(o) as Mat; if (v != null && !v.Empty()) return v; } catch { } }
                foreach (var pr in ty.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    if (typeof(Mat).IsAssignableFrom(pr.PropertyType))
                    { try { var v = pr.GetValue(o, null) as Mat; if (v != null && !v.Empty()) return v; } catch { } }
                ty = ty.BaseType;
            }
            return new Mat();
        }
        private static void SetMat(object o, Mat m)
        {
            if (o == null) return;
            var h = o as CvObject;
            if (h != null) { h.SetSingleMat(m); return; }
            SetD(o, m);
        }
        private static CvObject NewImg(Mat m) { var r = new CvImage(); SetMat(r, m); return r; }
        private static CvObject NewReg(Mat m) { var r = new CvRegion(); r._objClass = "region"; SetMat(r, Mask(m)); return r; }
        private static CvObject NewXld(List<Point2d[]> cs)
        {
            var r = new CvXLDCont(); r._objClass = "xld_cont";
            foreach (var c in cs) if (c != null) r._contours.Add(new List<Point2d>(c));
            return r;
        }
        private static CvObject NewObjs(List<CvObject> items)
        {
            var r = new CvObject(); r._objClass = "object";
            foreach (var i in items) if (i != null) r._items.Add(i);
            return r;
        }
        private static List<CvObject> Objs(object o)
        {
            var h = o as CvObject;
            if (h != null)
            {
                // _objClass == "object" 表示“对象元组”容器：空容器 count_obj 必须等于 0，
                // 不能把容器本身当成一个元素返回（gen_empty_obj / concat_obj 都依赖这个语义）。
                if (h._objClass == "object") return h._items;
                if (h._items.Count > 0) return h._items;
            }
            var d = GetD<ObjData>(o); if (d != null) return d.Items;
            return h == null ? new List<CvObject>() : new List<CvObject> { h };
        }
        private static Mat Gray(Mat m)
        {
            if (m == null || m.Empty()) return new Mat();
            if (m.Channels() == 1) return m.Clone();
            var g = new Mat(); Cv2.CvtColor(m, g, ColorConversionCodes.BGR2GRAY); return g;
        }
        private static Mat Mask(Mat m)
        {
            if (m == null || m.Empty()) return new Mat();
            if (m.Type() == MatType.CV_8UC1) return m.Clone();
            var g = new Mat(); m.ConvertTo(g, MatType.CV_8UC1); return g;
        }
        /// <summary>色彩空间转换后拆成三张单通道图（原版 的 trans_from_rgb 输出均为单通道）。</summary>
        private static void Slice3(Mat bgr, ColorConversionCodes code, out Mat a, out Mat b, out Mat c)
        {
            var t = new Mat();
            try
            {
                Cv2.CvtColor(bgr, t, code);
                Mat[] mv; Cv2.Split(t, out mv);
                var zero = new Scalar(0);
                a = mv.Length > 0 ? mv[0].Clone() : new Mat(bgr.Size(), MatType.CV_8UC1, zero);
                b = mv.Length > 1 ? mv[1].Clone() : new Mat(bgr.Size(), MatType.CV_8UC1, zero);
                c = mv.Length > 2 ? mv[2].Clone() : new Mat(bgr.Size(), MatType.CV_8UC1, zero);
            }
            finally { t.Dispose(); }
        }
        /// <summary>RGB→HSI（OpenCV 无内置转换）。H 归一到 0..255、S/I 为 0..255，与 原版 'hsi' 一致。</summary>
        private static void RgbToHsi(Mat bgr, out Mat hMat, out Mat sMat, out Mat iMat)
        {
            int w = bgr.Width, h = bgr.Height;
            hMat = new Mat(h, w, MatType.CV_8UC1, new Scalar(0));
            sMat = new Mat(h, w, MatType.CV_8UC1, new Scalar(0));
            iMat = new Mat(h, w, MatType.CV_8UC1, new Scalar(0));
            Mat[] ch; Cv2.Split(bgr, out ch);          // ch[0]=B ch[1]=G ch[2]=R
            const double rad2deg = 180.0 / Math.PI;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double bb = GB(ch[0], y, x), gg = GB(ch[1], y, x), rr = GB(ch[2], y, x);
                    double sum = rr + gg + bb;
                    double intensity = sum / 3.0;
                    double sat = sum <= 1e-9 ? 0.0 : 1.0 - 3.0 * Math.Min(rr, Math.Min(gg, bb)) / sum;
                    double hue;
                    double num = 0.5 * ((rr - gg) + (rr - bb));
                    double den = Math.Sqrt((rr - gg) * (rr - gg) + (rr - bb) * (gg - bb));
                    if (den < 1e-9) hue = 0.0;
                    else
                    {
                        double v = num / den;
                        if (v > 1.0) v = 1.0; else if (v < -1.0) v = -1.0;
                        hue = Math.Acos(v) * rad2deg;
                        if (bb > gg) hue = 360.0 - hue;
                    }
                    SB(hMat, y, x, (byte)Clamp255(hue * 255.0 / 360.0));
                    SB(sMat, y, x, (byte)Clamp255(sat * 255.0));
                    SB(iMat, y, x, (byte)Clamp255(intensity));
                }
            foreach (var m in ch) m.Dispose();
        }
        private static double Clamp255(double v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return Math.Round(v);
        }
        /// <summary>0..255 的 RGB 分量 → 原版 的 "#rrggbb" 颜色串。</summary>
        private static string RgbToColorString(int r, int g, int b)
        {
            return string.Format("#{0:x2}{1:x2}{2:x2}",
                Math.Max(0, Math.Min(255, r)), Math.Max(0, Math.Min(255, g)), Math.Max(0, Math.Min(255, b)));
        }
        /// <summary>Mat 深度 → 原版 像素类型字符串（get_image_pointer1 用）。</summary>
        private static string CvTypeOf(Mat m)
        {
            if (m == null || m.Empty()) return "byte";
            int d = (int)m.Depth();
            if (d == (int)MatType.CV_16U) return "uint2";
            if (d == (int)MatType.CV_16S) return "int2";
            if (d == (int)MatType.CV_32S) return "int4";
            if (d == (int)MatType.CV_32F) return "real";
            if (d == (int)MatType.CV_64F) return "real";
            return "byte";
        }
        private static List<Point2d> RPoints(object o)
        {
            var pts = NZ(Mask(M(o))); var r = new List<Point2d>();
            if (pts != null) foreach (var p in pts) r.Add(new Point2d(p.X, p.Y));
            return r;
        }
        private static List<Point2d[]> Xld(object o)
        {
            var h = o as CvObject;
            if (h != null && h._contours.Count > 0) return h._contours.Select(c => c.ToArray()).ToList();
            var d = GetD<XldData>(o); if (d != null) return d.Contours;
            // ConcatObj 生成的是对象组（_items），XLD 算子必须逐个展开，否则拼接后的轮廓集读到 0 条
            if (h != null && h._items.Count > 0)
            {
                var all = new List<Point2d[]>();
                foreach (var it in h._items)
                {
                    var ic = it as CvObject;
                    if (ic != null && ic._contours.Count > 0) all.AddRange(ic._contours.Select(c => c.ToArray()));
                    else { var id2 = GetD<XldData>(it); if (id2 != null) all.AddRange(id2.Contours); }
                }
                return all;
            }
            return new List<Point2d[]>();
        }
        private static MatType MatTypeOf(string type)
        {
            string t = (type ?? "byte").ToLowerInvariant();
            if (t.StartsWith("real")) return MatType.CV_32FC1;
            if (t.StartsWith("int")) return MatType.CV_32SC1;
            if (t.StartsWith("uint2")) return MatType.CV_16UC1;
            return MatType.CV_8UC1;
        }
        private static IntPtr MatPtr(Mat m)
        {
            try
            {
                var p = typeof(Mat).GetProperty("Data"); if (p == null) return IntPtr.Zero;
                object v = p.GetValue(m, null);
                if (v is IntPtr) return (IntPtr)v;
                var arr = v as byte[];
                if (arr != null && arr.Length > 0)
                { var h = GCHandle.Alloc(arr, GCHandleType.Pinned); return h.AddrOfPinnedObject(); }
            }
            catch { }
            return IntPtr.Zero;
        }
        /// <summary>用源对象的内容替换目标对象（同类型），供 dump_window_image 等就地覆盖使用。</summary>
        internal static void ReplaceContent(CvObject dst, CvObject src)
        {
            if (dst == null || src == null) return;
            var m = M(src);
            if (m == null || m.Empty()) return;
            SetMat(dst, m.Clone());
        }
        /// <summary>System.Drawing.Bitmap → BGR Mat（抓取窗口快照用）。</summary>
        internal static Mat BitmapToMat(System.Drawing.Bitmap bmp)
        {
            if (bmp == null) return new Mat();
            var rect = new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height);
            System.Drawing.Imaging.BitmapData data = null;
            try
            {
                data = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadOnly,
                                    System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                var m = new Mat(bmp.Height, bmp.Width, MatType.CV_8UC3);
                int rowBytes = bmp.Width * 3;
                var row = new byte[Math.Abs(data.Stride)];
                for (int y = 0; y < bmp.Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                    Marshal.Copy(row, 0, IntPtr.Add(m.Data, (int)m.Step() * y), Math.Min(rowBytes, row.Length));
                }
                return m;
            }
            finally { if (data != null) bmp.UnlockBits(data); }
        }
        /// <summary>System.Drawing.Bitmap → CvImage（dump_window_image 用）。</summary>
        internal static CvImage ImageFromBitmap(System.Drawing.Bitmap bmp)
        {
            return (CvImage)NewImg(BitmapToMat(bmp));
        }
        /// <summary>把外部裸指针按 Mat 的深度逐行拷入（对应 gen_image1 的像素指针语义）。</summary>
        private static void CopyPointerToMat(Mat m, IntPtr src)
        {
            if (m == null || m.Empty() || src == IntPtr.Zero) return;
            int w = m.Width, h = m.Height;
            int elem = (int)m.ElemSize();
            int rowBytes = w * elem;
            if (m.IsContinuous())
            {
                var all = new byte[rowBytes * h];
                Marshal.Copy(src, all, 0, all.Length);
                Marshal.Copy(all, 0, m.Data, all.Length);
                return;
            }
            var line = new byte[rowBytes];
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(IntPtr.Add(src, y * rowBytes), line, 0, rowBytes);
                Marshal.Copy(line, 0, IntPtr.Add(m.Data, (int)m.Step() * y), rowBytes);
            }
        }
        #endregion

        #region ---------------- 几何 / 矩阵辅助 ----------------
        private static double[,] CvM(CvTuple t)
        {
            // 原版 的 hom_mat2d 是 6 元素：[h0,h1,h2,h3,h4,h5]
            //   row' = h0*row + h1*col + h2
            //   col' = h3*row + h4*col + h5
            // 兼容历史 9 元素 / 3x3 输入，但输出始终为 6 元素以符合 原版 契约。
            double[] a = TD(t);
            var m = new double[3, 3]; m[0, 0] = 1; m[1, 1] = 1; m[2, 2] = 1;
            if (a.Length >= 9) { for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) m[i, j] = a[i * 3 + j]; }
            else if (a.Length >= 6)
            {
                m[0, 0] = a[0]; m[0, 1] = a[1]; m[0, 2] = a[2];
                m[1, 0] = a[3]; m[1, 1] = a[4]; m[1, 2] = a[5];
            }
            return m;
        }
        private static CvTuple CvMT(double[,] m)
        {
            // 输出 原版 6 元素 hom_mat2d（齐次矩阵最后一行恒为 [0,0,1]）
            return CvD(new double[] { m[0, 0], m[0, 1], m[0, 2], m[1, 0], m[1, 1], m[1, 2] });
        }
        private static double[] ApplyH(double[,] m, double x, double y)
        {
            double w = m[2, 0] * x + m[2, 1] * y + m[2, 2]; if (Math.Abs(w) < 1e-12) w = 1;
            return new double[] { (m[0, 0] * x + m[0, 1] * y + m[0, 2]) / w, (m[1, 0] * x + m[1, 1] * y + m[1, 2]) / w };
        }
        private static double DistPP(double r1, double c1, double r2, double c2) { return Math.Sqrt((r1 - r2) * (r1 - r2) + (c1 - c2) * (c1 - c2)); }
        private static double DistPL(double r, double c, double r1, double c1, double r2, double c2)
        {
            double dy = r2 - r1, dx = c2 - c1; double n = Math.Sqrt(dy * dy + dx * dx);
            if (n < 1e-12) return DistPP(r, c, r1, c1);
            return Math.Abs(dy * c - dx * r + c2 * r1 - r2 * c1) / n;
        }
        private static void FitLine(List<Point2d> pts, out double rb, out double cb, out double re, out double ce, out double nr, out double nc, out double dist)
        {
            rb = cb = re = ce = nr = nc = dist = 0;
            if (pts == null || pts.Count < 2) return;
            double sy = 0, sx = 0; foreach (var p in pts) { sy += p.X; sx += p.Y; }
            double my = sy / pts.Count, mx = sx / pts.Count;
            double sxx = 0, syy = 0, sxy = 0;
            foreach (var p in pts) { double dy = p.X - my, dx = p.Y - mx; syy += dy * dy; sxx += dx * dx; sxy += dy * dx; }
            double theta = 0.5 * Math.Atan2(2 * sxy, syy - sxx);
            double cy = Math.Cos(theta), sy2 = Math.Sin(theta);
            nr = -sy2; nc = cy; dist = nr * my + nc * mx;
            double tmin = double.MaxValue, tmax = double.MinValue;
            Point2d a = pts[0], b = pts[0];
            foreach (var p in pts)
            {
                // 主方向是 (cosθ 沿 row, sinθ 沿 col)，投影必须用同一组方向余弦；
                // 之前用 (sinθ, cosθ) 等于取了法向，水平/垂直边会退化成"取第一个和最后一个点"。
                double t = p.X * cy + p.Y * sy2;
                if (t < tmin) { tmin = t; a = p; }
                if (t > tmax) { tmax = t; b = p; }
            }
            rb = a.X; cb = a.Y; re = b.X; ce = b.Y;
        }
        /// <summary>带权最小二乘直线拟合（Tukey 鲁棒核，对应 fit_line_contour_xld 的 'tukey'）。</summary>
        private static void FitLineW(List<Point2d> pts, string algorithm, double clippingFactor, out double rb, out double cb, out double re, out double ce, out double nr, out double nc, out double dist)
        {
            FitLine(pts, out rb, out cb, out re, out ce, out nr, out nc, out dist);
            string alg = (algorithm ?? "").Trim().ToLowerInvariant().Trim('\'');
            bool robust = alg.Contains("tukey") || alg.Contains("huber");
            if (!robust || pts == null || pts.Count < 3) return;

            // 迭代重加权：残差 = 点到直线的垂直距离；Tukey 权重 w=(1-(r/c)²)², r>=c 时为 0，
            // 尺度 c = clippingFactor · MAD估计（median(|r|)/0.6745）。
            var w = new double[pts.Count];
            for (int iter = 0; iter < 5; iter++)
            {
                var resid = new List<double>(pts.Count);
                for (int i = 0; i < pts.Count; i++)
                    resid.Add(Math.Abs(nr * pts[i].X + nc * pts[i].Y - dist));
                var sorted = new List<double>(resid); sorted.Sort();
                double mad = sorted[sorted.Count / 2] / 0.6745;
                double c = Math.Max(1e-6, Math.Max(1e-3, clippingFactor <= 0 ? 2.0 : clippingFactor) * Math.Max(mad, 1e-6));
                double sw = 0, swy = 0, swx = 0;
                for (int i = 0; i < pts.Count; i++)
                {
                    double r = resid[i] / c;
                    double wi = alg.Contains("huber")
                        ? (r <= 1 ? 1.0 : 1.0 / Math.Max(1e-6, r))
                        : (r >= 1 ? 0.0 : Math.Pow(1 - r * r, 2));
                    w[i] = wi; sw += wi; swy += wi * pts[i].X; swx += wi * pts[i].Y;
                }
                if (sw < 1e-9) break;
                double my = swy / sw, mx = swx / sw;
                double syy = 0, sxx = 0, sxy = 0;
                for (int i = 0; i < pts.Count; i++)
                { double dy = pts[i].X - my, dx = pts[i].Y - mx; syy += w[i] * dy * dy; sxx += w[i] * dx * dx; sxy += w[i] * dy * dx; }
                double theta = 0.5 * Math.Atan2(2 * sxy, syy - sxx);
                double cy = Math.Cos(theta), sy2 = Math.Sin(theta);
                double nrr = -sy2, ncc = cy, dd = nrr * my + ncc * mx;
                if (ncc < 0 || (Math.Abs(ncc) < 1e-12 && nrr < 0)) { nrr = -nrr; ncc = -ncc; dd = -dd; }
                double tmin = double.MaxValue, tmax = double.MinValue; Point2d a = pts[0], b = pts[0];
                foreach (var p in pts)
                { double t = p.X * cy + p.Y * sy2; if (t < tmin) { tmin = t; a = p; } if (t > tmax) { tmax = t; b = p; } }
                nr = nrr; nc = ncc; dist = dd; rb = a.X; cb = a.Y; re = b.X; ce = b.Y;
            }
        }
        /// <summary>带权 Kåsa 圆拟合（Tukey 鲁棒核，对应 fit_circle_contour_xld 的鲁棒算法）。</summary>
        private static void FitCircleW(List<Point2d> pts, string algorithm, double clippingFactor, out double row, out double col, out double radius)
        {
            FitCircle(pts, out row, out col, out radius);
            string alg = (algorithm ?? "").Trim().ToLowerInvariant().Trim('\'');
            bool robust = alg.Contains("tukey") || alg.Contains("huber");
            if (!robust || pts == null || pts.Count < 4) return;
            var w = new double[pts.Count];
            for (int iter = 0; iter < 5; iter++)
            {
                var resid = new List<double>(pts.Count);
                for (int i = 0; i < pts.Count; i++)
                    resid.Add(Math.Abs(DistPP(pts[i].X, pts[i].Y, row, col) - radius));
                var sorted = new List<double>(resid); sorted.Sort();
                double mad = sorted[sorted.Count / 2] / 0.6745;
                double c = Math.Max(1e-6, Math.Max(1e-3, clippingFactor <= 0 ? 2.0 : clippingFactor) * Math.Max(mad, 1e-6));
                int n = pts.Count;
                double Sx = 0, Sy = 0, Sxx = 0, Syy = 0, Sxy = 0, Sxz = 0, Syz = 0, Sz = 0, sw = 0;
                for (int i = 0; i < n; i++)
                {
                    double r = resid[i] / c;
                    double wi = alg.Contains("huber") ? (r <= 1 ? 1.0 : 1.0 / Math.Max(1e-6, r))
                                                      : (r >= 1 ? 0.0 : Math.Pow(1 - r * r, 2));
                    w[i] = wi; sw += wi;
                    double x = pts[i].Y, y = pts[i].X, z = x * x + y * y;
                    Sx += wi * x; Sy += wi * y; Sxx += wi * x * x; Syy += wi * y * y; Sxy += wi * x * y;
                    Sxz += wi * x * z; Syz += wi * y * z; Sz += wi * z;
                }
                if (sw < 1e-9) break;
                double[] def = Solve3(Sxx, Sxy, Sx, Sxy, Syy, Sy, Sx, Sy, sw, -Sxz, -Syz, -Sz);
                double D = def[0], E = def[1], F = def[2];
                if (Math.Abs(D) < 1e-12 && Math.Abs(E) < 1e-12) break;
                double cx = -D / 2.0, cy = -E / 2.0, r2 = cx * cx + cy * cy - F;
                if (r2 <= 0) break;
                col = cx; row = cy; radius = Math.Sqrt(r2);
            }
        }

        private static void FitCircle(List<Point2d> pts, out double row, out double col, out double radius)
        {
            row = col = radius = 0;
            if (pts == null || pts.Count < 3) return;

            // Kåsa 代数拟合：z = x²+y² 满足 z + D·x + E·y + F = 0
            // 正规方程（对 D,E,F 最小二乘）：
            //   [Sxx Sxy Sx][D]   [-Sxz]
            //   [Sxy Syy Sy][E] = [-Syz]
            //   [Sx  Sy  n ][F]   [-Sz ]
            int n = pts.Count;
            double Sx = 0, Sy = 0, Sxx = 0, Syy = 0, Sxy = 0;
            double Sxz = 0, Syz = 0, Sz = 0;
            foreach (var p in pts)
            {
                double x = p.Y, y = p.X;         // Point2d: X=row, Y=column
                double z = x * x + y * y;
                Sx += x; Sy += y;
                Sxx += x * x; Syy += y * y; Sxy += x * y;
                Sxz += x * z; Syz += y * z; Sz += z;
            }
            double[] def = Solve3(Sxx, Sxy, Sx,
                                  Sxy, Syy, Sy,
                                  Sx,  Sy,  n,
                                  -Sxz, -Syz, -Sz);
            double D = def[0], E = def[1], F = def[2];
            if (Math.Abs(D) < 1e-12 && Math.Abs(E) < 1e-12)
            {
                // 退化（点几乎重合/共线）：回退为质心 + 平均距离
                double my = 0, mx = 0;
                foreach (var p in pts) { my += p.X; mx += p.Y; }
                my /= n; mx /= n;
                double s = 0; foreach (var p in pts) s += DistPP(p.X, p.Y, my, mx);
                row = my; col = mx; radius = s / n; return;
            }
            double cx = -D / 2.0, cy = -E / 2.0;
            double r2 = cx * cx + cy * cy - F;
            col = cx; row = cy;                  // cx 是列方向、cy 是行方向
            radius = r2 > 0 ? Math.Sqrt(r2) : 0;
        }
        private static Mat RotMat(double cx, double cy, double angleRad)
        {
            return Cv2.GetRotationMatrix2D(new Point2f((float)cx, (float)cy), angleRad * 180.0 / Math.PI, 1.0);
        }
        #endregion

        #region ---------------- 窗口辅助 ----------------
        private static CvWindow W(CvTuple h)
        {
            if (h == null) return null;
            try { var v = h.H; if (v is CvWindow) return (CvWindow)v; } catch { }
            try { var v = h.O; if (v is CvWindow) return (CvWindow)v; } catch { }
            try { var a = h.CvArr; if (a != null) foreach (var x in a) if (x is CvWindow) return (CvWindow)x; } catch { }
            return null;
        }
        private static long WKey(CvTuple h) { return Hid(h); }
        private static WinState WS(CvTuple h)
        {
            long k = WKey(h); WinState s;
            if (!WinStates.TryGetValue(k, out s)) { s = new WinState(); WinStates[k] = s; }
            return s;
        }
        private static void CallWin(CvTuple h, Action<CvWindow> a)
        {
            var w = W(h); if (w == null) return;
            try { a(w); } catch { }   // 委托给 CvWindow 的真实绘制实现
        }
        #endregion


        #region ---------------- 更多内部辅助 ----------------
        private static void ApplyMetParams(MetObject o, CvTuple name, CvTuple val)
        {
            string[] ns = TS(name), vs = TS(val);
            for (int i = 0; i < ns.Length; i++)
            {
                if (string.IsNullOrEmpty(ns[i])) continue;
                string key = ns[i].ToLowerInvariant();
                string value = i < vs.Length ? vs[i] : "";
                o.Params[key] = value;
                double dv;
                double.TryParse(value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out dv);
                switch (key)
                {
                    case "measure_transition": o.Transition = value; break;
                    case "measure_select": if (!string.IsNullOrEmpty(value)) o.Select = value; break;
                    case "measure_distance": o.MeasureDistance = dv; break;
                    case "num_measures": o.NumMeasures = (int)Math.Round(dv); break;
                    case "min_score": o.MinScore = dv; break;
                    case "measure_length1": o.MeasureLength1 = dv; break;
                    case "measure_length2": o.MeasureLength2 = dv; break;
                    case "measure_sigma": o.MeasureSigma = dv; break;
                    case "measure_threshold": o.MeasureThreshold = dv; break;
                }
            }
        }
        private static List<Point2d[]> ModelContours(CvTuple modelID)
        {
            var s = CvData<ShapeData>(modelID);
            if (s != null && s.Contours != null && s.Contours.Count > 0) return s.Contours;
            if (s != null)
            {
                // 由图像创建的模型：轮廓取自模板边缘图（Canny），而不是把灰度图当掩膜去 FindContours
                double rr, rc;
                var em = ModelEdgeMap(s, out rr, out rc);
                var cs = ContoursFromMask(em);
                if (s.Contours == null) s.Contours = new List<Point2d[]>();
                else s.Contours.Clear();
                s.Contours.AddRange(cs);
                return s.Contours;
            }
            var n = CvData<NccData>(modelID); if (n != null && n.Template != null && !n.Template.Empty())
            { var e = new Mat(); Cv2.Canny(n.Template, e, 50, 150); return ContoursFromMask(e); }
            return new List<Point2d[]>();
        }
        private static List<Point2d[]> ContoursFromMask(Mat mask)
        {
            var r = new List<Point2d[]>();
            if (mask == null || mask.Empty()) return r;
            Point[][] cs; HierarchyIndex[] hi;
            Cv2.FindContours(Mask(mask), out cs, out hi, RetrievalModes.List, ContourApproximationModes.ApproxNone);
            if (cs != null) foreach (var c in cs) if (c.Length > 1) r.Add(c.Select(p => new Point2d(p.X, p.Y)).ToArray());
            return r;
        }
        /// <summary>
        /// 取形状模型的模板边缘图及其参考点在模板图中的位置。
        /// 图像模型：模板即 Canny(灰度模板)，参考点是模板图像中心（原版 的定义）。
        /// XLD 模型：把轮廓栅格化到带 2 像素边距的画布，参考点是模型坐标 (0,0)。
        /// </summary>
        private static Mat ModelEdgeMap(ShapeData s, out double refRow, out double refCol)
        {
            refRow = s.RefRow; refCol = s.RefCol;
            if (s.FromImage)
            {
                if (s.EdgeMap != null && !s.EdgeMap.Empty()) return s.EdgeMap;
                var e = new Mat();
                Cv2.Canny(Gray(s.EdgeTemplate), e, 50, 150);
                s.EdgeMap = e;
                return e;
            }
            // XLD 模型：轮廓 → 画布
            if (s.EdgeMap != null && !s.EdgeMap.Empty()) return s.EdgeMap;
            if (s.Contours == null || s.Contours.Count == 0) return new Mat();
            double minR = double.MaxValue, minC = double.MaxValue, maxR = double.MinValue, maxC = double.MinValue;
            foreach (var c in s.Contours) foreach (var p in c)
            { if (p.X < minR) minR = p.X; if (p.X > maxR) maxR = p.X; if (p.Y < minC) minC = p.Y; if (p.Y > maxC) maxC = p.Y; }
            const int pad = 2;
            int w = (int)Math.Ceiling(maxC - minC) + 2 * pad + 1, h = (int)Math.Ceiling(maxR - minR) + 2 * pad + 1;
            var m = new Mat(Math.Max(3, h), Math.Max(3, w), MatType.CV_8UC1, new Scalar(0));
            foreach (var c in s.Contours)
            {
                var pp = c.Select(p => new Point((int)Math.Round(p.Y - minC + pad), (int)Math.Round(p.X - minR + pad))).ToArray();
                Cv2.Polylines(m, new[] { pp }, false, new Scalar(255), 1);
            }
            refRow = s.RefRow - minR + pad; refCol = s.RefCol - minC + pad;
            s.EdgeMap = m;
            return m;
        }
        /// <summary>
        /// 形状匹配：把模板边缘图按候选角度/尺度旋转后与搜索图边缘做相关，
        /// 返回的 row/column 是**模型参考点**在搜索图中的位置（与 find_shape_model 一致）。
        /// </summary>
        private static List<Match> TemplateSearch(Mat img, ShapeData s,
            double angleStart, double angleExtent, double scaleMin, double scaleMax,
            double minScore, int numMatches, double maxOverlap)
        {
            var res = new List<Match>();
            if (img == null || img.Empty() || s == null) return res;
            double refR, refC;
            Mat baseMap = ModelEdgeMap(s, out refR, out refC);
            if (baseMap == null || baseMap.Empty()) return res;

            var edges = new Mat(); Cv2.Canny(img, edges, 50, 150);
            try
            {
                List<double> angs = new List<double>();
                double extent = Math.Abs(angleExtent);
                if (extent < 1e-9) angs.Add(angleStart);
                else
                {
                    double step = s.AngleStep > 1e-9 ? s.AngleStep : Math.Max(0.5 * Math.PI / 180.0, extent / 24.0);
                    int cnt = Math.Min(240, (int)Math.Floor(extent / step));
                    for (int k = 0; k <= cnt; k++) angs.Add(angleStart + k * step);
                    if (angs.Count == 1) angs.Add(angleStart + angleExtent);
                }
                List<double> scales = new List<double>();
                if (scaleMax - scaleMin < 1e-9) scales.Add(scaleMin);
                else for (int k = 0; k <= 4; k++) scales.Add(scaleMin + (scaleMax - scaleMin) * k / 4.0);

                double bestAngle = double.NaN, bestScale = 1;
                foreach (double sc in scales)
                    foreach (double ang in angs)
                    {
                        var hit = MatchOnce(edges, baseMap, refR, refC, ang, sc, minScore);
                        if (hit.Count > 0 && (double.IsNaN(bestAngle) || hit[0].Score > BestScore(res)))
                        { bestAngle = ang; bestScale = sc; }
                        res.AddRange(hit);
                    }
                // 细化：在最佳角度附近再按 1/4 步长搜一遍（原版 的金字塔细化等效）
                if (!double.IsNaN(bestAngle) && extent >= 1e-9)
                {
                    double step = Math.Max(0.25 * Math.PI / 180.0, extent / 96.0);
                    for (int k = -3; k <= 3; k++)
                        res.AddRange(MatchOnce(edges, baseMap, refR, refC, bestAngle + k * step, bestScale, minScore));
                }
            }
            finally { edges.Dispose(); }

            res.Sort((a, b) => b.Score.CompareTo(a.Score));
            var outp = new List<Match>();
            double tplSize = Math.Max(baseMap.Width, baseMap.Height);
            double radius = Math.Max(4.0, tplSize * Math.Min(1.0, Math.Max(0.0, maxOverlap)) / 2.0);
            foreach (var m in res)
            {
                bool overlap = false;
                foreach (var o in outp) if (DistPP(m.Row, m.Col, o.Row, o.Col) < radius) { overlap = true; break; }
                if (overlap) continue;
                outp.Add(m);
                if (outp.Count >= numMatches) break;
            }
            return outp;
        }
        private static double BestScore(List<Match> l)
        {
            double b = double.MinValue; foreach (var m in l) if (m.Score > b) b = m.Score; return b;
        }
        /// <summary>单一角度/尺度下的模板相关，返回按得分排序的候选。</summary>
        private static List<Match> MatchOnce(Mat edges, Mat baseMap, double refR, double refC,
            double ang, double scale, double minScore)
        {
            var res = new List<Match>();
            Mat t = null; double rM = refR, cM = refC;
            try
            {
                bool identity = Math.Abs(ang) < 1e-9 && Math.Abs(scale - 1) < 1e-9;
                if (identity) t = baseMap;
                else
                {
                    var center = new Point2f((float)refC, (float)refR);   // OpenCV 的点是 (x=col, y=row)
                    using (Mat rot = Cv2.GetRotationMatrix2D(center, ang * 180.0 / Math.PI, scale))
                    {
                        // 旋转后扩画布，避免模板被裁掉（并记录坐标系平移量）
                        double[] xs = { 0, 0, baseMap.Width, baseMap.Width };
                        double[] ys = { 0, baseMap.Height, 0, baseMap.Height };
                        double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
                        for (int i = 0; i < 4; i++)
                        {
                            double x = rot.At<double>(0, 0) * xs[i] + rot.At<double>(0, 1) * ys[i] + rot.At<double>(0, 2);
                            double y = rot.At<double>(1, 0) * xs[i] + rot.At<double>(1, 1) * ys[i] + rot.At<double>(1, 2);
                            if (x < minX) minX = x; if (x > maxX) maxX = x;
                            if (y < minY) minY = y; if (y > maxY) maxY = y;
                        }
                        double ox = minX < 0 ? -minX : 0, oy = minY < 0 ? -minY : 0;
                        using (Mat shifted = rot.Clone())
                        {
                            shifted.Set<double>(0, 2, rot.At<double>(0, 2) + ox);
                            shifted.Set<double>(1, 2, rot.At<double>(1, 2) + oy);
                            int nw = (int)Math.Ceiling(maxX + ox) + 1, nh = (int)Math.Ceiling(maxY + oy) + 1;
                            t = new Mat();
                            Cv2.WarpAffine(baseMap, t, shifted, new Size(Math.Max(3, nw), Math.Max(3, nh)));
                            // 参考点在旋转模板图中的位置
                            rM = rot.At<double>(1, 0) * refC + rot.At<double>(1, 1) * refR + rot.At<double>(1, 2) + oy;
                            cM = rot.At<double>(0, 0) * refC + rot.At<double>(0, 1) * refR + rot.At<double>(0, 2) + ox;
                        }
                    }
                }
                if (t.Width > edges.Width || t.Height > edges.Height) return res;
                using (var r = new Mat())
                {
                    Cv2.MatchTemplate(edges, t, r, TemplateMatchModes.CCoeffNormed);
                    for (int m = 0; m < 2; m++)
                    {
                        double mn, mx; Point lo, hi;
                        Cv2.MinMaxLoc(r, out mn, out mx, out lo, out hi);
                        if (mx < minScore) break;
                        res.Add(new Match { Score = mx, Row = hi.Y + rM, Col = hi.X + cM, Angle = ang, Scale = scale });
                        int rad = Math.Max(3, Math.Min(t.Width, t.Height) / 4);
                        int x0 = Math.Max(0, hi.X - rad), y0 = Math.Max(0, hi.Y - rad);
                        int x1 = Math.Min(r.Width - 1, hi.X + rad), y1 = Math.Min(r.Height - 1, hi.Y + rad);
                        if (x1 >= x0 && y1 >= y0)
                            using (Mat sub = new Mat(r, new Rect(x0, y0, x1 - x0 + 1, y1 - y0 + 1)))
                                sub.SetTo(new Scalar(-1));
                    }
                }
            }
            finally { if (t != null && !ReferenceEquals(t, baseMap)) t.Dispose(); }
            return res;
        }
        private class Match { public double Score, Row, Col, Angle, Scale; public long Model; }
        /// <summary>
        /// NCC（归一化互相关）模板匹配，对应 原版 的 find_ncc_model。
        /// 与形状匹配不同，NCC 直接使用灰度纹理做 CCoeffNormed 相关，对纹理区域（Mark、字符、图案）更稳定。
        /// 返回坐标为模型中心（row/column），角度单位为弧度。
        /// </summary>
        private static List<Match> NccSearch(Mat img, Mat templ, double angleStart, double angleExtent,
            double angleStep, double minScore, int numMatches, double maxOverlap)
        {
            var res = new List<Match>();
            if (img == null || img.Empty() || templ == null || templ.Empty()) return res;
            double extent = Math.Abs(angleExtent);
            double step = Math.Abs(angleStep) > 1e-6 ? Math.Abs(angleStep) : Math.PI / 180.0;
            // 候选角：按模型角度步长在搜索区间内采样；搜索区间覆盖 0 时必须包含 0（模型基准角），
            // 否则 ±小角度区间只会采样到旋转模板，把本该满分的匹配拉低。
            List<double> cand = new List<double>();
            if (extent < 1e-6) cand.Add(angleStart);
            else
            {
                int cnt = (int)Math.Floor(extent / step);
                if (cnt > 720) cnt = 720;
                for (int k = 0; k <= cnt; k++) cand.Add(angleStart + k * step);
                if (cand.Count == 1) cand.Add(angleStart + extent);
                if (angleStart <= 0 && angleStart + extent >= 0 && !cand.Exists(a => Math.Abs(a) < 1e-9)) cand.Add(0.0);
            }
            Point2f center = new Point2f((templ.Width - 1) / 2.0f, (templ.Height - 1) / 2.0f);
            for (int i = 0; i < cand.Count; i++)
            {
                double ang = cand[i];
                Mat t = null;
                try
                {
                    if (Math.Abs(ang) < 1e-9) t = templ;
                    else
                    {
                        t = new Mat();
                        using (Mat rot = Cv2.GetRotationMatrix2D(center, ang * 180.0 / Math.PI, 1.0))
                            Cv2.WarpAffine(templ, t, rot, new Size(templ.Width, templ.Height));
                    }
                    if (t.Width > img.Width || t.Height > img.Height) continue;
                    using (Mat r = new Mat())
                    {
                        Cv2.MatchTemplate(img, t, r, TemplateMatchModes.CCoeffNormed);
                        int k = Math.Max(1, Math.Min(4, numMatches));
                        for (int m = 0; m < k; m++)
                        {
                            double mn, mx; Point lo, hi;
                            Cv2.MinMaxLoc(r, out mn, out mx, out lo, out hi);
                            if (mx < minScore) break;
                            res.Add(new Match
                            {
                                Score = mx,
                                Row = hi.Y + t.Height / 2.0,
                                Col = hi.X + t.Width / 2.0,
                                Angle = ang
                            });
                            // 抑制当前角度内的邻近极大值（用矩形置负，避免对 CV_32F 做图形绘制）
                            int rad = Math.Max(3, Math.Min(t.Width, t.Height) / 4);
                            int x0 = Math.Max(0, hi.X - rad), y0 = Math.Max(0, hi.Y - rad);
                            int x1 = Math.Min(r.Width - 1, hi.X + rad), y1 = Math.Min(r.Height - 1, hi.Y + rad);
                            if (x1 >= x0 && y1 >= y0)
                                using (Mat sub = new Mat(r, new Rect(x0, y0, x1 - x0 + 1, y1 - y0 + 1)))
                                    sub.SetTo(new Scalar(-1));
                        }
                    }
                }
                finally
                {
                    if (t != null && !ReferenceEquals(t, templ)) t.Dispose();
                }
            }
            res.Sort((a, b) => b.Score.CompareTo(a.Score));
            var outp = new List<Match>();
            double mo = Math.Min(1.0, Math.Max(0.0, maxOverlap));
            double radius = Math.Max(4.0, Math.Max(templ.Width, templ.Height) * mo / 2.0);
            foreach (var m in res)
            {
                bool overlap = false;
                foreach (var o in outp) if (DistPP(m.Row, m.Col, o.Row, o.Col) < radius) { overlap = true; break; }
                if (overlap) continue;
                outp.Add(m);
                if (outp.Count >= numMatches) break;
            }
            return outp;
        }
        private static Point2d ScanEdge(Mat img, Point2d p, Point2d dirNormal, int halfLen, double sigma, double threshold)
        {
            var hits = ScanEdges(img, p, dirNormal, new Point2d(-dirNormal.Y, dirNormal.X), halfLen, sigma, threshold, "all", "all");
            if (hits.Count == 0) return p;
            // 单边场景：取离名义位置最近的一条边缘
            Point2d best = hits[0]; double bestD = DistPP(hits[0].X, hits[0].Y, p.X, p.Y);
            for (int i = 1; i < hits.Count; i++)
            {
                double d = DistPP(hits[i].X, hits[i].Y, p.X, p.Y);
                if (d < bestD) { bestD = d; best = hits[i]; }
            }
            return best;
        }
        private struct EdgeHit { public Point2d Point; public double Amplitude; }
        /// <summary>
        /// 完整的 1D 边缘检测内核（对齐 原版 measure_pos / measure_pairs 的语义）：
        ///  - 沿法向按 0.5 像素步长采样，band 方向（与法向垂直）取平均，抑制噪声；
        ///  - 高斯平滑后中心差分求导（sigma 单位：像素）；
        ///  - 非极大值抑制，抛物线插值得到亚像素位置；
        ///  - transition 过滤（positive/negative/all，含 *_strongest）与 select 过滤（first/last/all）。
        /// </summary>
        private static List<Point2d> ScanEdges(Mat img, Point2d p, Point2d dirNormal, Point2d dirBand,
            double halfLen, double sigma, double threshold, string transition, string select)
        {
            var res = new List<Point2d>();
            if (img == null || img.Empty()) return res;
            const double step = 0.5;
            double half = Math.Max(1.0, halfLen);
            int n = (int)Math.Ceiling(2 * half / step) + 1;
            if (n < 5) n = 5;
            int bandSteps = 1;   // band 平均的采样数（沿 dirBand 方向，仅用于降噪）
            var prof = new double[n];
            for (int i = 0; i < n; i++)
            {
                double t = -half + i * step;
                double sum = 0; int cnt = 0;
                for (int b = -bandSteps; b <= bandSteps; b++)
                {
                    double rr = p.X + dirNormal.X * t + dirBand.X * b;
                    double cc = p.Y + dirNormal.Y * t + dirBand.Y * b;
                    int ir = (int)Math.Round(rr), ic = (int)Math.Round(cc);
                    if (ir >= 0 && ic >= 0 && ir < img.Height && ic < img.Width) { sum += GB(img, ir, ic); cnt++; }
                }
                prof[i] = cnt > 0 ? sum / cnt : 0;
            }
            // 高斯平滑
            double ss = Math.Max(0.3, sigma);
            int rad = Math.Max(1, (int)Math.Ceiling(3 * ss / step));
            var ker = new double[2 * rad + 1]; double ks = 0;
            for (int i = -rad; i <= rad; i++) { double v = Math.Exp(-(i * step) * (i * step) / (2 * ss * ss)); ker[i + rad] = v; ks += v; }
            for (int i = 0; i < ker.Length; i++) ker[i] /= ks;
            var sm = new double[n];
            for (int i = 0; i < n; i++)
            {
                double s = 0;
                for (int k = -rad; k <= rad; k++) s += prof[Math.Max(0, Math.Min(n - 1, i + k))] * ker[k + rad];
                sm[i] = s;
            }
            // 导数 + NMS + 亚像素
            var cand = new List<Point2d>(); var amp = new List<double>();
            for (int i = 1; i < n - 1; i++)
            {
                double dl = (sm[i] - sm[i - 1]) / step, dr = (sm[i + 1] - sm[i]) / step;
                double d = 0.5 * (dl + dr);
                if (Math.Abs(d) < threshold) continue;
                double dprev = i >= 2 ? (sm[i - 1] - sm[i - 2]) / step : dl;
                double dnext = i + 2 < n ? (sm[i + 2] - sm[i + 1]) / step : dr;
                if (Math.Abs(d) < Math.Abs(dprev) || Math.Abs(d) < Math.Abs(dnext)) continue;
                double denom = dprev - 2 * d + dnext;
                double off = Math.Abs(denom) > 1e-12 ? 0.5 * (dprev - dnext) / denom : 0.0;
                if (off > 1) off = 1; else if (off < -1) off = -1;
                double t = -half + i * step + off * step;
                cand.Add(new Point2d(p.X + dirNormal.X * t, p.Y + dirNormal.Y * t));
                amp.Add(d);
            }
            // 极性过滤
            string tr = (transition ?? "all").Trim().ToLowerInvariant();
            bool strongest = tr.EndsWith("_strongest");
            if (strongest) tr = tr.Substring(0, tr.Length - "_strongest".Length);
            var keep = new List<int>();
            for (int i = 0; i < cand.Count; i++)
            {
                if (tr == "positive" && amp[i] < 0) continue;
                if (tr == "negative" && amp[i] > 0) continue;
                keep.Add(i);
            }
            if (strongest && keep.Count > 1)
            {
                int bp = -1, bn = -1;
                foreach (int i in keep)
                {
                    if (amp[i] > 0 && (bp < 0 || amp[i] > amp[bp])) bp = i;
                    if (amp[i] < 0 && (bn < 0 || amp[i] < amp[bn])) bn = i;
                }
                keep.Clear();
                if (tr == "positive") { if (bp >= 0) keep.Add(bp); }
                else if (tr == "negative") { if (bn >= 0) keep.Add(bn); }
                else { if (bp >= 0) keep.Add(bp); if (bn >= 0) keep.Add(bn); keep.Sort(); }
            }
            // 合并相邻的重复极大值：一条灰度台阶在平滑后可能给出两个相邻极值点，
            // 原版 的 measure 每个过渡只返回一个亚像素边缘，这里按 2 像素内取强者。
            if (keep.Count > 1)
            {
                keep.Sort();
                var merged = new List<int>();
                foreach (int i in keep)
                {
                    if (merged.Count > 0)
                    {
                        int last = merged[merged.Count - 1];
                        if (DistPP(cand[i].X, cand[i].Y, cand[last].X, cand[last].Y) < 2.0)
                        {
                            if (Math.Abs(amp[i]) > Math.Abs(amp[last])) merged[merged.Count - 1] = i;
                            continue;
                        }
                    }
                    merged.Add(i);
                }
                keep = merged;
            }
            string sel = (select ?? "all").Trim().ToLowerInvariant();
            if (sel == "first" && keep.Count > 1) keep = new List<int> { keep[0] };
            else if (sel == "last" && keep.Count > 1) keep = new List<int> { keep[keep.Count - 1] };
            foreach (int i in keep) res.Add(cand[i]);
            return res;
        }
        /// <summary>最小二乘直线拟合，返回线段两端点（沿主方向投影的极值点）。</summary>
        private static double[] FitLineSeg(List<Point2d> pts)
        {
            double rb, cb, re, ce, nr, nc, dd;
            FitLine(pts, out rb, out cb, out re, out ce, out nr, out nc, out dd);
            return new double[] { rb, cb, re, ce };
        }
        /// <summary>椭圆拟合（OpenCV fitEllipse），输出 原版 ellipse 参数：row, column, phi, radius1, radius2。</summary>
        private static void FitEllipse(List<Point2d> pts, out double row, out double col,
            out double phi, out double radius1, out double radius2)
        {
            row = col = phi = 0; radius1 = radius2 = 0;
            if (pts == null || pts.Count < 5) return;
            var ps = pts.Select(p => new Point2f((float)p.Y, (float)p.X)).ToArray();
            var re = Cv2.FitEllipse(ps);
            row = re.Center.Y; col = re.Center.X;
            phi = re.Angle * Math.PI / 180.0;
            radius1 = re.Size.Width / 2.0; radius2 = re.Size.Height / 2.0;
        }
        #endregion


        #region ---------------- 补充辅助 ----------------
        private static double D0At(double[] a, int i) { return a != null && i >= 0 && i < a.Length ? a[i] : 0; }
        private static void CopyBytesToMat(Mat m, byte[] buf)
        {
            IntPtr dst = MatPtr(m);
            if (dst != IntPtr.Zero) Marshal.Copy(buf, 0, dst, Math.Min(buf.Length, m.Width * m.Height * m.Channels()));
        }
        private static double[,] Mul(double[,] a, double[,] b)
        {
            var r = new double[3, 3];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++)
                for (int k = 0; k < 3; k++) r[i, j] += a[i, k] * b[k, j];
            return r;
        }
        private static List<Point2d> LinePts(double r1, double c1, double r2, double c2)
        {
            var list = new List<Point2d>();
            int n = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(r2 - r1), Math.Abs(c2 - c1))));
            for (int i = 0; i <= n; i++) list.Add(new Point2d(r1 + (r2 - r1) * i / n, c1 + (c2 - c1) * i / n));
            return list;
        }
        private static Mat PtsToMask(List<Point2d> pts)
        {
            if (pts == null || pts.Count == 0) return new Mat(1, 1, MatType.CV_8UC1, new Scalar(0));
            double mr = pts.Max(p => p.X), mc = pts.Max(p => p.Y);
            var m = new Mat((int)Math.Ceiling(mr) + 2, (int)Math.Ceiling(mc) + 2, MatType.CV_8UC1, new Scalar(0));
            foreach (var p in pts) { int r = (int)Math.Round(p.X), c = (int)Math.Round(p.Y); if (r >= 0 && c >= 0 && r < m.Height && c < m.Width) SB(m, r, c, 255); }
            return m;
        }
        private static Mat ContourToMask(List<Point2d[]> cs)
        {
            var pts = new List<Point2d>(); foreach (var c in cs) pts.AddRange(c);
            return PtsToMask(pts);
        }
        private static int PixBytes(Mat m)
        {
            if (m == null) return 1;
            var t = m.Type();
            if (t == MatType.CV_64FC1 || t == MatType.CV_64FC2 || t == MatType.CV_64FC3) return 8 * m.Channels();
            if (t == MatType.CV_32FC1 || t == MatType.CV_32SC1) return 4 * m.Channels();
            if (t == MatType.CV_16UC1 || t == MatType.CV_16SC1) return 2 * m.Channels();
            return m.Channels();
        }
        private static long PixOff(Mat m, int r, int c)
        {
            return (long)r * m.Cols * PixBytes(m) + (long)c * PixBytes(m);
        }
        private static Point2d[] NZ(Mat mask)
        {
            var result = new List<Point2d>();
            if (mask == null || mask.Empty()) return result.ToArray();
            using (var nz = new Mat())
            {
                Cv2.FindNonZero(mask, nz);   // 返回 N×1、CV_32SC2 的点集
                // 注意：必须按 Vec2i 读取。用 At<int>(i,1) 会因 At<T>(row,col) 把通道数乘进偏移，
                // 实际读到的是下一个点的 x（越界读），导致包围盒/坐标随机错乱。
                int n = nz.Total() > int.MaxValue ? 0 : (int)nz.Total();
                for (int i = 0; i < n; i++)
                {
                    Vec2i p = nz.At<Vec2i>(i);
                    result.Add(new Point2d(p.Item1, p.Item0));   // X=row(Y), Y=column(X)
                }
            }
            return result.ToArray();
        }
        private static byte GB(Mat m, int r, int c)
        {
            if (m == null || m.Data == IntPtr.Zero || r < 0 || c < 0 || r >= m.Rows || c >= m.Cols) return 0;
            return Marshal.ReadByte(new IntPtr(m.Data.ToInt64() + PixOff(m, r, c)));
        }
        private static void SB(Mat m, int r, int c, byte v)
        {
            if (m == null || m.Data == IntPtr.Zero || r < 0 || c < 0 || r >= m.Rows || c >= m.Cols) return;
            Marshal.WriteByte(new IntPtr(m.Data.ToInt64() + PixOff(m, r, c)), v);
        }
        private static double GD(Mat m, int r, int c)
        {
            if (m == null || m.Data == IntPtr.Zero) return 0;
            var buf = new byte[8];
            Marshal.Copy(new IntPtr(m.Data.ToInt64() + PixOff(m, r, c)), buf, 0, 8);
            return BitConverter.ToDouble(buf, 0);
        }
        private static void SD(Mat m, int r, int c, double v)
        {
            if (m == null || m.Data == IntPtr.Zero) return;
            var buf = BitConverter.GetBytes(v);
            Marshal.Copy(buf, 0, new IntPtr(m.Data.ToInt64() + PixOff(m, r, c)), 8);
        }
        private static byte[] MatBytes(Mat m)
        {
            if (m == null || m.Empty()) return new byte[0];
            Mat c = m.IsContinuous() ? m : m.Clone();
            try
            {
                int need = (int)(c.Step() * c.Rows);
                if (need <= 0) need = c.Rows * c.Cols * c.ElemSize();
                if (need <= 0) return new byte[0];
                var buf = new byte[need];
                Marshal.Copy(c.Data, buf, 0, need);
                return buf;
            }
            catch { return new byte[0]; }
            finally { if (!ReferenceEquals(c, m)) c.Dispose(); }
        }
        /// <summary>把区域 mask 补齐到统一画布（原版 区域共用图像坐标系）。</summary>
        private static Mat PadCanvas(Mat src, int h, int w)
        {
            if (src == null || src.Empty()) return new Mat(h, w, MatType.CV_8UC1, new Scalar(0));
            if (src.Rows == h && src.Cols == w) return src.Clone();
            var dst = new Mat(h, w, src.Type(), new Scalar(0));
            int ch = Math.Min(h, src.Rows), cw = Math.Min(w, src.Cols);
            using (var roi = new Mat(dst, new Rect(0, 0, cw, ch)))
            using (var sroi = new Mat(src, new Rect(0, 0, cw, ch)))
                sroi.CopyTo(roi);
            return dst;
        }
        private static CvTuple CvDraw(string s) { return CvS(new[] { s ?? "margin" }); }
        /// <summary>
        /// 从 measure 句柄取出几何参数，构造 CvMeasure，复用卡尺内核（单一实现）。
        /// </summary>
        private static CvMeasure MeasureFrom(OpenCvDotNet.CvTuple measureHandle)
        {
            var md = CvData<MeasureData>(measureHandle);
            if (md == null) return null;
            var mea = new CvMeasure();
            mea.GenMeasureRectangle2(md.Row, md.Column, md.Phi, md.Length1, md.Length2,
                                     Math.Max(1, md.Width), Math.Max(1, md.Height),
                                     md.Interpolation ?? "nearest_neighbor");
            return mea;
        }
        #endregion

        #region ---------------- 公开算子 ----------------
        public static void AccessChannel(OpenCvDotNet.CvObject multiChannelImage, out OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple channel) {
            int ch = I0(channel); if (ch < 1) ch = 1;
            var src = M(multiChannelImage); Mat dst;
            if (src.Channels() <= 1) dst = src.Clone();
            else { Mat[] mv; Cv2.Split(src, out mv); dst = mv[Math.Min(ch - 1, mv.Length - 1)].Clone(); }
            image = NewImg(dst);
        }
        public static void AddMetrologyObjectEllipseMeasure(OpenCvDotNet.CvTuple metrologyHandle, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple radius1, OpenCvDotNet.CvTuple radius2, OpenCvDotNet.CvTuple measureLength1, OpenCvDotNet.CvTuple measureLength2, OpenCvDotNet.CvTuple measureSigma, OpenCvDotNet.CvTuple measureThreshold, OpenCvDotNet.CvTuple genParamName, OpenCvDotNet.CvTuple genParamValue, out OpenCvDotNet.CvTuple index) {
            var md = CvData<MetData>(metrologyHandle) ?? new MetData();
            var o = new MetObject(); o.Shape = "ellipse";
            o.P = new double[] { D0(row), D0(column), D0(phi), D0(radius1), D0(radius2) };
            o.MeasureLength1 = D0(measureLength1, 20); o.MeasureLength2 = D0(measureLength2, 3);
            o.MeasureSigma = D0(measureSigma, 1); o.MeasureThreshold = D0(measureThreshold, 30);
            ApplyMetParams(o, genParamName, genParamValue);
            md.Objects.Add(o); Handles[Hid(metrologyHandle)] = md; index = H1(md.Objects.Count - 1);
        }
        public static void AddMetrologyObjectGeneric(OpenCvDotNet.CvTuple metrologyHandle, OpenCvDotNet.CvTuple shape, OpenCvDotNet.CvTuple shapeParam, OpenCvDotNet.CvTuple measureLength1, OpenCvDotNet.CvTuple measureLength2, OpenCvDotNet.CvTuple measureSigma, OpenCvDotNet.CvTuple measureThreshold, OpenCvDotNet.CvTuple genParamName, OpenCvDotNet.CvTuple genParamValue, out OpenCvDotNet.CvTuple index) {
            var md = CvData<MetData>(metrologyHandle) ?? new MetData();
            var o = new MetObject(); o.Shape = S0(shape, "rectangle2");
            double[] p = TD(shapeParam); if (p.Length > 5) Array.Resize(ref p, 5); o.P = p;
            o.MeasureLength1 = D0(measureLength1, 20); o.MeasureLength2 = D0(measureLength2, 3);
            o.MeasureSigma = D0(measureSigma, 1); o.MeasureThreshold = D0(measureThreshold, 30);
            ApplyMetParams(o, genParamName, genParamValue);
            md.Objects.Add(o); Handles[Hid(metrologyHandle)] = md; index = H1(md.Objects.Count - 1);
        }
        public static void AddMetrologyObjectRectangle2Measure(OpenCvDotNet.CvTuple metrologyHandle, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple length1, OpenCvDotNet.CvTuple length2, OpenCvDotNet.CvTuple measureLength1, OpenCvDotNet.CvTuple measureLength2, OpenCvDotNet.CvTuple measureSigma, OpenCvDotNet.CvTuple measureThreshold, OpenCvDotNet.CvTuple genParamName, OpenCvDotNet.CvTuple genParamValue, out OpenCvDotNet.CvTuple index) {
            var md = CvData<MetData>(metrologyHandle) ?? new MetData();
            var o = new MetObject(); o.Shape = "rectangle2";
            o.P = new double[] { D0(row), D0(column), D0(phi), D0(length1), D0(length2) };
            o.MeasureLength1 = D0(measureLength1, 20); o.MeasureLength2 = D0(measureLength2, 3);
            o.MeasureSigma = D0(measureSigma, 1); o.MeasureThreshold = D0(measureThreshold, 30);
            ApplyMetParams(o, genParamName, genParamValue);
            md.Objects.Add(o); Handles[Hid(metrologyHandle)] = md; index = H1(md.Objects.Count - 1);
        }
        public static void AffineTransContourXld(OpenCvDotNet.CvObject contours, out OpenCvDotNet.CvObject contoursAffineTrans, OpenCvDotNet.CvTuple homMat2D) {
            var m = CvM(homMat2D); var cs = new List<Point2d[]>();
            foreach (var c in Xld(contours))
            { var q = new Point2d[c.Length]; for (int i = 0; i < c.Length; i++) { var t = ApplyH(m, c[i].X, c[i].Y); q[i] = new Point2d(t[0], t[1]); } cs.Add(q); }
            contoursAffineTrans = NewXld(cs);
        }
        public static void AffineTransPoint2d(OpenCvDotNet.CvTuple homMat2D, OpenCvDotNet.CvTuple px, OpenCvDotNet.CvTuple py, out OpenCvDotNet.CvTuple qx, out OpenCvDotNet.CvTuple qy) {
            var m = CvM(homMat2D); double[] p = TD(px), q = TD(py);
            var rr = new double[Math.Max(p.Length, q.Length)]; var cc = new double[rr.Length];
            for (int i = 0; i < rr.Length; i++)
            { var a = ApplyH(m, i < p.Length ? p[i] : 0, i < q.Length ? q[i] : 0); rr[i] = a[0]; cc[i] = a[1]; }
            qx = CvD(rr); qy = CvD(cc);
        }
        public static void AffineTransRegion(OpenCvDotNet.CvObject region, out OpenCvDotNet.CvObject regionAffineTrans, OpenCvDotNet.CvTuple homMat2D, OpenCvDotNet.CvTuple interpolate) {
            var m = CvM(homMat2D); var src = Mask(M(region));
            if (src.Empty()) { regionAffineTrans = NewReg(src); return; }
            // 区域掩膜用"绝对坐标"存储（像素 (r,c) 即坐标 (r,c)），因此平移/旋转后必须扩画布，
            // 否则内容会被 dsize 裁掉（此前 +20/+50 平移后面积从 2827 掉到 311 就是这个原因）。
            double[] xs = { 0, 0, src.Width, src.Width }, ys = { 0, src.Height, 0, src.Height };
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var q = ApplyH(m, ys[i], xs[i]);       // q[0]=row', q[1]=col'
                if (q[1] < minX) minX = q[1]; if (q[1] > maxX) maxX = q[1];
                if (q[0] < minY) minY = q[0]; if (q[0] > maxY) maxY = q[0];
            }
            double shiftX = minX < 0 ? -minX : 0, shiftY = minY < 0 ? -minY : 0;
            int nw = (int)Math.Ceiling(Math.Max(src.Width, maxX + shiftX)) + 2;
            int nh = (int)Math.Ceiling(Math.Max(src.Height, maxY + shiftY)) + 2;
            var mm = new Mat(2, 3, MatType.CV_64FC1);
            // 原版: row' = h0*row + h1*col + h2, col' = h3*row + h4*col + h5
            // OpenCV WarpAffine: col' = a*col + b*row + c, row' = d*col + e*row + f
            double[] mv = { m[1, 1], m[1, 0], m[1, 2] + shiftX, m[0, 1], m[0, 0], m[0, 2] + shiftY };
            Marshal.Copy(mv, 0, mm.Data, 6);
            var dst = new Mat();
            Cv2.WarpAffine(src, dst, mm, new Size(nw, nh),
                           InterpolationFlags.Nearest, BorderTypes.Constant, new Scalar(0));
            regionAffineTrans = NewReg(dst);
        }
        public static void AngleLl(OpenCvDotNet.CvTuple rowA1, OpenCvDotNet.CvTuple columnA1, OpenCvDotNet.CvTuple rowA2, OpenCvDotNet.CvTuple columnA2, OpenCvDotNet.CvTuple rowB1, OpenCvDotNet.CvTuple columnB1, OpenCvDotNet.CvTuple rowB2, OpenCvDotNet.CvTuple columnB2, out OpenCvDotNet.CvTuple angle) {
            double a1 = Math.Atan2(D0(rowA2) - D0(rowA1), D0(columnA2) - D0(columnA1));
            double a2 = Math.Atan2(D0(rowB2) - D0(rowB1), D0(columnB2) - D0(columnB1));
            double d = a1 - a2; while (d > Math.PI) d -= Math.PI; while (d < -Math.PI) d += Math.PI;
            angle = H1(d);
        }
        public static void AngleLx(OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2, out OpenCvDotNet.CvTuple angle) {
            angle = H1(Math.Atan2(D0(row2) - D0(row1), D0(column2) - D0(column1)));
        }
        public static void ApplyMetrologyModel(OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple metrologyHandle) {
            var md = CvData<MetData>(metrologyHandle); if (md == null) return;
            Mat img = null;
            try
            {
                img = Gray(M(image));
                if (img == null || img.Empty()) return;
                foreach (var o in md.Objects) MetApply(img, o);
            }
            finally { if (img != null) img.Dispose(); }
        }
        /// <summary>
        /// 二维计量：沿名义几何放置多组 1D 卡尺，收集边缘点后按形状做最小二乘拟合。
        /// 这一步是 MeasRect2/MeasCircle/MeasLine 这些插件的结果来源，必须真正算出 Fitted，
        /// 否则 get_metrology_object_result 只能返回空元组。
        /// </summary>
        private static void MetApply(Mat img, MetObject o)
        {
            o.Corners.Clear(); o.ResultContour.Clear(); o.HasResult = false; o.Fitted = null;
            string shape = (o.Shape ?? "rectangle2").Trim().ToLowerInvariant();
            if (shape.StartsWith("rect")) MetApplyRectangle2(img, o);
            else if (shape.StartsWith("line")) MetApplyLine(img, o);
            else if (shape.StartsWith("circle")) MetApplyCircle(img, o);
            else if (shape.StartsWith("ellipse")) MetApplyEllipse(img, o);
        }

        /// <summary>沿一条名义边放置卡尺，返回该边上的边缘点（行/列）。</summary>
        private static List<Point2d> MetScanEdge(Mat img, MetObject o, Point2d start, Point2d along,
            Point2d normal, double halfLen)
        {
            var res = new List<Point2d>();
            double spacing = o.MeasureDistance > 1e-6 ? o.MeasureDistance
                            : (o.NumMeasures > 0 ? 2 * halfLen / o.NumMeasures : 11.0);
            if (spacing < 2) spacing = 2;
            int n = o.NumMeasures > 0 ? o.NumMeasures : Math.Max(1, (int)Math.Floor(2 * halfLen / spacing));
            if (n < 1) n = 1;
            double usable = 2 * halfLen - spacing;
            if (usable < 0) usable = 0;
            for (int i = 0; i < n; i++)
            {
                double t = n == 1 ? 0 : -usable / 2 + usable * i / (n - 1);
                var p = new Point2d(start.X + t * along.X, start.Y + t * along.Y);
                var hits = ScanEdges(img, p, normal, along, o.MeasureLength1, o.MeasureSigma,
                                     o.MeasureThreshold, o.Transition, o.Select);
                res.AddRange(hits);
            }
            return res;
        }

        private static void MetApplyRectangle2(Mat img, MetObject o)
        {
            double[] p = o.P; if (p == null || p.Length < 5) return;
            double r = p[0], c = p[1], phi = p[2], l1 = p[3], l2 = p[4];
            double sn = Math.Sin(phi), cs = Math.Cos(phi);
            // 原版 rectangle2：P(t1,t2) = (r + t1*sin + t2*cos, c + t1*cos - t2*sin)
            var u = new Point2d(sn, cs);        // t1 方向（length1）
            var v = new Point2d(cs, -sn);       // t2 方向（length2）
            var centers = new Point2d[4];
            var alongs = new Point2d[4];
            var normals = new Point2d[4];
            double[] halfs = new double[4];
            centers[0] = new Point2d(r - l2 * v.X, c - l2 * v.Y); alongs[0] = u; normals[0] = new Point2d(-v.X, -v.Y); halfs[0] = l1;
            centers[1] = new Point2d(r + l2 * v.X, c + l2 * v.Y); alongs[1] = u; normals[1] = v; halfs[1] = l1;
            centers[2] = new Point2d(r - l1 * u.X, c - l1 * u.Y); alongs[2] = v; normals[2] = new Point2d(-u.X, -u.Y); halfs[2] = l2;
            centers[3] = new Point2d(r + l1 * u.X, c + l1 * u.Y); alongs[3] = v; normals[3] = u; halfs[3] = l2;

            var lines = new double[4][];   // 每条边拟合出来的直线 {rowBegin, colBegin, rowEnd, colEnd}
            for (int i = 0; i < 4; i++)
            {
                var pts = MetScanEdge(img, o, centers[i], alongs[i], normals[i], halfs[i]);
                if (pts.Count > 0) o.Corners.Add(pts.ToArray());
                lines[i] = pts.Count >= 2 ? FitLineSeg(pts) : null;
            }

            // 用四条边求中心/角度/半长；某条边点不足时退回名义值
            double newL1 = l1, newL2 = l2, newPhi = phi, nr = r, nc = c;
            bool hasL1 = lines[2] != null && lines[3] != null;
            bool hasL2 = lines[0] != null && lines[1] != null;
            if (hasL1 || hasL2)
            {
                // 边 0/1 沿 u（length1 方向）走，边 2/3 沿 v（length2 方向）走。
                // phi 必须取自"沿 u 走"的那一对边；若它们缺失，用 v 方向的边减 90°。
                double ang;
                if (hasL2)
                {
                    double dr0 = lines[0][2] - lines[0][0], dc0 = lines[0][3] - lines[0][1];
                    ang = Math.Atan2(dr0, dc0);
                }
                else
                {
                    double dr2 = lines[2][2] - lines[2][0], dc2 = lines[2][3] - lines[2][1];
                    ang = Math.Atan2(dr2, dc2) - Math.PI / 2.0;
                }
                // 统一到与名义 phi 最接近的等价角（±pi 翻转不影响几何，但会影响后续标定语义）
                while (ang - phi > Math.PI / 2) ang -= Math.PI;
                while (phi - ang > Math.PI / 2) ang += Math.PI;
                newPhi = ang;

                double su = Math.Sin(newPhi), cu = Math.Cos(newPhi);
                if (hasL1)
                {
                    // 边 2/3 沿 v 走，其法向为"垂直于 v"的方向 = u 的负向
                    var nV = new Point2d(-su, -cu);
                    double d2 = LineDist(lines[2], nV), d3 = LineDist(lines[3], nV);
                    newL1 = Math.Abs(d3 - d2) / 2.0;
                }
                if (hasL2)
                {
                    // 边 0/1 沿 u 走，其法向 = v 方向
                    var nU = new Point2d(cu, -su);
                    double d0 = LineDist(lines[0], nU), d1 = LineDist(lines[1], nU);
                    newL2 = Math.Abs(d1 - d0) / 2.0;
                }
                // 中心：四条边（缺则用名义补）的交点均值
                var l0 = lines[0] ?? NominalLine(centers[0], alongs[0], halfs[0]);
                var l1s = lines[1] ?? NominalLine(centers[1], alongs[1], halfs[1]);
                var l2s = lines[2] ?? NominalLine(centers[2], alongs[2], halfs[2]);
                var l3s = lines[3] ?? NominalLine(centers[3], alongs[3], halfs[3]);
                var corners = new List<Point2d>();
                Point2d q;
                if (Intersect(l0, l2s, out q)) corners.Add(q);
                if (Intersect(l0, l3s, out q)) corners.Add(q);
                if (Intersect(l1s, l2s, out q)) corners.Add(q);
                if (Intersect(l1s, l3s, out q)) corners.Add(q);
                if (corners.Count > 0)
                {
                    double sr = 0, sc = 0; foreach (var cp in corners) { sr += cp.X; sc += cp.Y; }
                    nr = sr / corners.Count; nc = sc / corners.Count;
                    double psu = Math.Sin(newPhi), pcu = Math.Cos(newPhi);
                    var pU = new Point2d(psu, pcu);       // length1 方向
                    var pV = new Point2d(pcu, -psu);      // length2 方向
                    var poly = new List<Point2d>
                    {
                        new Point2d(nr - newL2*pV.X - newL1*pU.X, nc - newL2*pV.Y - newL1*pU.Y),
                        new Point2d(nr - newL2*pV.X + newL1*pU.X, nc - newL2*pV.Y + newL1*pU.Y),
                        new Point2d(nr + newL2*pV.X + newL1*pU.X, nc + newL2*pV.Y + newL1*pU.Y),
                        new Point2d(nr + newL2*pV.X - newL1*pU.X, nc + newL2*pV.Y - newL1*pU.Y),
                        new Point2d(nr - newL2*pV.X - newL1*pU.X, nc - newL2*pV.Y - newL1*pU.Y)
                    };
                    o.ResultContour.Add(poly.ToArray());
                }
            }
            o.Fitted = new double[] { nr, nc, newPhi, newL1, newL2 };
            o.HasResult = true;
        }

        private static void MetApplyLine(Mat img, MetObject o)
        {
            double[] p = o.P; if (p == null || p.Length < 4) return;
            double r1 = p[0], c1 = p[1], r2 = p[2], c2 = p[3];
            double dr = r2 - r1, dc = c2 - c1, len = Math.Sqrt(dr * dr + dc * dc);
            if (len < 1e-6) return;
            var u = new Point2d(dr / len, dc / len);
            var nrm = new Point2d(-u.Y, u.X);
            var mid = new Point2d((r1 + r2) / 2.0, (c1 + c2) / 2.0);
            var pts = MetScanEdge(img, o, mid, u, nrm, len / 2.0);
            if (pts.Count > 0) o.Corners.Add(pts.ToArray());
            if (pts.Count >= 2)
            {
                double[] seg = FitLineSeg(pts);
                o.Fitted = new double[] { seg[0], seg[1], seg[2], seg[3] };
                o.ResultContour.Add(new[] { new Point2d(seg[0], seg[1]), new Point2d(seg[2], seg[3]) });
            }
            else o.Fitted = new double[] { r1, c1, r2, c2 };
            o.HasResult = true;
        }

        private static void MetApplyCircle(Mat img, MetObject o)
        {
            double[] p = o.P; if (p == null || p.Length < 3) return;
            double r = p[0], c = p[1], rad = p[2];
            int n = o.NumMeasures > 0 ? o.NumMeasures : Math.Max(12, (int)(2 * Math.PI * rad / Math.Max(2, o.MeasureDistance > 0 ? o.MeasureDistance : 10)));
            var pts = new List<Point2d>();
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n;
                var start = new Point2d(r + rad * Math.Sin(a), c + rad * Math.Cos(a));
                var nrm = new Point2d(Math.Sin(a), Math.Cos(a));
                pts.AddRange(ScanEdges(img, start, nrm, new Point2d(Math.Cos(a), -Math.Sin(a)),
                                       o.MeasureLength1, o.MeasureSigma, o.MeasureThreshold, o.Transition, o.Select));
            }
            if (pts.Count > 0) o.Corners.Add(pts.ToArray());
            if (pts.Count >= 5)
            {
                double fr, fc, fr2; FitCircle(pts, out fr, out fc, out fr2);
                o.Fitted = new double[] { fr, fc, fr2 };
                var poly = new List<Point2d>();
                for (int i = 0; i <= 72; i++)
                { double a = 2 * Math.PI * i / 72; poly.Add(new Point2d(fr + fr2 * Math.Sin(a), fc + fr2 * Math.Cos(a))); }
                o.ResultContour.Add(poly.ToArray());
            }
            else o.Fitted = new double[] { r, c, rad };
            o.HasResult = true;
        }

        private static void MetApplyEllipse(Mat img, MetObject o)
        {
            double[] p = o.P; if (p == null || p.Length < 5) return;
            double r = p[0], c = p[1], phi = p[2], ra = p[3], rb = p[4];
            int n = o.NumMeasures > 0 ? o.NumMeasures : 36;
            var pts = new List<Point2d>();
            double sn = Math.Sin(phi), cs = Math.Cos(phi);
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n;
                double ta = ra * Math.Sin(a), tb = rb * Math.Cos(a);
                var start = new Point2d(r + ta * sn + tb * cs, c + ta * cs - tb * sn);
                // 外法向：椭圆参数点的梯度方向（近似为径向）
                var nrm = new Point2d(start.X - r, start.Y - c);
                double nl = Math.Sqrt(nrm.X * nrm.X + nrm.Y * nrm.Y); if (nl < 1e-9) continue;
                nrm = new Point2d(nrm.X / nl, nrm.Y / nl);
                pts.AddRange(ScanEdges(img, start, nrm, new Point2d(-nrm.Y, nrm.X),
                                       o.MeasureLength1, o.MeasureSigma, o.MeasureThreshold, o.Transition, o.Select));
            }
            if (pts.Count > 0) o.Corners.Add(pts.ToArray());
            if (pts.Count >= 5)
            {
                double er, ec, ephi, era, erb;
                FitEllipse(pts, out er, out ec, out ephi, out era, out erb);
                o.Fitted = new double[] { er, ec, ephi, era, erb };
            }
            else o.Fitted = new double[] { r, c, phi, ra, rb };
            o.HasResult = true;
        }

        /// <summary>点到直线（由线段表示的直线）的有符号距离。</summary>
        private static double LineDist(double[] seg, Point2d nrm)
        {
            double d1 = seg[0] * nrm.X + seg[1] * nrm.Y;
            double d2 = seg[2] * nrm.X + seg[3] * nrm.Y;
            return (d1 + d2) / 2.0;
        }
        private static double[] NominalLine(Point2d center, Point2d along, double half)
        {
            return new double[] { center.X - along.X * half, center.Y - along.Y * half,
                                  center.X + along.X * half, center.Y + along.Y * half };
        }
        private static bool Intersect(double[] a, double[] b, out Point2d p)
        {
            p = new Point2d(0, 0);
            double r1 = a[0], c1 = a[1], r2 = a[2], c2 = a[3];
            double r3 = b[0], c3 = b[1], r4 = b[2], c4 = b[3];
            double d = (r2 - r1) * (c4 - c3) - (c2 - c1) * (r4 - r3);
            if (Math.Abs(d) < 1e-12) return false;
            double t = ((r3 - r1) * (c4 - c3) - (c3 - c1) * (r4 - r3)) / d;
            p = new Point2d(r1 + t * (r2 - r1), c1 + t * (c2 - c1));
            return true;
        }
        public static void AreaCenter(OpenCvDotNet.CvObject regions, out OpenCvDotNet.CvTuple area, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column) {
            var objs = Objs(regions); var areas = new List<double>(); var rows = new List<double>(); var cols = new List<double>();
            foreach (var o in objs)
            {
                var pts = RPoints(o); areas.Add(pts.Count);
                double sy = 0, sx = 0; foreach (var p in pts) { sy += p.X; sx += p.Y; }
                rows.Add(pts.Count > 0 ? sy / pts.Count : 0); cols.Add(pts.Count > 0 ? sx / pts.Count : 0);
            }
            area = CvD(areas.ToArray()); row = CvD(rows.ToArray()); column = CvD(cols.ToArray());
        }
        public static void BinaryThreshold(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject region, OpenCvDotNet.CvTuple method, OpenCvDotNet.CvTuple lightDark, out OpenCvDotNet.CvTuple usedThreshold) {
            var g = Gray(M(image)); var dst = new Mat();
            string methodName = S0(method, "max_separability").ToLowerInvariant();
            double th = Cv2.Threshold(g, dst, 0, 255, ThresholdTypes.Binary | ThresholdTypes.Otsu);
            // OpenCV 的 Otsu 在双峰间存在连续等价阈值时取最小的那个（例如 40/210 双峰会返回 40），
            // 原版 的 max_separability 落在谷底 —— 取直方图空档中点，两者语义一致且更符合直觉。
            int[] hist = Histogram(g);
            int lo = (int)Math.Round(th), prev = -1, next = -1;
            for (int v = lo; v >= 0; v--) if (hist[v] > 0) { prev = v; break; }
            for (int v = lo + 1; v < 256; v++) if (hist[v] > 0) { next = v; break; }
            double opt = (prev >= 0 && next > 0 && next - prev > 1) ? (prev + next) / 2.0 : th;
            if (string.Equals(S0(lightDark, "light").ToLowerInvariant(), "light"))
                Cv2.Threshold(g, dst, opt, 255, ThresholdTypes.Binary);
            else
                Cv2.Threshold(g, dst, opt, 255, ThresholdTypes.BinaryInv);
            region = NewReg(dst); usedThreshold = H1(opt);
        }
        private static int[] Histogram(Mat g)
        {
            var hist = new int[256];
            if (g == null || g.Empty()) return hist;
            byte[] buf = new byte[g.Width * g.Height];
            Mat c = g.IsContinuous() ? g : g.Clone();
            try { Marshal.Copy(c.Data, buf, 0, buf.Length); }
            catch { return hist; }
            finally { if (!ReferenceEquals(c, g)) c.Dispose(); }
            foreach (byte b in buf) hist[b]++;
            return hist;
        }
        public static void ChangeFormat(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imagePart, OpenCvDotNet.CvTuple width, OpenCvDotNet.CvTuple height) {
            int w = Math.Max(1, I0(width, 1)), h = Math.Max(1, I0(height, 1));
            var m = M(image); var r = new Mat(); Cv2.Resize(m, r, new Size(w, h)); imagePart = NewImg(r);
        }
        public static void ClearMetrologyModel(OpenCvDotNet.CvTuple metrologyHandle) {
            lock (_lock) { Handles.Remove(Hid(metrologyHandle)); }
        }
        public static void ClearWindow(OpenCvDotNet.CvTuple windowHandle) { CallWin(windowHandle, w => w.ClearWindow());
        }
        public static void CloseWindow(OpenCvDotNet.CvTuple windowHandle) { CallWin(windowHandle, w => w.CloseWindow());
        }
        public static void CloseMeasure(OpenCvDotNet.CvTuple measureHandle) {
            lock (_lock) { DataStore.Remove(measureHandle); Handles.Remove(Hid(measureHandle)); }
        }
        public static void CloseAllMeasures() {
            lock (_lock)
            {
                var ids = new List<long>();
                foreach (var kv in Handles) if (kv.Value is MeasureData) ids.Add(kv.Key);
                foreach (long id in ids) Handles.Remove(id);
            }
        }
        public static void Closing(OpenCvDotNet.CvObject region, OpenCvDotNet.CvObject structElement, out OpenCvDotNet.CvObject regionClosing) {
            var a = Mask(M(region)); var b = Mask(M(structElement)); var r = new Mat();
            Cv2.MorphologyEx(a, r, MorphTypes.Close, b); regionClosing = NewReg(r);
        }
        public static void ConcatObj(OpenCvDotNet.CvObject objects1, OpenCvDotNet.CvObject objects2, out OpenCvDotNet.CvObject objectsConcat) {
            var list = new List<CvObject>(); list.AddRange(Objs(objects1)); list.AddRange(Objs(objects2));
            objectsConcat = NewObjs(list);
        }
        public static void Connection(OpenCvDotNet.CvObject region, out OpenCvDotNet.CvObject connectedRegions) {
            // ConcatObj 生成的对象组自身没有 _mats，M() 会拿到空 Mat——空 Mat 直接进
            // ConnectedComponentsWithStats 会在原生层 AccessViolation 崩掉整个进程。
            // 因此先展开对象组取并集画布，空输入直接返回空结果。
            var src = RegionUnion(region);
            connectedRegions = NewObjs(new List<CvObject>());
            if (src == null || src.Empty()) return;
            var labels = new Mat(); var stats = new Mat(); var cen = new Mat();
            int n = 0; try { Cv2.ConnectedComponentsWithStats(src, labels, stats, cen); n = stats.Rows; } catch { }
            int[] lab = null;
            if (labels != null && labels.Data != IntPtr.Zero)
            { lab = new int[src.Width * src.Height]; try { Marshal.Copy(labels.Data, lab, 0, lab.Length); } catch { lab = null; } }
            var list = new List<CvObject>();
            for (int i = 1; i < n; i++)
            {
                var m = new Mat(src.Size(), MatType.CV_8UC1, new Scalar(0));
                for (int y = 0; y < src.Height; y++) for (int x = 0; x < src.Width; x++)
                    if (lab != null && y * src.Width + x < lab.Length && lab[y * src.Width + x] == i) SB(m, y, x, 255);
                list.Add(NewReg(m));
            }
            connectedRegions = NewObjs(list);
        }
        /// <summary>把区域/对象组展开为一张并集掩膜画布（区域掩膜按绝对坐标存放，小画布贴在 (0,0)）。</summary>
        private static Mat RegionUnion(CvObject h)
        {
            var masks = new List<Mat>();
            if (h != null && h._items.Count > 0)
            {
                foreach (CvObject it in h._items)
                {
                    Mat m = it != null ? Mask(it.FirstMat()) : null;
                    if (m != null && !m.Empty()) masks.Add(m);
                }
            }
            else
            {
                Mat m = h != null ? Mask(h.FirstMat()) : null;
                if (m != null && !m.Empty()) masks.Add(m);
            }
            if (masks.Count == 0) return new Mat();
            if (masks.Count == 1) return masks[0];
            int hh = masks.Max(m => m.Rows), ww = masks.Max(m => m.Cols);
            var u = new Mat(hh, ww, MatType.CV_8UC1, new Scalar(0));
            foreach (var m in masks)
            {
                using (var roi = new Mat(u, new Rect(0, 0, m.Cols, m.Rows)))
                    Cv2.BitwiseOr(roi, m, roi);
                m.Dispose();
            }
            return u;
        }
        public static void CopyImage(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject dupImage) { dupImage = NewImg(M(image).Clone());
        }
        public static void CountChannels(OpenCvDotNet.CvObject multiChannelImage, out OpenCvDotNet.CvTuple channels) { channels = H1(M(multiChannelImage).Channels());
        }
        public static void CountObj(OpenCvDotNet.CvObject objects, out OpenCvDotNet.CvTuple number) { number = H1(Objs(objects).Count);
        }
        public static void CreateDataCode2dModel(OpenCvDotNet.CvTuple symbolType, OpenCvDotNet.CvTuple genParamName, OpenCvDotNet.CvTuple genParamValue, out OpenCvDotNet.CvTuple dataCodeHandle) {
            var d = new CodeData(); d.SymbolType = S0(symbolType, "QR Code");
            string[] ns = TS(genParamName), vs = TS(genParamValue);
            for (int i = 0; i < ns.Length; i++) d.Params[ns[i]] = i < vs.Length ? vs[i] : "";
            dataCodeHandle = NewHandle(d);
        }
        public static void CreateMetrologyModel(out OpenCvDotNet.CvTuple metrologyHandle) { metrologyHandle = NewHandle(new MetData());
        }
        public static void CreateNccModel(OpenCvDotNet.CvObject template, OpenCvDotNet.CvTuple numLevels, OpenCvDotNet.CvTuple angleStart, OpenCvDotNet.CvTuple angleExtent, OpenCvDotNet.CvTuple angleStep, OpenCvDotNet.CvTuple metric, out OpenCvDotNet.CvTuple modelID) {
            var d = new NccData(); d.Template = Gray(M(template));
            d.AngleStart = D0(angleStart); d.AngleExtent = D0(angleExtent);
            d.AngleStep = D0(angleStep, 0.0873); d.NumLevels = Math.Max(1, I0(numLevels, 5));
            modelID = NewHandle(d);
        }
        public static void CreateScaledShapeModel(OpenCvDotNet.CvObject template, OpenCvDotNet.CvTuple numLevels, OpenCvDotNet.CvTuple angleStart, OpenCvDotNet.CvTuple angleExtent, OpenCvDotNet.CvTuple angleStep, OpenCvDotNet.CvTuple scaleMin, OpenCvDotNet.CvTuple scaleMax, OpenCvDotNet.CvTuple scaleStep, OpenCvDotNet.CvTuple optimization, OpenCvDotNet.CvTuple metric, OpenCvDotNet.CvTuple contrast, OpenCvDotNet.CvTuple minContrast, out OpenCvDotNet.CvTuple modelID) {
            var d = new ShapeData();
            d.EdgeTemplate = Gray(M(template));
            d.FromImage = true;
            d.RefRow = (d.EdgeTemplate.Height - 1) / 2.0; d.RefCol = (d.EdgeTemplate.Width - 1) / 2.0;
            d.AngleStart = D0(angleStart); d.AngleExtent = D0(angleExtent); d.AngleStep = D0(angleStep);
            d.ScaleMin = D0(scaleMin, 1); d.ScaleMax = D0(scaleMax, 1);
            modelID = NewHandle(d);
        }
        public static void CreateScaledShapeModelXld(OpenCvDotNet.CvObject contours, OpenCvDotNet.CvTuple numLevels, OpenCvDotNet.CvTuple angleStart, OpenCvDotNet.CvTuple angleExtent, OpenCvDotNet.CvTuple angleStep, OpenCvDotNet.CvTuple scaleMin, OpenCvDotNet.CvTuple scaleMax, OpenCvDotNet.CvTuple scaleStep, OpenCvDotNet.CvTuple optimization, OpenCvDotNet.CvTuple metric, OpenCvDotNet.CvTuple minContrast, out OpenCvDotNet.CvTuple modelID) {
            var d = new ShapeData(); d.Contours = Xld(contours);
            d.FromImage = false; d.RefRow = 0; d.RefCol = 0;
            d.AngleStart = D0(angleStart); d.AngleExtent = D0(angleExtent); d.AngleStep = D0(angleStep);
            d.ScaleMin = D0(scaleMin, 1); d.ScaleMax = D0(scaleMax, 1);
            modelID = NewHandle(d);
        }
        public static void CreateShapeModel(OpenCvDotNet.CvObject template, OpenCvDotNet.CvTuple numLevels, OpenCvDotNet.CvTuple angleStart, OpenCvDotNet.CvTuple angleExtent, OpenCvDotNet.CvTuple angleStep, OpenCvDotNet.CvTuple optimization, OpenCvDotNet.CvTuple metric, OpenCvDotNet.CvTuple contrast, OpenCvDotNet.CvTuple minContrast, out OpenCvDotNet.CvTuple modelID) {
            var d = new ShapeData();
            d.EdgeTemplate = Gray(M(template));
            d.FromImage = true;
            d.RefRow = (d.EdgeTemplate.Height - 1) / 2.0; d.RefCol = (d.EdgeTemplate.Width - 1) / 2.0;
            d.AngleStart = D0(angleStart); d.AngleExtent = D0(angleExtent); d.AngleStep = D0(angleStep);
            d.ScaleMin = d.ScaleMax = 1; modelID = NewHandle(d);
        }
        public static void CropDomain(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imagePart) {
            var m = M(image); var r = new Mat(m, new Rect(0, 0, m.Width, m.Height)); imagePart = NewImg(r.Clone());
        }
        public static void Decompose3(OpenCvDotNet.CvObject multiChannelImage, out OpenCvDotNet.CvObject image1, out OpenCvDotNet.CvObject image2, out OpenCvDotNet.CvObject image3) {
            var src = M(multiChannelImage);
            if (src.Channels() < 3) { var g = Gray(src); image1 = NewImg(g.Clone()); image2 = NewImg(g.Clone()); image3 = NewImg(g.Clone()); return; }
            Mat[] mv; Cv2.Split(src, out mv);
            // 原版 decompose3 输出顺序为 R,G,B；内部 Mat 采用 OpenCV 的 BGR 顺序
            image1 = NewImg(mv[2].Clone()); image2 = NewImg(mv[1].Clone()); image3 = NewImg(mv[0].Clone());
        }
        public static void Difference(OpenCvDotNet.CvObject region, OpenCvDotNet.CvObject sub, out OpenCvDotNet.CvObject regionDifference) {
            var a0=Mask(M(region)); var b0=Mask(M(sub));
            int h=Math.Max(a0.Rows,b0.Rows), w=Math.Max(a0.Cols,b0.Cols);
            using(var a=PadCanvas(a0,h,w)) using(var b=PadCanvas(b0,h,w)) {
                var inv=new Mat(); Cv2.BitwiseNot(b,inv);
                var r=new Mat(); Cv2.BitwiseAnd(a,inv,r);
                regionDifference=NewReg(r);
            }
        }
        public static void DispArrow(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2, OpenCvDotNet.CvTuple size) { CallWin(windowHandle, w => w.DispArrow(row1, column1, row2, column2, size));
        }
        public static void DispCircle(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple radius) { CallWin(windowHandle, w => w.DispCircle(row, column, radius));
        }
        public static void DispCross(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple size, OpenCvDotNet.CvTuple angle) { CallWin(windowHandle, w => w.DispCross(row, column, D0(size), D0(angle)));
        }
        public static void DispLine(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2) { CallWin(windowHandle, w => w.DispLine(row1, column1, row2, column2));
        }
        public static void DispObj(OpenCvDotNet.CvObject objectVal, OpenCvDotNet.CvTuple windowHandle) {
            WinImages[WKey(windowHandle)] = M(objectVal).Clone();
            CallWin(windowHandle, w => w.DispObj(objectVal));
        }
        public static void DispRectangle1(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2) {
            CallWin(windowHandle, w => w.DispRectangle1(D0(row1), D0(column1), D0(row2), D0(column2)));
        }
        public static void DispRectangle2(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple centerRow, OpenCvDotNet.CvTuple centerCol, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple length1, OpenCvDotNet.CvTuple length2) {
            CallWin(windowHandle, w => w.DispRectangle2(D0(centerRow), D0(centerCol), D0(phi), D0(length1), D0(length2)));
        }
        public static void DispText(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple stringVal, OpenCvDotNet.CvTuple coordSystem, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple color, OpenCvDotNet.CvTuple genParamName, OpenCvDotNet.CvTuple genParamValue) {
            CallWin(windowHandle, w => w.DispText(S0(stringVal), S0(coordSystem, "window"), I0(row), I0(column), S0(color, "black"), genParamName, genParamValue));
        }
        public static void DistanceCc(OpenCvDotNet.CvObject contour1, OpenCvDotNet.CvObject contour2, OpenCvDotNet.CvTuple mode, out OpenCvDotNet.CvTuple distanceMin, out OpenCvDotNet.CvTuple distanceMax) {
            var a = Xld(contour1); var b = Xld(contour2);
            double mn = double.MaxValue, mx = 0;
            foreach (var ca in a) foreach (var cb in b) foreach (var p in ca) foreach (var q in cb)
            { double d = DistPP(p.X, p.Y, q.X, q.Y); if (d < mn) mn = d; if (d > mx) mx = d; }
            if (mn == double.MaxValue) { mn = 0; mx = 0; }
            distanceMin = H1(mn); distanceMax = H1(mx);
        }
        public static void DistancePl(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2, out OpenCvDotNet.CvTuple distance) {
            distance = H1(DistPL(D0(row), D0(column), D0(row1), D0(column1), D0(row2), D0(column2)));
        }
        public static void DistancePp(OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2, out OpenCvDotNet.CvTuple distance) {
            distance = H1(DistPP(D0(row1), D0(column1), D0(row2), D0(column2)));
        }
        public static void DistanceSl(OpenCvDotNet.CvTuple rowA1, OpenCvDotNet.CvTuple columnA1, OpenCvDotNet.CvTuple rowA2, OpenCvDotNet.CvTuple columnA2, OpenCvDotNet.CvTuple rowB1, OpenCvDotNet.CvTuple columnB1, OpenCvDotNet.CvTuple rowB2, OpenCvDotNet.CvTuple columnB2, out OpenCvDotNet.CvTuple distanceMin, out OpenCvDotNet.CvTuple distanceMax) {
            // 原版 官方语义（help: distance_sl）：线段 A 与**无限直线 B** 的最小/最大正交距离——
            // 即 A 两端点到直线 B 的距离的 min/max；两端点位于直线异侧（线段穿过直线）时 min = 0。
            double r1 = D0(rowA1), c1 = D0(columnA1), r2 = D0(rowA2), c2 = D0(columnA2);
            double b1 = D0(rowB1), d1 = D0(columnB1), b2 = D0(rowB2), d2 = D0(columnB2);
            double dA1 = DistPL(r1, c1, b1, d1, b2, d2), dA2 = DistPL(r2, c2, b1, d1, b2, d2);
            double side1 = (d2 - d1) * (r1 - b1) - (b2 - b1) * (c1 - d1);
            double side2 = (d2 - d1) * (r2 - b1) - (b2 - b1) * (c2 - d1);
            double mn = side1 * side2 <= 0 ? 0 : Math.Min(dA1, dA2);
            distanceMin = H1(mn); distanceMax = H1(Math.Max(dA1, dA2));
        }
        public static void DumpWindow(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple device, OpenCvDotNet.CvTuple fileName) { CallWin(windowHandle, w => w.DumpWindow(S0(device), S0(fileName)));
        }
        public static void DumpWindowImage(out OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple windowHandle) {
            // 优先抓取窗口的真实渲染结果（含区域/轮廓叠加），无宿主时回退到最近一次显示的图像
            var w = W(windowHandle);
            if (w != null)
            {
                var bmp = w.Snapshot();
                if (bmp != null)
                {
                    try { image = NewImg(BitmapToMat(bmp)); return; }
                    finally { bmp.Dispose(); }
                }
            }
            Mat cached; if (WinImages.TryGetValue(WKey(windowHandle), out cached) && cached != null && !cached.Empty()) image = NewImg(cached.Clone());
            else image = NewImg(new Mat(1, 1, MatType.CV_8UC1, new Scalar(0)));
        }
        public static void EdgesSubPix(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject edges, OpenCvDotNet.CvTuple filter, OpenCvDotNet.CvTuple alpha, OpenCvDotNet.CvTuple low, OpenCvDotNet.CvTuple high) {
            var g = Gray(M(image)); var e = new Mat();
            Cv2.Canny(g, e, D0(low, 50), D0(high, 150)); edges = NewXld(ContoursFromMask(e));
        }
        public static void Emphasize(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageEmphasize, OpenCvDotNet.CvTuple maskWidth, OpenCvDotNet.CvTuple maskHeight, OpenCvDotNet.CvTuple factor) {
            // 原版：res = round((orig - mean) * Factor) + orig。原实现用 AddWeighted 把修正量合在一起取整，
            // 与原式最多差 1 LSB；这里改为共用 EnhanceCore，保证 illuminate / emphasize 只差“基准是 val 还是 orig”。
            var r = EnhanceCore(Gray(M(image)), I0(maskWidth, 7), I0(maskHeight, 7), D0(factor, 1), false);
            imageEmphasize = NewImg(r);
        }
        public static void FillUpShape(OpenCvDotNet.CvObject region, out OpenCvDotNet.CvObject regionFillUp, OpenCvDotNet.CvTuple feature, OpenCvDotNet.CvTuple min, OpenCvDotNet.CvTuple max) {
            var src = Mask(M(region)); Point[][] cs; HierarchyIndex[] hi;
            Cv2.FindContours(src, out cs, out hi, RetrievalModes.External, ContourApproximationModes.ApproxSimple);
            var r = new Mat(src.Size(), MatType.CV_8UC1, new Scalar(0)); Cv2.DrawContours(r, cs, -1, new Scalar(255), -1);
            regionFillUp = NewReg(r);
        }
        public static void FindBarCode(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject symbolRegions, OpenCvDotNet.CvTuple barCodeHandle, OpenCvDotNet.CvTuple codeType, out OpenCvDotNet.CvTuple decodedDataStrings) {
            var regions = new List<Point2d[]>();
            var texts = new List<string>();
            ZXing.Result r = ZXingDecode(M(image), BarFormats(S0(codeType, "auto")));
            if (r != null)
            {
                texts.Add(r.Text ?? "");
                Point2d[] quad = ZXingQuad(r);
                if (quad != null) regions.Add(quad);
            }
            symbolRegions = regions.Count > 0 ? NewXld(regions)
                : NewReg(new Mat(1, 1, MatType.CV_8UC1, new Scalar(0)));
            decodedDataStrings = CvS(texts.ToArray());
        }
        public static void FindDataCode2d(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject symbolXLDs, OpenCvDotNet.CvTuple dataCodeHandle, OpenCvDotNet.CvTuple genParamName, OpenCvDotNet.CvTuple genParamValue, out OpenCvDotNet.CvTuple resultHandles, out OpenCvDotNet.CvTuple decodedDataStrings) {
            var regions = new List<Point2d[]>();
            var texts = new List<string>();
            var codes = new List<double>();

            // 按 CreateDataCode2dModel 指定的码制（QR Code / Data Matrix ECC 200 / ...）选择格式
            var data = CvData<CodeData>(dataCodeHandle);
            List<ZXing.BarcodeFormat> formats = DataCodeFormats(data != null ? data.SymbolType : null);

            ZXing.Result r = ZXingDecode(M(image), formats);
            if (r != null)
            {
                texts.Add(r.Text ?? "");
                codes.Add(1);
                Point2d[] quad = ZXingQuad(r);
                if (quad != null) regions.Add(quad);
            }
            symbolXLDs = NewXld(regions);
            resultHandles = CvD(codes.ToArray());
            decodedDataStrings = CvS(texts.ToArray());
        }
        public static void FindNccModel(OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple modelID, OpenCvDotNet.CvTuple angleStart, OpenCvDotNet.CvTuple angleExtent, OpenCvDotNet.CvTuple minScore, OpenCvDotNet.CvTuple numMatches, OpenCvDotNet.CvTuple maxOverlap, OpenCvDotNet.CvTuple subPixel, OpenCvDotNet.CvTuple numLevels, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple angle, out OpenCvDotNet.CvTuple score) {
            var d = CvData<NccData>(modelID); var ms = new List<Match>();
            if (d != null && d.Template != null && !d.Template.Empty())
            {
                Mat search = Gray(M(image));
                try
                {
                    ms = NccSearch(search, d.Template, D0(angleStart), D0(angleExtent),
                                   d.AngleStep > 1e-9 ? d.AngleStep : Math.PI / 180.0,
                                   D0(minScore, 0.5), Math.Max(1, I0(numMatches, 1)), D0(maxOverlap, 0.5));
                }
                finally { if (!ReferenceEquals(search, d.Template)) search.Dispose(); }
            }
            var rows = new List<double>(); var cols = new List<double>(); var angs = new List<double>(); var scs = new List<double>();
            foreach (var m in ms) { rows.Add(m.Row); cols.Add(m.Col); angs.Add(m.Angle); scs.Add(m.Score); }
            row = CvD(rows.ToArray()); column = CvD(cols.ToArray()); angle = CvD(angs.ToArray()); score = CvD(scs.ToArray());
        }
        public static void FindShapeModel(OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple modelID, OpenCvDotNet.CvTuple angleStart, OpenCvDotNet.CvTuple angleExtent, OpenCvDotNet.CvTuple minScore, OpenCvDotNet.CvTuple numMatches, OpenCvDotNet.CvTuple maxOverlap, OpenCvDotNet.CvTuple subPixel, OpenCvDotNet.CvTuple numLevels, OpenCvDotNet.CvTuple greediness, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple angle, out OpenCvDotNet.CvTuple score) {
            // find_shape_model 即尺度固定为 1 的 find_scaled_shape_model
            CvTuple scale;
            FindScaledShapeModel(image, modelID, angleStart, angleExtent, H1(1.0), H1(1.0),
                                 minScore, numMatches, maxOverlap, subPixel, numLevels, greediness,
                                 out row, out column, out angle, out scale, out score);
        }
        public static void FindScaledShapeModel(OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple modelID, OpenCvDotNet.CvTuple angleStart, OpenCvDotNet.CvTuple angleExtent, OpenCvDotNet.CvTuple scaleMin, OpenCvDotNet.CvTuple scaleMax, OpenCvDotNet.CvTuple minScore, OpenCvDotNet.CvTuple numMatches, OpenCvDotNet.CvTuple maxOverlap, OpenCvDotNet.CvTuple subPixel, OpenCvDotNet.CvTuple numLevels, OpenCvDotNet.CvTuple greediness, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple angle, out OpenCvDotNet.CvTuple scale, out OpenCvDotNet.CvTuple score) {
            var s = CvData<ShapeData>(modelID);
            double smin = D0(scaleMin, s == null ? 1 : s.ScaleMin), smax = D0(scaleMax, s == null ? 1 : s.ScaleMax);
            Mat search = Gray(M(image));
            List<Match> ms;
            try
            {
                ms = TemplateSearch(search, s, D0(angleStart), D0(angleExtent), smin, smax,
                                    D0(minScore, 0.5), Math.Max(1, I0(numMatches, 1)), D0(maxOverlap, 0.5));
            }
            finally { search.Dispose(); }
            var rows = new List<double>(); var cols = new List<double>(); var angs = new List<double>(); var scs = new List<double>(); var sca = new List<double>();
            foreach (var m in ms) { rows.Add(m.Row); cols.Add(m.Col); angs.Add(m.Angle); sca.Add(m.Scale); scs.Add(m.Score); }
            row = CvD(rows.ToArray()); column = CvD(cols.ToArray()); angle = CvD(angs.ToArray()); scale = CvD(sca.ToArray()); score = CvD(scs.ToArray());
        }
        public static void FindScaledShapeModels(OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple modelIDs, OpenCvDotNet.CvTuple angleStart, OpenCvDotNet.CvTuple angleExtent, OpenCvDotNet.CvTuple scaleMin, OpenCvDotNet.CvTuple scaleMax, OpenCvDotNet.CvTuple minScore, OpenCvDotNet.CvTuple numMatches, OpenCvDotNet.CvTuple maxOverlap, OpenCvDotNet.CvTuple subPixel, OpenCvDotNet.CvTuple numLevels, OpenCvDotNet.CvTuple greediness, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple angle, out OpenCvDotNet.CvTuple scale, out OpenCvDotNet.CvTuple score, out OpenCvDotNet.CvTuple model) {
            var rows = new List<double>(); var cols = new List<double>(); var angs = new List<double>();
            var scs = new List<double>(); var sca = new List<double>(); var mids = new List<double>();
            double[] ids = TD(modelIDs); if (ids.Length == 0) ids = new double[] { D0(modelIDs) };
            foreach (double id in ids)
            {
                var ht = H1(id); var s = CvData<ShapeData>(ht);
                Mat search = Gray(M(image));
                List<Match> ms;
                try
                {
                    ms = TemplateSearch(search, s, D0(angleStart), D0(angleExtent), D0(scaleMin, s == null ? 1 : s.ScaleMin), D0(scaleMax, s == null ? 1 : s.ScaleMax),
                                        D0(minScore, 0.5), Math.Max(1, I0(numMatches, 1)), D0(maxOverlap, 0.5));
                }
                finally { search.Dispose(); }
                foreach (var m in ms) { rows.Add(m.Row); cols.Add(m.Col); angs.Add(m.Angle); sca.Add(m.Scale); scs.Add(m.Score); mids.Add(id); }
            }
            row = CvD(rows.ToArray()); column = CvD(cols.ToArray()); angle = CvD(angs.ToArray()); scale = CvD(sca.ToArray()); score = CvD(scs.ToArray()); model = CvD(mids.ToArray());
        }
        public static void FitCircleContourXld(OpenCvDotNet.CvObject contours, OpenCvDotNet.CvTuple algorithm, OpenCvDotNet.CvTuple maxNumPoints, OpenCvDotNet.CvTuple maxClosureDist, OpenCvDotNet.CvTuple clippingEndPoints, OpenCvDotNet.CvTuple iterations, OpenCvDotNet.CvTuple clippingFactor, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple radius, out OpenCvDotNet.CvTuple startPhi, out OpenCvDotNet.CvTuple endPhi, out OpenCvDotNet.CvTuple pointOrder) {
            // 原版 语义：**逐轮廓**拟合，每个轮廓返回一组结果；phi 用圆的参数化
            // (row,col) = (center_row + radius·sin(phi), center_col + radius·cos(phi))。
            var rs = new List<double>(); var cs = new List<double>(); var rs2 = new List<double>();
            var sp = new List<double>(); var ep = new List<double>(); var po = new List<string>();
            foreach (var c in Xld(contours))
            {
                if (c.Length < 3) continue;
                double rr, cc, rad; FitCircleW(new List<Point2d>(c), S0(algorithm, "algebraic"), D0(clippingFactor, 2), out rr, out cc, out rad);
                if (rad <= 0) continue;
                double phi0 = Math.Atan2(c[0].X - rr, c[0].Y - cc);
                double phi1 = Math.Atan2(c[c.Length - 1].X - rr, c[c.Length - 1].Y - cc);
                while (phi1 < phi0) phi1 += 2 * Math.PI;
                rs.Add(rr); cs.Add(cc); rs2.Add(rad); sp.Add(phi0); ep.Add(phi1); po.Add("positive");
            }
            row = CvD(rs.ToArray()); column = CvD(cs.ToArray()); radius = CvD(rs2.ToArray());
            startPhi = CvD(sp.ToArray()); endPhi = CvD(ep.ToArray()); pointOrder = CvS(po.ToArray());
        }
        public static void FitLineContourXld(OpenCvDotNet.CvObject contours, OpenCvDotNet.CvTuple algorithm, OpenCvDotNet.CvTuple maxNumPoints, OpenCvDotNet.CvTuple clippingEndPoints, OpenCvDotNet.CvTuple iterations, OpenCvDotNet.CvTuple clippingFactor, out OpenCvDotNet.CvTuple rowBegin, out OpenCvDotNet.CvTuple colBegin, out OpenCvDotNet.CvTuple rowEnd, out OpenCvDotNet.CvTuple colEnd, out OpenCvDotNet.CvTuple nr, out OpenCvDotNet.CvTuple nc, out OpenCvDotNet.CvTuple dist) {
            // 原版 语义：**逐轮廓**拟合（此前把所有轮廓合并成一条直线，多条边时结果完全错误）。
            var rb = new List<double>(); var cb = new List<double>(); var re = new List<double>();
            var ce = new List<double>(); var nrr = new List<double>(); var ncc = new List<double>(); var dd = new List<double>();
            foreach (var c in Xld(contours))
            {
                if (c.Length < 2) continue;
                double b1, b2, e1, e2, n1, n2, d1;
                FitLineW(new List<Point2d>(c), S0(algorithm, "no_tukey"), D0(clippingFactor, 2), out b1, out b2, out e1, out e2, out n1, out n2, out d1);
                rb.Add(b1); cb.Add(b2); re.Add(e1); ce.Add(e2); nrr.Add(n1); ncc.Add(n2); dd.Add(d1);
            }
            rowBegin = CvD(rb.ToArray()); colBegin = CvD(cb.ToArray()); rowEnd = CvD(re.ToArray()); colEnd = CvD(ce.ToArray());
            nr = CvD(nrr.ToArray()); nc = CvD(ncc.ToArray()); dist = CvD(dd.ToArray());
        }
        /// <summary>原版 gauss_filter/gauss_image 的二项式核：Size=3→[1 2 1]/4、5→[1 4 6 4 1]/16、
        /// 7→[1 6 15 20 15 6 1]/64……为 (k-1) 阶二项式系数。OpenCV GaussianBlur 的 σ 由核宽推导，
        /// 与该固定核不同，且默认边界 REFLECT_101 ≠ 原版 的 'continued'（REPLICATE）。</summary>
        private static Mat BinomialBlur(Mat src, int size)
        {
            int k = size < 3 ? 3 : size; k |= 1; if (k > 31) k = 31;
            int n = k - 1;
            var w = new double[k];
            double c = 1; for (int i = 0; i <= n; i++) { w[i] = c / Math.Pow(2, n); c = c * (n - i) / (i + 1); }
            var kk = new Mat(k, 1, MatType.CV_64F); for (int i = 0; i < k; i++) kk.Set<double>(i, 0, w[i]);
            var kk2 = new Mat(1, k, MatType.CV_64F); for (int i = 0; i < k; i++) kk2.Set<double>(0, i, w[i]);
            var t = new Mat(); var r = new Mat();
            Cv2.Filter2D(src, t, -1, kk, new Point(-1, -1), 0, BorderTypes.Replicate);
            Cv2.Filter2D(t, r, -1, kk2, new Point(-1, -1), 0, BorderTypes.Replicate);
            kk.Dispose(); kk2.Dispose(); t.Dispose();
            return r;
        }
        public static void GaussFilter(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageGauss, OpenCvDotNet.CvTuple size) {
            var r = BinomialBlur(M(image), I0(size, 3)); imageGauss = NewImg(r);
        }
        public static void GaussImage(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageGauss, OpenCvDotNet.CvTuple size) { GaussFilter(image, out imageGauss, size);
        }
        public static void GenCircle(out OpenCvDotNet.CvObject circle, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple radius) {
            // 原版 像素约定：像素 (r,c) 的中心坐标就是 (r,c)，不是 (r+0.5,c+0.5)（那是 OpenCV 的角点原点约定）。
            // 判定“中心落在闭圆内”，这样与 gen_rectangle1 的面积口径、smallest_circle 的输出都自洽。
            // 原实现直接调 Cv2.Circle 会把亚像素圆心/半径 Math.Round 掉，亚像素模板会因此偏半个像素。
            double cr = D0(row), cc = D0(column), rad = Math.Abs(D0(radius, 1));
            int h = Math.Max(1, (int)Math.Ceiling(cr + rad) + 2), w = Math.Max(1, (int)Math.Ceiling(cc + rad) + 2);
            var m = new Mat(h, w, MatType.CV_8UC1, new Scalar(0));
            double r2 = rad * rad;
            int y0 = Math.Max(0, (int)Math.Floor(cr - rad) - 1), y1 = Math.Min(h - 1, (int)Math.Ceiling(cr + rad) + 1);
            int x0 = Math.Max(0, (int)Math.Floor(cc - rad) - 1), x1 = Math.Min(w - 1, (int)Math.Ceiling(cc + rad) + 1);
            for (int y = y0; y <= y1; y++) {
                double dy = y - cr, dy2 = dy * dy;
                if (dy2 > r2 + 1e-9) continue;
                for (int x = x0; x <= x1; x++) {
                    double dx = x - cc;
                    if (dx * dx + dy2 <= r2 + 1e-9) SB(m, y, x, 255);
                }
            }
            circle = NewReg(m);
        }
        public static void GenCircleContourXld(out OpenCvDotNet.CvObject contCircle, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple radius, OpenCvDotNet.CvTuple startPhi, OpenCvDotNet.CvTuple endPhi, OpenCvDotNet.CvTuple pointOrder, OpenCvDotNet.CvTuple resolution) {
            double rr = D0(radius), st = D0(startPhi), en = D0(endPhi), res = D0(resolution, 1);
            int n = Math.Max(8, (int)(Math.Abs(en - st) * rr / Math.Max(0.1, res)));
            var p = new Point2d[n + 1];
            for (int i = 0; i <= n; i++) { double a = st + (en - st) * i / n; p[i] = new Point2d(D0(row) + rr * Math.Sin(a), D0(column) + rr * Math.Cos(a)); }
            contCircle = NewXld(new List<Point2d[]> { p });
        }
        public static void GenContourPolygonXld(out OpenCvDotNet.CvObject contour, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple col) {
            double[] rr = TD(row), cc = TD(col); var p = new Point2d[Math.Min(rr.Length, cc.Length)];
            for (int i = 0; i < p.Length; i++) p[i] = new Point2d(rr[i], cc[i]);
            contour = NewXld(new List<Point2d[]> { p });
        }
        /// <summary>get_contour_xld —— 取 XLD 轮廓的控制点（Row/Col 为全部轮廓点的拼接序列）。</summary>
        public static void GetContourXld(OpenCvDotNet.CvObject contour, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple col) {
            var rs = new List<double>(); var cs = new List<double>();
            foreach (var seg in Xld(contour))
                if (seg != null) foreach (var q in seg) { rs.Add(q.X); cs.Add(q.Y); }
            row = CvD(rs.ToArray()); col = CvD(cs.ToArray());
        }
        public static void GenContourRegionXld(OpenCvDotNet.CvObject regions, out OpenCvDotNet.CvObject contours, OpenCvDotNet.CvTuple mode) {
            // 'border'→只取外边界，'border_holes'/'inner'/'full'→含洞轮廓（此前 mode 被忽略、一律 RETR_LIST）。
            string gm = S0(mode, "border").ToLowerInvariant().Trim('\'');
            RetrievalModes rm = gm.StartsWith("border") && !gm.Contains("hole")
                ? RetrievalModes.External : RetrievalModes.List;
            Mat src = Mask(M(regions));
            var r = new List<Point2d[]>();
            if (src != null && !src.Empty())
            {
                Point[][] cs; HierarchyIndex[] hi;
                Cv2.FindContours(src, out cs, out hi, rm, ContourApproximationModes.ApproxNone);
                if (cs != null) foreach (var c in cs) if (c.Length > 1) r.Add(c.Select(p => new Point2d(p.X, p.Y)).ToArray());
            }
            contours = NewXld(r);
        }
        public static void GenCrossContourXld(out OpenCvDotNet.CvObject cross, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple col, OpenCvDotNet.CvTuple size, OpenCvDotNet.CvTuple angle) {
            // 原版 语义：返回**两条**轮廓——一条沿“行方向”、一条沿“列方向”，各长 Size，绕 (Row,Column) 转 Angle。
            // 此前实现把竖臂丢了，只画一条水平臂。
            double r = D0(row), c = D0(col), s = Math.Max(1, D0(size, 10)) / 2.0, a = D0(angle);
            double ca = Math.Cos(a), sa = Math.Sin(a);
            Func<double, double, Point2d> rot = (dr, dc) =>
            {
                // 与 RenderPatch 相同的 原版 旋转约定：dr' = dr·cos − dc·sin, dc' = dr·sin + dc·cos
                return new Point2d(r + dr * ca - dc * sa, c + dr * sa + dc * ca);
            };
            var arms = new List<Point2d[]> {
                new[] { rot(-s, 0), rot(s, 0) },    // 行方向臂
                new[] { rot(0, -s), rot(0, s) }     // 列方向臂
            };
            cross = NewXld(arms);
        }
        public static void GenEllipse(out OpenCvDotNet.CvObject ellipse, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple radius1, OpenCvDotNet.CvTuple radius2) {
            double cr=D0(row), cc=D0(column), ph=D0(phi), r1=Math.Max(1,D0(radius1,1)), r2=Math.Max(1,D0(radius2,1));
            double cp=Math.Cos(ph), sp=Math.Sin(ph);
            // 原版：Radius1 与水平轴（列方向）成 Phi 角。列向半宽 = sqrt((r1*cp)^2+(r2*sp)^2)，
            // 行向半高 = sqrt((r1*sp)^2+(r2*cp)^2)。原来用 |r1*cp|+|r2*sp| 只当画布上界，会偏大但无害；
            // 真正的问题和 GenCircle 一样：Cv2.Ellipse 把圆心和两个半径都取整了，亚像素椭圆会走形。
            double extC = Math.Sqrt(r1*r1*cp*cp + r2*r2*sp*sp);
            double extR = Math.Sqrt(r1*r1*sp*sp + r2*r2*cp*cp);
            int h=Math.Max(1,(int)Math.Ceiling(cr+extR)+2), w=Math.Max(1,(int)Math.Ceiling(cc+extC)+2);
            var m=new Mat(h,w,MatType.CV_8UC1,new Scalar(0));
            int y0=Math.Max(0,(int)Math.Floor(cr-extR)-1), y1=Math.Min(h-1,(int)Math.Ceiling(cr+extR)+1);
            int x0=Math.Max(0,(int)Math.Floor(cc-extC)-1), x1=Math.Min(w-1,(int)Math.Ceiling(cc+extC)+1);
            for(int y=y0;y<=y1;y++) {
                double dy=y-cr;
                for(int x=x0;x<=x1;x++) {
                    double dx=x-cc;
                    // 反变换回椭圆自身坐标系：X 沿 Radius1（列向），Y 沿 Radius2（行向）
                    double ey =  dy*cp + dx*sp;
                    double ex = -dy*sp + dx*cp;
                    double u = ex/r1, v = ey/r2;
                    if(u*u + v*v <= 1.0 + 1e-9) SB(m, y, x, 255);
                }
            }
            ellipse = NewReg(m);
        }
        public static void GenEllipseContourXld(out OpenCvDotNet.CvObject contEllipse, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple radius1, OpenCvDotNet.CvTuple radius2, OpenCvDotNet.CvTuple startPhi, OpenCvDotNet.CvTuple endPhi, OpenCvDotNet.CvTuple pointOrder, OpenCvDotNet.CvTuple resolution) {
            double r=D0(row), c=D0(column), ph=D0(phi), r1=Math.Max(1,D0(radius1,1)), r2=Math.Max(1,D0(radius2,1));
            double st=D0(startPhi), en=D0(endPhi); if (Math.Abs(en-st)<1e-9) { st=0; en=2*Math.PI; }
            int n=Math.Max(16,(int)((en-st)*Math.Max(r1,r2)/Math.Max(0.1,D0(resolution,1))));
            var p=new Point2d[n+1]; double cp=Math.Cos(ph), sp=Math.Sin(ph);
            for(int i=0;i<=n;i++){ double t=st+(en-st)*i/n; double x=r1*Math.Cos(t), y=r2*Math.Sin(t);
                double rr=r+y*cp-x*sp, cc=c+y*sp+x*cp; p[i]=new Point2d(rr,cc); }
            contEllipse = NewXld(new List<Point2d[]>{p});
        }
        public static void GenEmptyObj(out OpenCvDotNet.CvObject emptyObject) { emptyObject = NewObjs(new List<CvObject>());
        }
        public static void GenEmptyRegion(out OpenCvDotNet.CvObject emptyRegion) { emptyRegion = NewReg(new Mat(1, 1, MatType.CV_8UC1, new Scalar(0)));
        }
        public static void GenImage1(out OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple type, OpenCvDotNet.CvTuple width, OpenCvDotNet.CvTuple height, OpenCvDotNet.CvTuple pixelPointer) {
            int w=Math.Max(1,I0(width,1)), h=Math.Max(1,I0(height,1)); var mt=MatTypeOf(S0(type));
            var m=new Mat(h,w,mt); long ptr=(long)D0(pixelPointer);
            if(ptr!=0) CopyPointerToMat(m,new IntPtr(ptr));
            image=NewImg(m);
        }
        public static void GenImage1Extern(out OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple type, OpenCvDotNet.CvTuple width, OpenCvDotNet.CvTuple height, OpenCvDotNet.CvTuple pixelPointer, OpenCvDotNet.CvTuple clearProc) { GenImage1(out image, type, width, height, pixelPointer);
        }
        public static void GenImageConst(out OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple type, OpenCvDotNet.CvTuple width, OpenCvDotNet.CvTuple height) {
            int w=Math.Max(1,I0(width,1)), h=Math.Max(1,I0(height,1)); image=NewImg(new Mat(h,w,MatTypeOf(S0(type)),new Scalar(0)));
        }
        public static void GenImageInterleaved(out OpenCvDotNet.CvObject imageRGB, OpenCvDotNet.CvTuple pixelPointer, OpenCvDotNet.CvTuple colorFormat, OpenCvDotNet.CvTuple originalWidth, OpenCvDotNet.CvTuple originalHeight, OpenCvDotNet.CvTuple alignment, OpenCvDotNet.CvTuple type, OpenCvDotNet.CvTuple imageWidth, OpenCvDotNet.CvTuple imageHeight, OpenCvDotNet.CvTuple startRow, OpenCvDotNet.CvTuple startColumn, OpenCvDotNet.CvTuple bitsPerChannel, OpenCvDotNet.CvTuple bitShift) {
            // 原版 用 -1 表示“沿用 originalWidth/originalHeight”
            int ow = I0(originalWidth, 1), oh = I0(originalHeight, 1);
            int w = I0(imageWidth, 0); if (w <= 0) w = ow;
            int h = I0(imageHeight, 0); if (h <= 0) h = oh;
            w = Math.Max(1, w); h = Math.Max(1, h);
            string fmt = S0(colorFormat, "rgb").ToLowerInvariant();
            int ch = fmt == "gray" || fmt == "grey" ? 1 : (fmt == "rgb" || fmt == "bgr" ? 3 : 4);
            var m = new Mat(h, w, ch == 1 ? MatType.CV_8UC1 : (ch == 3 ? MatType.CV_8UC3 : MatType.CV_8UC4));
            long ptr = (long)D0(pixelPointer);
            if (ptr != 0)
            {
                int rowBytes = ow * ch;
                var src = new byte[Math.Max(rowBytes * oh, w * h * ch)];
                try { Marshal.Copy(new IntPtr(ptr), src, 0, Math.Min(src.Length, rowBytes * oh)); } catch { }
                bool needSwap = (ch >= 3) && (fmt == "rgb" || fmt == "rgba");
                bool aligned = (w == ow && h == oh);
                var buf = new byte[w * h * ch];
                for (int y = 0; y < h && y < oh; y++)
                    for (int x = 0; x < w && x < ow; x++)
                    {
                        int si = y * rowBytes + x * ch;
                        int di = (y * w + x) * ch;
                        if (si + ch > src.Length) continue;
                        if (ch == 1) { buf[di] = src[si]; }
                        else if (ch == 3)
                        {
                            if (needSwap) { buf[di] = src[si + 2]; buf[di + 1] = src[si + 1]; buf[di + 2] = src[si]; }
                            else { buf[di] = src[si]; buf[di + 1] = src[si + 1]; buf[di + 2] = src[si + 2]; }
                        }
                        else
                        {
                            buf[di] = src[si]; buf[di + 1] = src[si + 1];
                            buf[di + 2] = src[si + 2]; buf[di + 3] = src[si + 3];
                        }
                    }
                if (aligned) CopyBytesToMat(m, buf);
                else
                {
                    var srcMat = new Mat(oh, ow, m.Type());
                    CopyBytesToMat(srcMat, buf.Length == ow * oh * ch ? buf : buf);
                    m = srcMat.Clone();
                    srcMat.Dispose();
                }
            }
            imageRGB = NewImg(m);
        }
        public static void GenImageProto(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageCleared, OpenCvDotNet.CvTuple grayval) {
            double[] gv=TD(grayval); double v=gv.Length>0?gv[0]:0; var src=M(image);
            imageCleared=NewImg(new Mat(Math.Max(1,src.Height),Math.Max(1,src.Width),MatTypeOf(S0("byte")),new Scalar(v)));
        }
        public static void GenMeasureRectangle2(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple length1, OpenCvDotNet.CvTuple length2, OpenCvDotNet.CvTuple width, OpenCvDotNet.CvTuple height, OpenCvDotNet.CvTuple interpolation, out OpenCvDotNet.CvTuple measureHandle) {
            var d=new MeasureData(); d.Row=D0(row); d.Column=D0(column); d.Phi=D0(phi); d.Length1=D0(length1); d.Length2=D0(length2);
            d.Width=Math.Max(1,I0(width,1)); d.Height=Math.Max(1,I0(height,1)); d.Interpolation=S0(interpolation,"bicubic");
            // 句柄里直接存 MeasureData：MeasureFrom 读的就是它。此前把手柄指向一个未初始化的 CvMeasure
            // 实例，导致 measure_pos / measure_pairs 拿到的几何全是 0，永远返回 0 条边。
            measureHandle=NewHandle(d);
        }
        public static void GenRectangle1(out OpenCvDotNet.CvObject rectangle, OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2) {
            double r1=D0(row1), c1=D0(column1), r2=D0(row2), c2=D0(column2);
            int x=Math.Min((int)r1,(int)r2), y=Math.Min((int)c1,(int)c2);
            int w=Math.Max(1,Math.Abs((int)c2-(int)c1)+1), h=Math.Max(1,Math.Abs((int)r2-(int)r1)+1);
            var m=new Mat(h,w,MatType.CV_8UC1,new Scalar(0)); Cv2.Rectangle(m,new Point(0,0),new Point(w-1,h-1),new Scalar(255),-1);
            var full=new Mat((int)Math.Max(r1,r2)+2,(int)Math.Max(c1,c2)+2,MatType.CV_8UC1,new Scalar(0));
            if(y<full.Width&&x<full.Height) m.CopyTo(new Mat(full,new Rect(y,x,Math.Min(w,full.Width-y),Math.Min(h,full.Height-x))));
            rectangle=NewReg(full);
        }
        public static void GenRectangle2(out OpenCvDotNet.CvObject rectangle, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple length1, OpenCvDotNet.CvTuple length2) {
            double r=D0(row), c=D0(column), ph=D0(phi), l1=Math.Abs(D0(length1,1)), l2=Math.Abs(D0(length2,1));
            double sn=Math.Sin(ph), cs=Math.Cos(ph);
            // 原版 rectangle2: P(t1,t2) = (r + t1*sin(phi) + t2*cos(phi), c + t1*cos(phi) - t2*sin(phi))
            // 原版 的像素中心在整数坐标上，闭区间判定边界像素归属。两个后果必须保持：
            //   1) 轴对齐时 gen_rectangle2(r,c,0,l,l) 与 gen_rectangle1(r-l,c-l,r+l,c+l) 面积同为 (2l+1)^2；
            //   2) smallest_rectangle2 的输出 (Row,Length) 能无损回代（区域行数 20 → Length=10、Row=59.5 → 回来还是 20 行）。
            // 原实现用 y+0.5 判定（OpenCV 角点原点约定），面积变成 4*l1*l2，且与实例入口 CvRegion.GenRectangle2 不一致。
            double extR = Math.Abs(l1*sn) + Math.Abs(l2*cs);
            double extC = Math.Abs(l1*cs) + Math.Abs(l2*sn);
            int r0 = (int)Math.Floor(r - extR) - 1, c0 = (int)Math.Floor(c - extC) - 1;
            int r1 = (int)Math.Ceiling(r + extR) + 1, c1 = (int)Math.Ceiling(c + extC) + 1;
            if (r0 < 0) r0 = 0; if (c0 < 0) c0 = 0;
            // 区域掩膜在本实现里以"绝对坐标"存放（像素 (r,c) 即坐标 (r,c)），
            // 因此画布必须从 0 开始，否则 AreaCenter 等算子算出的中心会丢掉偏移。
            int h = Math.Max(1, r1 + 1), w = Math.Max(1, c1 + 1);
            var m = new Mat(h, w, MatType.CV_8UC1, new Scalar(0));
            for (int y = r0; y <= r1 && y < h; y++)
            {
                double dr = y - r;
                for (int x = c0; x <= c1 && x < w; x++)
                {
                    double dc = x - c;
                    double t1 = dr * sn + dc * cs;
                    double t2 = dr * cs - dc * sn;
                    if (Math.Abs(t1) <= l1 + 1e-9 && Math.Abs(t2) <= l2 + 1e-9) SB(m, y, x, 255);
                }
            }
            rectangle = NewReg(m);
        }
        public static void GenRectangle2ContourXld(out OpenCvDotNet.CvObject rectangle, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple length1, OpenCvDotNet.CvTuple length2) {
            double r=D0(row),c=D0(column),ph=D0(phi),l1=Math.Max(1,D0(length1,1)),l2=Math.Max(1,D0(length2,1));
            double cp=Math.Cos(ph),sp=Math.Sin(ph); var p=new Point2d[4];
            double[] dx={l1,-l1,-l1,l1},dy={l2,l2,-l2,-l2};
            for(int i=0;i<4;i++) p[i]=new Point2d(r+dy[i]*cp-dx[i]*sp,c+dy[i]*sp+dx[i]*cp);
            rectangle=NewXld(new List<Point2d[]>{p});
        }
        public static void GenRegionContourXld(OpenCvDotNet.CvObject contour, out OpenCvDotNet.CvObject region, OpenCvDotNet.CvTuple mode) {
            region=NewReg(ContourToMask(Xld(contour)));
        }
        public static void GenRegionLine(out OpenCvDotNet.CvObject regionLines, OpenCvDotNet.CvTuple beginRow, OpenCvDotNet.CvTuple beginCol, OpenCvDotNet.CvTuple endRow, OpenCvDotNet.CvTuple endCol) {
            var pts=new List<Point2d>(); double[] br=TD(beginRow),bc=TD(beginCol),er=TD(endRow),ec=TD(endCol);
            int n=Math.Max(br.Length,bc.Length); for(int i=0;i<n;i++) pts.AddRange(LinePts(D0At(br,i),D0At(bc,i),D0At(er,i),D0At(ec,i)));
            regionLines=NewReg(PtsToMask(pts));
        }
        public static void GenRegionPolygonFilled(out OpenCvDotNet.CvObject region, OpenCvDotNet.CvTuple rows, OpenCvDotNet.CvTuple columns) {
            double[] rr=TD(rows),cc=TD(columns); var p=new Point[Math.Min(rr.Length,cc.Length)];
            for(int i=0;i<p.Length;i++) p[i]=new Point((int)Math.Round(cc[i]),(int)Math.Round(rr[i]));
            int w=p.Length>0?p.Max(q=>q.X)+2:1,h=p.Length>0?p.Max(q=>q.Y)+2:1;
            var m=new Mat(Math.Max(1,h),Math.Max(1,w),MatType.CV_8UC1,new Scalar(0));
            if(p.Length>2) Cv2.FillConvexPoly(m,p,new Scalar(255)); region=NewReg(m);
        }
        public static void GetDomain(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject domain) {
            var m=M(image); var mask=new Mat(m.Height,m.Width,MatType.CV_8UC1,new Scalar(255)); domain=NewReg(mask);
        }
        public static void GetDraw(OpenCvDotNet.CvTuple windowHandle, out OpenCvDotNet.CvTuple mode) {
            string md=WS(windowHandle).Draw; var w=W(windowHandle);
            if(w!=null){ try{ md=w.GetDraw(); }catch{} } mode=CvDraw(md);
        }
        public static void GetFontExtents(OpenCvDotNet.CvTuple windowHandle, out OpenCvDotNet.CvTuple maxAscent, out OpenCvDotNet.CvTuple maxDescent, out OpenCvDotNet.CvTuple maxWidth, out OpenCvDotNet.CvTuple maxHeight) {
            int asc=0,des=0,w=0,h=0;
            using(var bmp=new Bitmap(1,1)) using(var g=Graphics.FromImage(bmp)) using(var f=new Font(FontFamily.GenericSansSerif,12))
            { var sz=g.MeasureString("Mg",f); h=(int)Math.Ceiling(sz.Height); asc=(int)(h*0.8); w=(int)Math.Ceiling(sz.Width); des=h-asc; }
            maxAscent=H1(asc); maxDescent=H1(des); maxWidth=H1(w); maxHeight=H1(h);
        }
        public static void GetGrayval(OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple grayval) {
            double[] rr=TD(row),cc=TD(column); var v=new double[Math.Min(rr.Length,cc.Length)]; var m=M(image);
            for(int i=0;i<v.Length;i++){ int r=(int)Math.Round(rr[i]),c=(int)Math.Round(cc[i]);
                v[i]=r>=0&&c>=0&&r<m.Height&&c<m.Width?GB(m, r, c):0; }
            grayval=CvD(v);
        }
        public static void GetImagePointer1(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvTuple pointer, out OpenCvDotNet.CvTuple type, out OpenCvDotNet.CvTuple width, out OpenCvDotNet.CvTuple height) {
            var m=M(image); pointer=new CvTuple(MatPtr(m));
            type=CvS(new[]{CvTypeOf(m)}); width=H1(m.Width); height=H1(m.Height);
        }
        public static void GetImageSize(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvTuple width, out OpenCvDotNet.CvTuple height) { var m=M(image); width=H1(m.Width); height=H1(m.Height);
        }
        public static void GetMetrologyObjectMeasures(out OpenCvDotNet.CvObject contours, OpenCvDotNet.CvTuple metrologyHandle, OpenCvDotNet.CvTuple index, OpenCvDotNet.CvTuple transition, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column) {
            var md = CvData<MetData>(metrologyHandle);
            var rows = new List<double>(); var cols = new List<double>(); var cs = new List<Point2d[]>();
            if (md != null)
                foreach (var o in MetSelect(md, S0(index, "all")))
                    foreach (var seg in o.Corners)
                    {
                        if (seg == null || seg.Length == 0) continue;
                        cs.Add(seg);
                        foreach (var p in seg) { rows.Add(p.X); cols.Add(p.Y); }
                    }
            contours = NewXld(cs); row = CvD(rows.ToArray()); column = CvD(cols.ToArray());
        }
        public static void GetMetrologyObjectResult(OpenCvDotNet.CvTuple metrologyHandle, OpenCvDotNet.CvTuple index, OpenCvDotNet.CvTuple instance, OpenCvDotNet.CvTuple genParamName, OpenCvDotNet.CvTuple genParamValue, out OpenCvDotNet.CvTuple parameter) {
            var md = CvData<MetData>(metrologyHandle);
            var vals = new List<double>();
            if (md != null)
            {
                string n = S0(genParamName, "all").ToLowerInvariant();
                foreach (var o in MetSelect(md, S0(index, "all")))
                {
                    if (!o.HasResult || o.Fitted == null) continue;
                    string shape = (o.Shape ?? "").ToLowerInvariant();
                    double[] f = o.Fitted;
                    switch (n)
                    {
                        case "result_type":
                        case "all":
                        case "all_param":
                            vals.AddRange(f);
                            break;
                        case "row": if (f.Length >= 1) vals.Add(f[0]); break;
                        case "column": if (f.Length >= 2) vals.Add(f[1]); break;
                        case "row_begin": if (shape == "line" && f.Length >= 1) vals.Add(f[0]); break;
                        case "column_begin": if (shape == "line" && f.Length >= 2) vals.Add(f[1]); break;
                        case "row_end": if (shape == "line" && f.Length >= 3) vals.Add(f[2]); break;
                        case "column_end": if (shape == "line" && f.Length >= 4) vals.Add(f[3]); break;
                        case "phi": if (f.Length >= 3 && shape != "line" && shape != "circle") vals.Add(f[2]); break;
                        case "length1":
                            if (shape == "rectangle2" && f.Length >= 4) vals.Add(f[3]);
                            else if (shape == "ellipse" && f.Length >= 4) vals.Add(f[3]);
                            break;
                        case "length2":
                            if (shape == "rectangle2" && f.Length >= 5) vals.Add(f[4]);
                            else if (shape == "ellipse" && f.Length >= 5) vals.Add(f[4]);
                            break;
                        case "radius":
                            if (shape == "circle" && f.Length >= 3) vals.Add(f[2]);
                            break;
                        default:
                            break;
                    }
                }
            }
            parameter = CvD(vals.ToArray());
        }
        public static void GetMetrologyObjectResultContour(out OpenCvDotNet.CvObject contour, OpenCvDotNet.CvTuple metrologyHandle, OpenCvDotNet.CvTuple index, OpenCvDotNet.CvTuple instance, OpenCvDotNet.CvTuple resolution) {
            var md = CvData<MetData>(metrologyHandle);
            var cs = new List<Point2d[]>();
            if (md != null)
                foreach (var o in MetSelect(md, S0(index, "all")))
                    foreach (var seg in o.ResultContour)
                        if (seg != null && seg.Length > 0) cs.Add(seg);
            contour = NewXld(cs);
        }
        public static void GetMposition(OpenCvDotNet.CvTuple windowHandle, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple button) {
            double rr=0,cc=0; int bt=0; var w=W(windowHandle);
            if(w!=null){ try{ w.GetMpositionSubPix(out rr,out cc,out bt); }catch{} }
            row=H1(rr); column=H1(cc); button=H1(bt);
        }
        public static void GetMpositionSubPix(OpenCvDotNet.CvTuple windowHandle, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple button) { GetMposition(windowHandle, out row, out column, out button);
        }
        public static void GetObjClass(OpenCvDotNet.CvObject objectVal, out OpenCvDotNet.CvTuple classVal) {
            // 与原版 HALCON get_obj_class 保持一致：返回 'image'/'region'/'xld'/'object'。
            // 显示层 HWndCtrl.AddIconicVar 用 classValue.S == "image" 判定是否入显示栈，
            // 之前这里返回 C# 类型名（如 "CvImage"）会让图像被静默丢弃，视觉图像窗口始终空白。
            var h=objectVal as CvObject;
            if(h!=null){
                string cls = (h._items.Count>0 || h._objClass=="object") ? "object"
                    : (h is CvRegion || h._objClass=="region") ? "region"
                    : (h is CvXLD || h._contours.Count>0 || h._objClass.StartsWith("xld")) ? "xld"
                    : (h is CvImage) ? "image"
                    : "object";
                classVal=CvS(new[]{ cls }); return;
            }
            var d=GetD<XldData>(objectVal); if(d!=null){ classVal=CvS(new[]{"xld"}); return; }
            classVal=CvS(new[]{"object"});
        }
        public static void GetPart(OpenCvDotNet.CvTuple windowHandle, out OpenCvDotNet.CvTuple row1, out OpenCvDotNet.CvTuple column1, out OpenCvDotNet.CvTuple row2, out OpenCvDotNet.CvTuple column2) {
            var s=WS(windowHandle); int r1=s.Row,c1=s.Column,r2=s.Row+s.Height-1,c2=s.Column+s.Width-1;
            var w=W(windowHandle); if(w!=null){ try{ w.GetPart(out r1,out c1,out r2,out c2); }catch{} }
            row1=H1(r1); column1=H1(c1); row2=H1(r2); column2=H1(c2);
        }
        public static void GetRegionPoints(OpenCvDotNet.CvObject region, out OpenCvDotNet.CvTuple rows, out OpenCvDotNet.CvTuple columns) {
            var pts=RPoints(region); var rr=new double[pts.Count]; var cc=new double[pts.Count];
            for(int i=0;i<pts.Count;i++){ rr[i]=pts[i].X; cc[i]=pts[i].Y; }
            rows=CvD(rr); columns=CvD(cc);
        }
        public static void GetRgb(OpenCvDotNet.CvTuple windowHandle, out OpenCvDotNet.CvTuple red, out OpenCvDotNet.CvTuple green, out OpenCvDotNet.CvTuple blue) {
            string s=WS(windowHandle).Color.ToLowerInvariant(); int r=0,g=0,b=0;
            if(s=="red")r=255; else if(s=="green")g=255; else if(s=="blue")b=255; else if(s=="black"){r=g=b=0;}
            else if(s.StartsWith("#")&&s.Length>=7){ try{ r=Convert.ToInt32(s.Substring(1,2),16); g=Convert.ToInt32(s.Substring(3,2),16); b=Convert.ToInt32(s.Substring(5,2),16);}catch{} }
            else {r=g=b=255;}
            red=H1(r); green=H1(g); blue=H1(b);
        }
        public static void GetShapeModelContours(out OpenCvDotNet.CvObject modelContours, OpenCvDotNet.CvTuple modelID, OpenCvDotNet.CvTuple level) { modelContours=NewXld(ModelContours(modelID));
        }
        public static void GetStringExtents(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple values, out OpenCvDotNet.CvTuple ascent, out OpenCvDotNet.CvTuple descent, out OpenCvDotNet.CvTuple width, out OpenCvDotNet.CvTuple height) {
            var vals=TS(values); var asc=new List<double>(); var des=new List<double>(); var wd=new List<double>(); var ht=new List<double>();
            using(var bmp=new Bitmap(1,1)) using(var g=Graphics.FromImage(bmp)) using(var f=new Font(FontFamily.GenericSansSerif,12))
            foreach(var s in vals){ var sz=g.MeasureString(s??"",f); int h=(int)Math.Ceiling(sz.Height);
                asc.Add(h*0.8); des.Add(h*0.2); wd.Add(sz.Width); ht.Add(sz.Height); }
            ascent=CvD(asc.ToArray()); descent=CvD(des.ToArray()); width=CvD(wd.ToArray()); height=CvD(ht.ToArray());
        }
        public static void GetSystem(OpenCvDotNet.CvTuple query, out OpenCvDotNet.CvTuple information) {
            string q=S0(query).ToLowerInvariant(); string v="";
            lock(_lock){ if(SysParams.ContainsKey(q)) v=SysParams[q]; }
            if(v==""){ if(q=="version")v="20.11"; else if(q=="flush_graphic")v="true"; else if(q=="window_type")v="window";
                else if(q=="host")v="原版"; else if(q=="compiler_version")v="VC";
                // ShowTool.SetFont / ROICoordLine 会查询 operating_system 并以
                // TupleSubstr(0,2)=="Win" 决定是否启用 Windows 字体缩放；
                // 未初始化时必须给出合理的默认值，否则空元组参与比较会触发旧版越界异常。
                else if(q=="operating_system") v=RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "Windows 10" : "Linux"; }
            information=CvS(new[]{v});
        }
        public static void GetWindowExtents(OpenCvDotNet.CvTuple windowHandle, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple width, out OpenCvDotNet.CvTuple height) {
            var s=WS(windowHandle); row=H1(s.Row); column=H1(s.Column); width=H1(s.Width); height=H1(s.Height);
        }
        public static void GrayClosingRect(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageClosing, OpenCvDotNet.CvTuple maskHeight, OpenCvDotNet.CvTuple maskWidth) {
            int h=Math.Max(1,I0(maskHeight,3)),w=Math.Max(1,I0(maskWidth,3)); var k=Cv2.GetStructuringElement(MorphShapes.Rect,new Size(w,h));
            var r=new Mat(); Cv2.MorphologyEx(M(image),r,MorphTypes.Close,k); imageClosing=NewImg(r);
        }
        public static void GrayDilation(OpenCvDotNet.CvObject image, OpenCvDotNet.CvObject SE, out OpenCvDotNet.CvObject imageDilation) {
            var r=new Mat(); Cv2.Dilate(M(image),r,Mask(M(SE))); imageDilation=NewImg(r);
        }
        public static void GrayDilationRect(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageMax, OpenCvDotNet.CvTuple maskHeight, OpenCvDotNet.CvTuple maskWidth) {
            int h=Math.Max(1,I0(maskHeight,3)),w=Math.Max(1,I0(maskWidth,3)); var k=Cv2.GetStructuringElement(MorphShapes.Rect,new Size(w,h));
            var r=new Mat(); Cv2.Dilate(M(image),r,k); imageMax=NewImg(r);
        }
        public static void GrayErosion(OpenCvDotNet.CvObject image, OpenCvDotNet.CvObject SE, out OpenCvDotNet.CvObject imageErosion) {
            var r=new Mat(); Cv2.Erode(M(image),r,Mask(M(SE))); imageErosion=NewImg(r);
        }
        public static void GrayErosionRect(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageMin, OpenCvDotNet.CvTuple maskHeight, OpenCvDotNet.CvTuple maskWidth) {
            int h=Math.Max(1,I0(maskHeight,3)),w=Math.Max(1,I0(maskWidth,3)); var k=Cv2.GetStructuringElement(MorphShapes.Rect,new Size(w,h));
            var r=new Mat(); Cv2.Erode(M(image),r,k); imageMin=NewImg(r);
        }
        public static void GrayOpeningRect(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageOpening, OpenCvDotNet.CvTuple maskHeight, OpenCvDotNet.CvTuple maskWidth) {
            int h=Math.Max(1,I0(maskHeight,3)),w=Math.Max(1,I0(maskWidth,3)); var k=Cv2.GetStructuringElement(MorphShapes.Rect,new Size(w,h));
            var r=new Mat(); Cv2.MorphologyEx(M(image),r,MorphTypes.Open,k); imageOpening=NewImg(r);
        }
        public static void HomMat2dIdentity(out OpenCvDotNet.CvTuple homMat2DIdentity) { homMat2DIdentity=CvMT(new double[,]{{1,0,0},{0,1,0},{0,0,1}});
        }
        public static void HomMat2dInvert(OpenCvDotNet.CvTuple homMat2D, out OpenCvDotNet.CvTuple homMat2DInvert) {
            var a=CvM(homMat2D); var b=new double[3,3]; double det=a[0,0]*(a[1,1]*a[2,2]-a[1,2]*a[2,1])-a[0,1]*(a[1,0]*a[2,2]-a[1,2]*a[2,0])+a[0,2]*(a[1,0]*a[2,1]-a[1,1]*a[2,0]);
            if(Math.Abs(det)<1e-12){ homMat2DInvert=CvMT(new double[,]{{1,0,0},{0,1,0},{0,0,1}}); return; }
            b[0,0]=(a[1,1]*a[2,2]-a[1,2]*a[2,1])/det; b[0,1]=(a[0,2]*a[2,1]-a[0,1]*a[2,2])/det; b[0,2]=(a[0,1]*a[1,2]-a[0,2]*a[1,1])/det;
            b[1,0]=(a[1,2]*a[2,0]-a[1,0]*a[2,2])/det; b[1,1]=(a[0,0]*a[2,2]-a[0,2]*a[2,0])/det; b[1,2]=(a[0,2]*a[1,0]-a[0,0]*a[1,2])/det;
            b[2,0]=(a[1,0]*a[2,1]-a[1,1]*a[2,0])/det; b[2,1]=(a[0,1]*a[2,0]-a[0,0]*a[2,1])/det; b[2,2]=(a[0,0]*a[1,1]-a[0,1]*a[1,0])/det;
            homMat2DInvert=CvMT(b);
        }
        public static void HomMat2dRotate(OpenCvDotNet.CvTuple homMat2D, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple px, OpenCvDotNet.CvTuple py, out OpenCvDotNet.CvTuple homMat2DRotate) {
            var a=CvM(homMat2D); double p=D0(phi),tx0=D0(px),ty0=D0(py),cp=Math.Cos(p),sp=Math.Sin(p);
            // 原版 旋转约定（x=列、y=行）：col' = col*cos - row*sin, row' = col*sin + row*cos。
            // 在本实现的 (row,col) 矩阵布局下即 [[cp, sp], [-sp, cp]]。
            // 原实现用的 [[cp,-sp],[sp,cp]] 是它的转置（反向旋转），会让匹配角度回代时 ROI 转到反方向。
            var r=new double[,]{{cp,sp,0},{-sp,cp,0},{0,0,1}};
            var t=new double[,]{{1,0,ty0},{0,1,tx0},{0,0,1}}; var ti=new double[,]{{1,0,-ty0},{0,1,-tx0},{0,0,1}};
            homMat2DRotate=CvMT(Mul(Mul(a,t),Mul(r,ti)));
        }
        public static void HomMat2dRotateLocal(OpenCvDotNet.CvTuple homMat2D, OpenCvDotNet.CvTuple phi, out OpenCvDotNet.CvTuple homMat2DRotate) {
            var a=CvM(homMat2D); double p=D0(phi),cp=Math.Cos(p),sp=Math.Sin(p);
            // 同 HomMat2dRotate：原版 约定 [[cp, sp], [-sp, cp]]（(row,col) 布局）
            homMat2DRotate=CvMT(Mul(a,new double[,]{{cp,sp,0},{-sp,cp,0},{0,0,1}}));
        }
        public static void HomMat2dScaleLocal(OpenCvDotNet.CvTuple homMat2D, OpenCvDotNet.CvTuple sx, OpenCvDotNet.CvTuple sy, out OpenCvDotNet.CvTuple homMat2DScale) {
            var a=CvM(homMat2D); homMat2DScale=CvMT(Mul(a,new double[,]{{D0(sx,1),0,0},{0,D0(sy,1),0},{0,0,1}}));
        }
        public static void HomMat2dSlantLocal(OpenCvDotNet.CvTuple homMat2D, OpenCvDotNet.CvTuple theta, OpenCvDotNet.CvTuple axis, out OpenCvDotNet.CvTuple homMat2DSlant) {
            var a=CvM(homMat2D); double t=Math.Tan(D0(theta)); var s=S0(axis,"x").ToLowerInvariant()=="x"?new double[,]{{1,t,0},{0,1,0},{0,0,1}}:new double[,]{{1,0,0},{t,1,0},{0,0,1}};
            homMat2DSlant=CvMT(Mul(a,s));
        }
        public static void HomMat2dToAffinePar(OpenCvDotNet.CvTuple homMat2D, out OpenCvDotNet.CvTuple sx, out OpenCvDotNet.CvTuple sy, out OpenCvDotNet.CvTuple phi, out OpenCvDotNet.CvTuple theta, out OpenCvDotNet.CvTuple tx, out OpenCvDotNet.CvTuple ty) {
            var a=CvM(homMat2D); double sxx=Math.Sqrt(a[0,0]*a[0,0]+a[0,1]*a[0,1]);
            double syy=Math.Sqrt(a[1,0]*a[1,0]+a[1,1]*a[1,1]);
            // 原版 约定下 (row,col) 矩阵 [[cp, sp], [-sp, cp]] 对应旋转角 phi：
            // phi = atan2(m01, m00) = atan2(sin, cos)。原实现取 atan2(m10, m00) 得到的是 -phi。
            double ph=Math.Atan2(a[0,1],a[0,0]); double th=Math.Atan2(a[0,1],a[0,0])-ph;
            sx=H1(sxx); sy=H1(syy); phi=H1(ph); theta=H1(th); tx=H1(a[0,2]); ty=H1(a[1,2]);
        }
        public static void HomMat2dTranslate(OpenCvDotNet.CvTuple homMat2D, OpenCvDotNet.CvTuple tx, OpenCvDotNet.CvTuple ty, out OpenCvDotNet.CvTuple homMat2DTranslate) {
            var a=CvM(homMat2D); var t=new double[,]{{1,0,D0(tx)},{0,1,D0(ty)},{0,0,1}}; homMat2DTranslate=CvMT(Mul(t,a));
        }
        public static void HomMat2dTranslateLocal(OpenCvDotNet.CvTuple homMat2D, OpenCvDotNet.CvTuple tx, OpenCvDotNet.CvTuple ty, out OpenCvDotNet.CvTuple homMat2DTranslate) {
            var a=CvM(homMat2D); var t=new double[,]{{1,0,D0(tx)},{0,1,D0(ty)},{0,0,1}}; homMat2DTranslate=CvMT(Mul(a,t));
        }
        public static void Illuminate(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageIlluminate, OpenCvDotNet.CvTuple maskWidth, OpenCvDotNet.CvTuple maskHeight, OpenCvDotNet.CvTuple factor) {
            // 原版 定义：new = round((val - mean) * Factor) + orig，val 对 byte 图为 127、uint2 取中值；
            // mean 为 MaskWidth x MaskHeight 均值滤波结果。原实现是 g/mean（还漏了增益），输出几乎全黑。
            var r = EnhanceCore(M(image), I0(maskWidth, 101), I0(maskHeight, 101), D0(factor, 0.7), true);
            imageIlluminate = NewImg(r);
        }

        /// <summary>illuminate / emphasize 的共用实现（原版 只对“修正量”取整，再与原灰度相加）。</summary>
        internal static Mat EnhanceCore(Mat src, int maskW, int maskH, double factor, bool illuminate) {
            int w = Math.Max(3, Math.Abs(maskW) | 1), h = Math.Max(3, Math.Abs(maskH) | 1);   // 原版 要求奇数核
            var f = new Mat(); src.ConvertTo(f, MatType.CV_32F);
            var mean = new Mat();
            Cv2.Blur(f, mean, new Size(w, h), new Point(-1, -1), BorderTypes.Reflect);
            var corr = new Mat();
            if (illuminate) {
                double val = src.Depth() == MatType.CV_16U ? 32767.0 : 127.0;
                using (var b = new Mat(f.Size(), MatType.CV_32F, new Scalar(val)))
                    Cv2.Subtract(b, mean, corr);
            }
            else Cv2.Subtract(f, mean, corr);
            Cv2.Multiply(corr, new Scalar(factor), corr);
            using (var ri = new Mat()) { corr.ConvertTo(ri, MatType.CV_32S); ri.ConvertTo(corr, MatType.CV_32F); } // 四舍五入修正量
            Cv2.Add(f, corr, corr);             // + orig
            corr.ConvertTo(corr, src.Type());   // 饱和截断回原位深（原版 不回绕）
            f.Dispose(); mean.Dispose();
            return corr;
        }
        public static void ImagePointsToWorldPlane(OpenCvDotNet.CvTuple cameraParam, OpenCvDotNet.CvTuple worldPose, OpenCvDotNet.CvTuple rows, OpenCvDotNet.CvTuple cols, OpenCvDotNet.CvTuple scale, out OpenCvDotNet.CvTuple x, out OpenCvDotNet.CvTuple y) {
            // 针孔模型反投影到世界平面 z=0：
            //   CamParam = [Focus, Kappa, Sx, Sy, Cx, Cy, ImageWidth, ImageHeight]
            //   像素 -> 归一化像平面方向 d = (Sx*(col-Cx)/Focus, Sy*(row-Cy)/Focus, 1)
            //   世界->相机 Pc = R*Pw + T，射线 Pc = λ*d；令 Pw.z = 0 解 λ
            double[] cp = TD(cameraParam);
            double focus = cp.Length > 0 && Math.Abs(cp[0]) > 1e-12 ? cp[0] : 1.0;
            double sx = cp.Length > 2 && Math.Abs(cp[2]) > 1e-12 ? cp[2] : 1.0;
            double sy = cp.Length > 3 && Math.Abs(cp[3]) > 1e-12 ? cp[3] : 1.0;
            double cx = cp.Length > 4 ? cp[4] : 0.0;
            double cy = cp.Length > 5 ? cp[5] : 0.0;

            double[] pose = TD(worldPose);
            double tx = pose.Length > 0 ? pose[0] : 0, ty = pose.Length > 1 ? pose[1] : 0, tz = pose.Length > 2 ? pose[2] : 0;
            double rx = pose.Length > 3 ? pose[3] : 0, ry = pose.Length > 4 ? pose[4] : 0, rz = pose.Length > 5 ? pose[5] : 0;

            // 'gba' 旋转顺序：R = Rz * Ry * Rx
            double crx = Math.Cos(rx), srx = Math.Sin(rx);
            double cry = Math.Cos(ry), sry = Math.Sin(ry);
            double crz = Math.Cos(rz), srz = Math.Sin(rz);
            double[,] Rx = { { 1, 0, 0 }, { 0, crx, -srx }, { 0, srx, crx } };
            double[,] Ry = { { cry, 0, sry }, { 0, 1, 0 }, { -sry, 0, cry } };
            double[,] Rz = { { crz, -srz, 0 }, { srz, crz, 0 }, { 0, 0, 1 } };
            double[,] R = Mul(Rz, Mul(Ry, Rx));
            // R^T*T 的 z 分量（平面在相机坐标系下的高度）
            double rt = R[0, 2] * tx + R[1, 2] * ty + R[2, 2] * tz;

            double sc = D0(scale, 1.0);
            double[] rr = TD(rows), cc = TD(cols);
            int n = Math.Min(rr.Length, cc.Length);
            var xv = new double[n]; var yv = new double[n];
            for (int i = 0; i < n; i++)
            {
                double dx = sx * (cc[i] - cx) / focus;
                double dy = sy * (rr[i] - cy) / focus;
                double dz = 1.0;
                // (R^T*d)_z
                double rdz = R[0, 2] * dx + R[1, 2] * dy + R[2, 2] * dz;
                if (Math.Abs(rdz) < 1e-12) { xv[i] = 0; yv[i] = 0; continue; }
                double lambda = rt / rdz;
                double px = lambda * dx - tx, py = lambda * dy - ty, pz = lambda * dz - tz;
                // Pw = R^T * (λ d - T)
                double wx = R[0, 0] * px + R[1, 0] * py + R[2, 0] * pz;
                double wy = R[0, 1] * px + R[1, 1] * py + R[2, 1] * pz;
                xv[i] = wx * sc;   // 世界 X 对应列方向
                yv[i] = wy * sc;   // 世界 Y 对应行方向
            }
            x = CvD(xv); y = CvD(yv);
        }
        public static void Intensity(OpenCvDotNet.CvObject regions, OpenCvDotNet.CvObject image, out OpenCvDotNet.CvTuple mean, out OpenCvDotNet.CvTuple deviation) {
            var pts=RPoints(regions); var g=Gray(M(image)); double sum=0,sq=0;
            foreach(var p in pts){ int r=(int)Math.Round(p.X),c=(int)Math.Round(p.Y); double v=r>=0&&c>=0&&r<g.Height&&c<g.Width?GB(g, r, c):0; sum+=v; sq+=v*v; }
            double mn=pts.Count>0?sum/pts.Count:0;
            double dev=pts.Count>0?Math.Sqrt(Math.Max(0,sq/pts.Count-mn*mn)):0;
            mean=H1(mn); deviation=H1(dev);
        }
        public static void IntersectionLineCircle(OpenCvDotNet.CvTuple lineRow1, OpenCvDotNet.CvTuple lineColumn1, OpenCvDotNet.CvTuple lineRow2, OpenCvDotNet.CvTuple lineColumn2, OpenCvDotNet.CvTuple circleRow, OpenCvDotNet.CvTuple circleColumn, OpenCvDotNet.CvTuple circleRadius, OpenCvDotNet.CvTuple circleStartPhi, OpenCvDotNet.CvTuple circleEndPhi, OpenCvDotNet.CvTuple circlePointOrder, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column) {
            double r1=D0(lineRow1),c1=D0(lineColumn1),r2=D0(lineRow2),c2=D0(lineColumn2);
            double cr=D0(circleRow),cc=D0(circleColumn),rad=D0(circleRadius);
            double dy=r2-r1,dx=c2-c1,n=Math.Sqrt(dy*dy+dx*dx); var rs=new List<double>();var cs=new List<double>();
            if(n>1e-9){ double ux=dx/n,uy=dy/n; double fy=r1-cr,fx=c1-cc; double b=fy*uy+fx*ux; double disc=b*b-(fy*fy+fx*fx-rad*rad);
                if(disc>=0){ double t=-b-Math.Sqrt(disc);rs.Add(r1+uy*t);cs.Add(c1+ux*t);t=-b+Math.Sqrt(disc);rs.Add(r1+uy*t);cs.Add(c1+ux*t);} }
            row=CvD(rs.ToArray()); column=CvD(cs.ToArray());
        }
        public static void IntersectionLineContourXld(OpenCvDotNet.CvObject contour, OpenCvDotNet.CvTuple lineRow1, OpenCvDotNet.CvTuple lineColumn1, OpenCvDotNet.CvTuple lineRow2, OpenCvDotNet.CvTuple lineColumn2, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple isOverlapping) {
            double r1=D0(lineRow1),c1=D0(lineColumn1),r2=D0(lineRow2),c2=D0(lineColumn2);
            var rs=new List<double>();var cs=new List<double>();var ov=new List<double>();
            foreach(var cnt in Xld(contour)) for(int i=1;i<cnt.Length;i++)
            { double q=0; var a=cnt[i-1];var b=cnt[i];
                double den=(r2-r1)*(b.Y-a.Y)-(c2-c1)*(b.X-a.X);
                if(Math.Abs(den)>1e-9){ double t=((c2-c1)*(a.X-r1)-(r2-r1)*(a.Y-c1))/den;
                    if(t>=0&&t<=1){ rs.Add(a.X+t*(b.X-a.X)); cs.Add(a.Y+t*(b.Y-a.Y)); ov.Add(0); } } }
            row=CvD(rs.ToArray()); column=CvD(cs.ToArray()); isOverlapping=CvD(ov.ToArray());
        }
        public static void IntersectionLl(OpenCvDotNet.CvTuple rowA1, OpenCvDotNet.CvTuple columnA1, OpenCvDotNet.CvTuple rowA2, OpenCvDotNet.CvTuple columnA2, OpenCvDotNet.CvTuple rowB1, OpenCvDotNet.CvTuple columnB1, OpenCvDotNet.CvTuple rowB2, OpenCvDotNet.CvTuple columnB2, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple isParallel) {
            double a1=D0(rowA1),b1=D0(columnA1),a2=D0(rowA2),b2=D0(columnA2);
            double c1=D0(rowB1),d1=D0(columnB1),c2=D0(rowB2),d2=D0(columnB2);
            double den=(a2-a1)*(d2-d1)-(b2-b1)*(c2-c1);
            if(Math.Abs(den)<1e-9){ row=CvD(new double[0]);column=CvD(new double[0]);isParallel=H1(1); return; }
            double t=((d2-d1)*(c1-a1)-(c2-c1)*(d1-b1))/den;
            row=H1(a1+t*(a2-a1)); column=H1(b1+t*(b2-b1)); isParallel=H1(0);
        }
        public static void InvertImage(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageInvert) {
            // 原版 取反是“类型上限 - g”：8U 为 255-g、16U 为 65535-g、实型为 1.0-g。
            // BitwiseNot 只在无符号整型上与之一致，对 CV_32F 是位翻转（得到 NaN/垃圾值）。
            imageInvert = NewImg(InvertCore(M(image)));
        }

        internal static Mat InvertCore(Mat src) {
            double maxV = src.Depth() == MatType.CV_16U ? 65535.0
                        : src.Depth() == MatType.CV_32F || src.Depth() == MatType.CV_64F ? 1.0 : 255.0;
            var dst = new Mat();
            if (src.Depth() == MatType.CV_8U || src.Depth() == MatType.CV_16U) Cv2.BitwiseNot(src, dst);
            else Cv2.Subtract(new Scalar(maxV), src, dst);
            return dst;
        }
        public static void MeanImage(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageMean, OpenCvDotNet.CvTuple maskWidth, OpenCvDotNet.CvTuple maskHeight) {
            int w=Math.Max(1,I0(maskWidth,5)),h=Math.Max(1,I0(maskHeight,5));var r=new Mat();Cv2.Blur(M(image),r,new Size(w,h));imageMean=NewImg(r);
        }
        public static void MeasurePairs(OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple measureHandle, OpenCvDotNet.CvTuple sigma, OpenCvDotNet.CvTuple threshold, OpenCvDotNet.CvTuple transition, OpenCvDotNet.CvTuple select, out OpenCvDotNet.CvTuple rowEdgeFirst, out OpenCvDotNet.CvTuple columnEdgeFirst, out OpenCvDotNet.CvTuple amplitudeFirst, out OpenCvDotNet.CvTuple rowEdgeSecond, out OpenCvDotNet.CvTuple columnEdgeSecond, out OpenCvDotNet.CvTuple amplitudeSecond, out OpenCvDotNet.CvTuple intraDistance, out OpenCvDotNet.CvTuple interDistance) {
            rowEdgeFirst = new CvTuple(); columnEdgeFirst = new CvTuple(); amplitudeFirst = new CvTuple();
            rowEdgeSecond = new CvTuple(); columnEdgeSecond = new CvTuple(); amplitudeSecond = new CvTuple();
            intraDistance = new CvTuple(); interDistance = new CvTuple();
            CvMeasure mea = MeasureFrom(measureHandle);
            if (mea == null) return;
            mea.MeasurePairs(new CvImage(image), D0(sigma, 1), D0(threshold, 30),
                             S0(transition, "all"), S0(select, "all"),
                             out rowEdgeFirst, out columnEdgeFirst, out amplitudeFirst,
                             out rowEdgeSecond, out columnEdgeSecond, out amplitudeSecond,
                             out intraDistance, out interDistance);
        }
        public static void MeasurePos(OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple measureHandle, OpenCvDotNet.CvTuple sigma, OpenCvDotNet.CvTuple threshold, OpenCvDotNet.CvTuple transition, OpenCvDotNet.CvTuple select, out OpenCvDotNet.CvTuple rowEdge, out OpenCvDotNet.CvTuple columnEdge, out OpenCvDotNet.CvTuple amplitude, out OpenCvDotNet.CvTuple distance) {
            rowEdge = new CvTuple(); columnEdge = new CvTuple(); amplitude = new CvTuple(); distance = new CvTuple();
            CvMeasure mea = MeasureFrom(measureHandle);
            if (mea == null) return;
            mea.MeasurePos(new CvImage(image), D0(sigma, 1), D0(threshold, 30),
                           S0(transition, "all"), S0(select, "all"),
                           out rowEdge, out columnEdge, out amplitude, out distance);
        }
        public static void MedianImage(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageMedian, OpenCvDotNet.CvTuple maskType, OpenCvDotNet.CvTuple radius, OpenCvDotNet.CvTuple margin) {
            var r = MedianCore(M(image), S0(maskType, "square"), Math.Max(1, I0(radius, 1)), S0(margin, "mirrored"));
            imageMedian = NewImg(r);
        }
        /// <summary>median_image 共用实现：maskType 'circle'→圆盘核、'square'→方核；margin 'mirrored'/'continued'/数值。</summary>
        internal static Mat MedianCore(Mat m, string maskType, int radius, string margin)
        {
            if (m == null || m.Empty()) return new Mat();
            string t = (maskType ?? "square").ToLowerInvariant().Trim('\'');
            string mg = (margin ?? "mirrored").ToLowerInvariant().Trim('\'');
            if (t.Contains("square") && mg.StartsWith("mirror"))
            {
                // 方核 + 镜像边界：OpenCV MedianBlur 即方核（边界为复制，与镜像在 1 像素边界处差 1 行/列），走快速路径。
                var fast = new Mat(); Cv2.MedianBlur(m, fast, Math.Max(3, radius * 2 + 1) | 1); return fast;
            }
            // 多通道图按通道拆开分别做中值，再合并（避免把不同通道灰度混排）。
            if (m.Channels() > 1)
            {
                Mat[] chs = Cv2.Split(m);
                var outs = new Mat[chs.Length];
                for (int i = 0; i < chs.Length; i++) { outs[i] = MedianCore(chs[i], t, radius, mg); chs[i].Dispose(); }
                var merged = new Mat(); Cv2.Merge(outs, merged);
                foreach (var o in outs) o.Dispose();
                return merged;
            }
            BorderTypes bt = mg.StartsWith("mirror") ? BorderTypes.Reflect
                           : (mg.StartsWith("cont") ? BorderTypes.Replicate : BorderTypes.Constant);
            double borderVal = double.TryParse(mg, out double bv) ? bv : 0;
            int rad = Math.Max(1, radius);
            // 预生成核偏移
            var offs = new List<Point>();
            for (int dy = -rad; dy <= rad; dy++)
                for (int dx = -rad; dx <= rad; dx++)
                    if (!t.Contains("circle") || dx * dx + dy * dy <= rad * rad) offs.Add(new Point(dx, dy));
            var dst = new Mat(m.Rows, m.Cols, m.Type());
            if (m.Depth() == MatType.CV_8U)
            {
                using (var padded = new Mat())
                {
                    Cv2.CopyMakeBorder(m, padded, rad, rad, rad, rad, bt, new Scalar(borderVal));
                    padded.GetArray(out byte[] pd);
                    var dd = new byte[pd.Length];
                    int w = padded.Cols, h = padded.Rows;
                    var vals = new List<byte>(offs.Count);
                    for (int y = 0; y < h - 2 * rad; y++)
                    {
                        int rowBase = (y + rad) * w;
                        for (int x = 0; x < w - 2 * rad; x++)
                        {
                            vals.Clear();
                            int cBase = rowBase + x + rad;
                            for (int o = 0; o < offs.Count; o++) vals.Add(pd[cBase + offs[o].Y * w + offs[o].X]);
                            vals.Sort();
                            dd[y * (w - 2 * rad) + x] = vals[vals.Count / 2];
                        }
                    }
                    dst.SetArray(dd);
                }
            }
            else
            {
                // 非 8U 深度：退化用方核中值（生产中值滤波均用于预处理后的 8U 灰度图）。
                Cv2.MedianBlur(m, dst, Math.Max(3, rad * 2 + 1) | 1);
            }
            return dst;
        }
        public static void MinMaxGray(OpenCvDotNet.CvObject regions, OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple percent, out OpenCvDotNet.CvTuple min, out OpenCvDotNet.CvTuple max, out OpenCvDotNet.CvTuple range) {
            // 原版：percent>0 时两端各剔除 percent/2 % 的极值再取 min/max（抗飞点），
            // 原实现忽略该参数，percent 传了也不生效。
            var pts=RPoints(regions);var g=Gray(M(image));var vals=new List<double>();
            foreach(var p in pts){int r=(int)Math.Round(p.X),c=(int)Math.Round(p.Y);
                if(r>=0&&c>=0&&r<g.Height&&c<g.Width)vals.Add(GB(g, r, c));}
            double mn=0,mx=0;
            if(vals.Count>0){
                int trim=(int)Math.Floor(vals.Count*Math.Max(0,D0(percent,0))/100.0/2.0);
                if(trim>0){vals.Sort();mn=vals[trim];mx=vals[vals.Count-1-trim];}
                else{mn=vals[0];mx=vals[0];foreach(var v in vals){if(v<mn)mn=v;if(v>mx)mx=v;}}
            }
            min=H1(mn);max=H1(mx);range=H1(mx-mn);
        }
        public static void MirrorImage(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageMirror, OpenCvDotNet.CvTuple mode) {
            // 原版 mirror_image: 'row' = 上下翻转（行方向镜像）、'column' = 左右翻转、
            // 'diagonal' = 沿主对角线转置、'anti_diagonal' = 沿副对角线转置。
            // OpenCV FlipMode: 0 = 绕 x 轴（上下）、1 = 绕 y 轴（左右）、-1 = 双向。
            string m = S0(mode, "row").ToLowerInvariant();
            var src = M(image); var r = new Mat();
            if (m.StartsWith("diag") || m.StartsWith("anti"))
            {
                var t = new Mat(); Cv2.Transpose(src, t); src = t;
                if (m.StartsWith("anti")) Cv2.Flip(src, r, (FlipMode)(-1)); else t.CopyTo(r);
                t.Dispose();
            }
            else
            {
                int fc = m.StartsWith("col") ? 1 : 0;
                Cv2.Flip(src, r, (FlipMode)fc);
            }
            imageMirror = NewImg(r);
        }
        public static void Opening(OpenCvDotNet.CvObject region, OpenCvDotNet.CvObject structElement, out OpenCvDotNet.CvObject regionOpening) {
            var r=new Mat();Cv2.MorphologyEx(Mask(M(region)),r,MorphTypes.Open,Mask(M(structElement)));regionOpening=NewReg(r);
        }
        public static void OpenWindow(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple width, OpenCvDotNet.CvTuple height, OpenCvDotNet.CvTuple fatherWindow, OpenCvDotNet.CvTuple mode, OpenCvDotNet.CvTuple machine, out OpenCvDotNet.CvTuple windowHandle) {
            var w=new CvWindow(I0(row),I0(column),I0(width),I0(height),fatherWindow,S0(mode,"visible"),S0(machine,""));
            windowHandle=new CvTuple((CvHandle)w); var s=WS(windowHandle); s.Row=I0(row);s.Column=I0(column);s.Width=I0(width);s.Height=I0(height);
        }
        public static void OverpaintRegion(OpenCvDotNet.CvObject image, OpenCvDotNet.CvObject region, OpenCvDotNet.CvTuple grayval, OpenCvDotNet.CvTuple type) {
            var m=M(image);var mask=Mask(M(region));double v=D0(grayval,0);
            var pts=NZ(mask);if(pts!=null)foreach(var p in pts){int r=(int)Math.Round(p.X),c=(int)Math.Round(p.Y);if(r>=0&&c>=0&&r<m.Height&&c<m.Width)
                { if(m.Channels()==1)SB(m, r, c, (byte)Math.Max(0,Math.Min(255,v))); else SB(m,r,c,(byte)v); }}
        }
        public static void PaintRegion(OpenCvDotNet.CvObject region, OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageResult, OpenCvDotNet.CvTuple grayval, OpenCvDotNet.CvTuple type) {
            var m=M(image).Clone();var pts=NZ(Mask(M(region)));double v=D0(grayval,0);
            if(pts!=null)foreach(var p in pts){int r=(int)Math.Round(p.X),c=(int)Math.Round(p.Y);if(r>=0&&c>=0&&r<m.Height&&c<m.Width)SB(m, r, c, (byte)Math.Max(0,Math.Min(255,v)));}
            imageResult=NewImg(m);
        }
        public static void ProjectionPl(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2, out OpenCvDotNet.CvTuple rowProj, out OpenCvDotNet.CvTuple colProj) {
            double r=D0(row),c=D0(column),r1=D0(row1),c1=D0(column1),r2=D0(row2),c2=D0(column2);
            double dy=r2-r1,dx=c2-c1,n=dx*dx+dy*dy;
            if(n<1e-9){rowProj=H1(r);colProj=H1(c);return;}
            double t=((r-r1)*dy+(c-c1)*dx)/n;rowProj=H1(r1+t*dy);colProj=H1(c1+t*dx);
        }
        public static void QueryFont(OpenCvDotNet.CvTuple windowHandle, out OpenCvDotNet.CvTuple font) {
            var fonts=new List<string>(); fonts.Add("Default");
            try{ foreach(var f in FontFamily.Families) fonts.Add(f.Name); }catch{}
            font=CvS(fonts.ToArray());
        }
        public static void ReadImage(out OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple fileName) {
            string fn=S0(fileName);
            try{ // Unchanged 保留原位深（16bit TIFF/PNG 不再被折成 8UC3）——相机存图/导入图片都依赖这一行为
                 // 中文等非 ASCII 路径 OpenCV ImRead 读不出，统一走 CvImageIo（字节+ImDecode）
                image=NewImg(CvImageIo.ReadMat(fn)); }
            catch{ image=NewImg(new Mat(1,1,MatType.CV_8UC1,new Scalar(0))); }
        }
        public static void ReadObject(out OpenCvDotNet.CvObject objectVal, OpenCvDotNet.CvTuple fileName) {
            try{ CvObject tmp; ReadImage(out tmp,fileName); objectVal=tmp; }
            catch{ objectVal=NewObjs(new List<CvObject>()); }
        }
        public static void ReadTuple(OpenCvDotNet.CvTuple fileName, out OpenCvDotNet.CvTuple tuple) {
            var vals=new List<object>();
            try{ foreach(var line in File.ReadAllLines(S0(fileName)))
                { if(line.Length<2)continue; string tag=line.Substring(0,1); string v=line.Substring(1);
                  if(tag=="s")vals.Add(v); else { double d; double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out d); vals.Add(d); } } }catch{}
            tuple=new CvTuple(vals.ToArray());
        }
        public static void ReduceDomain(OpenCvDotNet.CvObject image, OpenCvDotNet.CvObject region, out OpenCvDotNet.CvObject imageReduced) {
            var m=M(image);var mask=Mask(M(region));var pts=NZ(mask);
            if(pts==null||pts.Length==0){ imageReduced=NewImg(new Mat(1,1,m.Type(),new Scalar(0))); return; }
            // NZ 返回的 Point2d 中 X=row、Y=column；OpenCV 的 Rect 是 (x=col, y=row)。此前此处把行列写反，导致裁剪窗口行列互换。
            int r1=(int)pts.Min(p=>p.X), c1=(int)pts.Min(p=>p.Y);
            int r2=(int)pts.Max(p=>p.X), c2=(int)pts.Max(p=>p.Y);
            r1=Math.Max(0,Math.Min(m.Height-1,r1)); c1=Math.Max(0,Math.Min(m.Width-1,c1));
            r2=Math.Max(0,Math.Min(m.Height-1,r2)); c2=Math.Max(0,Math.Min(m.Width-1,c2));
            if(r2<r1||c2<c1){ imageReduced=NewImg(new Mat(1,1,m.Type(),new Scalar(0))); return; }
            var roi=new Mat(m,new Rect(c1,r1,c2-c1+1,r2-r1+1)); imageReduced=NewImg(roi.Clone());
        }
        public static void RotateImage(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageRotate, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple interpolation) {
            // 原版 rotate_image：绕图像中心旋转，**输出与输入同尺寸**（越界裁掉）；
            // phi 为 原版 约定（正角在屏幕上顺时针）。OpenCV getRotationMatrix2D 正角是逆时针，
            // 故取 -phi。原实现用 RotateBound 扩了画布且方向相反，输出尺寸还与 原版 不一致。
            var src = M(image);
            var dst = new Mat(src.Rows, src.Cols, src.Type(), new Scalar(0));
            var rm = Cv2.GetRotationMatrix2D(new Point2f(src.Cols / 2f, src.Rows / 2f), -D0(phi) * 180.0 / Math.PI, 1.0);
            Cv2.WarpAffine(src, dst, rm, new Size(src.Cols, src.Rows));
            imageRotate = NewImg(dst);
        }
        public static void ScaleImage(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageScaled, OpenCvDotNet.CvTuple mult, OpenCvDotNet.CvTuple add) {
            var m=M(image);var r=new Mat();m.ConvertTo(r,m.Type(),D0(mult,1),D0(add,0));imageScaled=NewImg(r);
        }
        public static void SelectShapeStd(OpenCvDotNet.CvObject regions, out OpenCvDotNet.CvObject selectedRegions, OpenCvDotNet.CvTuple shape, OpenCvDotNet.CvTuple percent) {
            // 与实例入口共用同一实现（feature + percent 容差），避免两入口语义走散。
            var wrapper = new CvRegion();
            foreach (var o in Objs(regions)) wrapper._items.Add(o);
            var sel = wrapper.SelectShapeStd(S0(shape, "max_area"), D0(percent, 0));
            var list = new List<CvObject>();
            if (sel._items.Count > 0) list.AddRange(sel._items);
            else if (sel.FirstMat() != null && !sel.FirstMat().Empty()) list.Add(sel);
            selectedRegions = NewObjs(list);
        }
        public static void SendData(OpenCvDotNet.CvTuple socket, OpenCvDotNet.CvTuple format, OpenCvDotNet.CvTuple data, OpenCvDotNet.CvTuple to) { /* 跨进程数据发送在单进程 OpenCV 兼容层中为空操作 */
        }
        public static void SerializeImage(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvTuple serializedItemHandle) {
            var m=M(image);byte[] buf=MatBytes(m);serializedItemHandle=NewHandle(buf);
        }
        public static void SerializeObject(OpenCvDotNet.CvObject objectVal, out OpenCvDotNet.CvTuple serializedItemHandle) {
            var bytes=new List<byte>();foreach(var o in Objs(objectVal)){var m=M(o);if(!m.Empty())bytes.AddRange(MatBytes(m));}
            serializedItemHandle=NewHandle(bytes.ToArray());
        }
        public static void SetColor(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple color) {
            WS(windowHandle).Color=S0(color,"black");CallWin(windowHandle,w=>w.SetColor(color));
        }
        public static void SetColored(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple numberOfColors) { CallWin(windowHandle,w=>w.SetColored(I0(numberOfColors,3)));
        }
        public static void SetDraw(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple mode) {
            WS(windowHandle).Draw=S0(mode,"margin");CallWin(windowHandle,w=>w.SetDraw(S0(mode,"margin")));
        }
        public static void SetFont(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple font) {
            WS(windowHandle).Font=S0(font,"");CallWin(windowHandle,w=>w.SetFont(S0(font,"")));
        }
        public static void SetLineStyle(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple style) { CallWin(windowHandle,w=>w.SetLineStyle(style));
        }
        public static void SetLineWidth(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple width) { CallWin(windowHandle,w=>w.SetLineWidth(D0(width,1)));
        }
        public static void SetLut(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple lookUpTable) { CallWin(windowHandle,w=>w.SetLut(S0(lookUpTable,"default")));
        }
        public static void SetMetrologyModelImageSize(OpenCvDotNet.CvTuple metrologyHandle, OpenCvDotNet.CvTuple width, OpenCvDotNet.CvTuple height) {
            var md=CvData<MetData>(metrologyHandle)??new MetData();md.Width=I0(width,1);md.Height=I0(height,1);
            Handles[Hid(metrologyHandle)]=md;
        }
        public static void SetMetrologyObjectParam(OpenCvDotNet.CvTuple metrologyHandle, OpenCvDotNet.CvTuple index, OpenCvDotNet.CvTuple genParamName, OpenCvDotNet.CvTuple genParamValue) {
            var md = CvData<MetData>(metrologyHandle); if (md == null) return;
            foreach (var o in MetSelect(md, S0(index, "all"))) ApplyMetParams(o, genParamName, genParamValue);
        }
        private static List<MetObject> MetSelect(MetData md, string index)
        {
            string k = (index ?? "all").Trim().ToLowerInvariant();
            if (k.Length == 0 || k == "all") return md.Objects;
            int i;
            if (int.TryParse(k, out i))
                return i >= 0 && i < md.Objects.Count ? new List<MetObject> { md.Objects[i] } : new List<MetObject>();
            return md.Objects;
        }
        public static void SetMshape(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple cursor) { CallWin(windowHandle,w=>w.SetMshape(S0(cursor,"default")));
        }
        public static void SetPaint(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple mode) { CallWin(windowHandle,w=>w.SetPaint(mode));
        }
        public static void SetPart(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2) {
            var s=WS(windowHandle);s.Row=I0(row1);s.Column=I0(column1);s.Width=Math.Max(1,I0(column2)-I0(column1)+1);s.Height=Math.Max(1,I0(row2)-I0(row1)+1);
            CallWin(windowHandle,w=>w.SetPart(I0(row1),I0(column1),I0(row2),I0(column2)));
        }
        public static void SetRgb(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple red, OpenCvDotNet.CvTuple green, OpenCvDotNet.CvTuple blue) {
            // 原版 的窗口颜色是单一状态：set_rgb 之后 get_rgb 必须读回同样的值
            WS(windowHandle).Color = RgbToColorString(I0(red,0), I0(green,0), I0(blue,0));
            CallWin(windowHandle,w=>w.SetRgb(red,green,blue));
        }
        public static void SetRgba(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple red, OpenCvDotNet.CvTuple green, OpenCvDotNet.CvTuple blue, OpenCvDotNet.CvTuple alpha) { CallWin(windowHandle,w=>w.SetRgba(red,green,blue,alpha));
        }
        public static void SetShape(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple shape) { CallWin(windowHandle,w=>w.SetShape(S0(shape,"rectangle1")));
        }
        public static void SetSystem(OpenCvDotNet.CvTuple systemParameter, OpenCvDotNet.CvTuple value) {
            lock(_lock){SysParams[S0(systemParameter).ToLowerInvariant()]=S0(value);}
        }
        public static void SetTposition(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column) {
            CallWin(windowHandle,w=>w.SetTposition(I0(row),I0(column)));
        }
        public static void SetWindowExtents(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple width, OpenCvDotNet.CvTuple height) {
            var s=WS(windowHandle);s.Row=I0(row);s.Column=I0(column);s.Width=I0(width);s.Height=I0(height);
            CallWin(windowHandle,w=>w.SetWindowExtents(I0(row),I0(column),I0(width),I0(height)));
        }
        public static void ShapeTrans(OpenCvDotNet.CvObject region, out OpenCvDotNet.CvObject regionTrans, OpenCvDotNet.CvTuple type) {
            var pts=RPoints(region);var m=Mask(M(region));string t=S0(type,"rectangle2").ToLowerInvariant();
            if(pts.Count==0){ regionTrans=NewReg(new Mat(1,1,MatType.CV_8UC1,new Scalar(0))); return; }
            // 区域掩膜以"绝对坐标"存放。此前输出画布从 0 开始、内容却按绝对坐标画，
            // 区域一旦远离原点（生产里 MeasureLine 的 ROI 就是）结果直接画到画布外变空区。
            double maxR = 0, maxC = 0;
            foreach(var p in pts){ if(p.X>maxR)maxR=p.X; if(p.Y>maxC)maxC=p.Y; }
            if(t.Contains("circle"))
            { double rr,cc,rad;FitCircle(pts,out rr,out cc,out rad);
              int h=Math.Max(1,(int)Math.Ceiling(maxR+rad)+2),w=Math.Max(1,(int)Math.Ceiling(maxC+rad)+2);
              var cm=new Mat(h,w,MatType.CV_8UC1,new Scalar(0));
              Cv2.Circle(cm,new Point((int)Math.Round(cc),(int)Math.Round(rr)),(int)Math.Round(rad),new Scalar(255),-1);regionTrans=NewReg(cm);}
            else if(t.Contains("rectangle2")&&pts.Count>2)
            { var rc=Cv2.MinAreaRect(pts.Select(p=>new Point2f((float)p.Y,(float)p.X)).ToArray());
              var box=rc.Points(); // Point2f: X=col, Y=row
              int h=Math.Max(1,(int)Math.Ceiling(maxR)+2),w=Math.Max(1,(int)Math.Ceiling(maxC)+2);
              var rm=new Mat(h,w,MatType.CV_8UC1,new Scalar(0));
              Cv2.FillConvexPoly(rm,box.Select(q=>new Point((int)Math.Round(q.X),(int)Math.Round(q.Y))).ToArray(),new Scalar(255));
              regionTrans=NewReg(rm); }
            else regionTrans=NewReg(m);
        }
        public static void SmallestCircle(OpenCvDotNet.CvObject regions, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple radius) {
            var pts=RPoints(regions);
            if(pts.Count==0){row=new CvTuple();column=new CvTuple();radius=new CvTuple();return;}
            var pf=new Point2f[pts.Count];
            for(int i=0;i<pts.Count;i++) pf[i]=new Point2f((float)pts[i].Y,(float)pts[i].X);
            Point2f ctr; float rad;
            Cv2.MinEnclosingCircle(pf, out ctr, out rad);
            row=H1(ctr.Y); column=H1(ctr.X); radius=H1(rad);
        }
        public static void SmallestRectangle2(OpenCvDotNet.CvObject regions, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple phi, out OpenCvDotNet.CvTuple length1, out OpenCvDotNet.CvTuple length2) {
            var pts=RPoints(regions);
            if(pts.Count==0){row=column=phi=length1=length2=new CvTuple();return;}
            var ps=pts.Select(p=>new Point((int)Math.Round(p.Y),(int)Math.Round(p.X))).ToArray();
            var rc=Cv2.MinAreaRect(ps);
            // 原版 官方语义（help: smallest_rectangle2）：Length2 <= Length1 恒成立，
            // Length1 是**长边**的一半，Phi 是长边（Length1 方向）与列轴的夹角，归一化到 (-pi/2, pi/2]。
            // 此前实现把长/短边搞反（length1=短边），依赖 length1>=length2 的下游逻辑（长边测量等）会错。
            // 不直接用 rc.Angle（OpenCV 各版本角度约定不一致），改为从角点向量求长边方向——与约定无关。
            var q = rc.Points();
            // 4 条边长成对出现（[L,L,W,W]），排序后取 [0]=长边、[2]=短边，避免把第二条长边误当短边。
            var edgeLens = new (double len, double dr, double dc)[4];
            for (int i = 0; i < 4; i++)
            {
                var p1 = q[i]; var p2 = q[(i + 1) & 3];
                double dr = p2.Y - p1.Y, dc = p2.X - p1.X;
                edgeLens[i] = (Math.Sqrt(dr * dr + dc * dc), dr, dc);
            }
            var sorted = edgeLens.OrderByDescending(e => e.len).ToArray();
            double a = sorted[0].len / 2.0 + 0.5;    // 长边半长（像素口径含端点，故 +0.5）
            double b = sorted[2].len / 2.0 + 0.5;    // 短边半长
            double bdr = sorted[0].dr, bdc = sorted[0].dc;
            double ph = Math.Atan2(bdr, bdc);
            while (ph <= -Math.PI / 2) ph += Math.PI;
            while (ph > Math.PI / 2) ph -= Math.PI;
            row=H1(rc.Center.Y);column=H1(rc.Center.X);phi=H1(ph);
            length1=H1(a);length2=H1(b);
        }
        public static void SmoothImage(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject imageSmooth, OpenCvDotNet.CvTuple filter, OpenCvDotNet.CvTuple alpha) {
            var r = SmoothCore(Gray(M(image)), S0(filter, "deriche2"), D0(alpha, 0.5));
            imageSmooth = NewImg(r);
        }
        /// <summary>smooth_image 共用实现（静态/实例两入口统一走这里）。</summary>
        internal static Mat SmoothCore(Mat g, string filter, double alpha) {
            // 原版 官方等价换算（help: smooth_image）：
            //   'gauss'    : Alpha 即高斯 σ；
            //   'deriche2' = Alpha(deriche1)/2 可比 → σ(deriche2) = 1.77/(2·Alpha) = 0.885/Alpha；
            //   'shen'     同 deriche2。
            // 此前 filter 参数被忽略、把 Alpha 当 σ 直接用：生产 smooth_image('deriche2',0.5)
            // 实际应得到 σ≈1.77，旧实现只给 0.5，平滑强度差 3.5 倍。
            var r = new Mat();
            string f = (filter ?? "deriche2").ToLowerInvariant().Trim('\'');
            double a = Math.Max(1e-6, alpha);
            double sigma;
            if (f.Contains("gauss")) sigma = a;
            else if (f.Contains("deriche1")) sigma = 1.77 / a;
            else sigma = 0.885 / a;
            sigma = Math.Max(0.4, Math.Min(20.0, sigma));
            int k = Math.Max(3, (int)Math.Ceiling(3 * sigma)) * 2 + 1; if (k > 61) k = 61;
            Cv2.GaussianBlur(g, r, new Size(k, k), sigma);
            return r;
        }
        public static void TestRegionPoint(OpenCvDotNet.CvObject regions, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple isInside) {
            double[] rr=TD(row),cc=TD(column);var m=Mask(M(regions));var res=new double[Math.Min(rr.Length,cc.Length)];
            for(int i=0;i<res.Length;i++){int r=(int)Math.Round(rr[i]),c=(int)Math.Round(cc[i]);res[i]=r>=0&&c>=0&&r<m.Height&&c<m.Width&&GB(m, r, c)>0?1:0;}
            isInside=CvD(res);
        }
        public static void Threshold(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject region, OpenCvDotNet.CvTuple minGray, OpenCvDotNet.CvTuple maxGray) {
            // 原版 语义：MinGray <= g <= MaxGray（闭区间，两端都含）。
            // 原实现把 MaxGray 当成 OpenCV 的 maxval 传进去，上限整个失效、下限变成“严格大于”。
            Mat g = Gray(M(image));
            if (g == null || g.Empty()) { region = NewReg(new Mat(1, 1, MatType.CV_8UC1, new Scalar(0))); return; }
            // 灰度值是整数，MinGray/MaxGray 可以带小数：等价于 [ceil(MinGray), floor(MaxGray)]。
            double lo = Math.Ceiling(D0(minGray, 0));
            double hi = Math.Floor(D0(maxGray, 255));
            double maxVal = g.Depth() == MatType.CV_16U ? 65535.0 : 255.0;
            Mat r = new Mat();
            if (hi < lo || hi < 0 || lo > maxVal)
            {
                r = new Mat(g.Size(), MatType.CV_8UC1, new Scalar(0));
            }
            else
            {
                if (lo < 0) lo = 0;
                if (hi > maxVal) hi = maxVal;
                Cv2.InRange(g, new Scalar(lo), new Scalar(hi), r);
            }
            region = NewReg(r);
        }
        public static void TransFromRgb(OpenCvDotNet.CvObject imageRed, OpenCvDotNet.CvObject imageGreen, OpenCvDotNet.CvObject imageBlue, out OpenCvDotNet.CvObject imageResult1, out OpenCvDotNet.CvObject imageResult2, out OpenCvDotNet.CvObject imageResult3, OpenCvDotNet.CvTuple colorSpace) {
            // 原版 语义：输入为 R、G、B 三张单通道图，输出为指定色彩空间的三张“单通道”图。
            // 内部 Mat 为 BGR 顺序，所以合并时按 b,g,r 排列。
            var rm=Gray(M(imageRed));var gm=Gray(M(imageGreen));var bm=Gray(M(imageBlue));
            var bgr=new Mat();Cv2.Merge(new[]{bm,gm,rm},bgr);
            string cs=S0(colorSpace,"rgb").Trim().Trim('\'').ToLowerInvariant();
            Mat r1,r2,r3;
            if(cs.StartsWith("hsv")) Slice3(bgr,ColorConversionCodes.BGR2HSV_FULL,out r1,out r2,out r3);
            else if(cs.StartsWith("hls")) Slice3(bgr,ColorConversionCodes.BGR2HLS_FULL,out r1,out r2,out r3);
            else if(cs.StartsWith("hsi")) RgbToHsi(bgr,out r1,out r2,out r3);
            else if(cs.StartsWith("yuv")) Slice3(bgr,ColorConversionCodes.BGR2YUV,out r1,out r2,out r3);
            else if(cs.StartsWith("cielab")||cs.StartsWith("lab")) Slice3(bgr,ColorConversionCodes.BGR2Lab,out r1,out r2,out r3);
            else if(cs.StartsWith("gray")){r1=Gray(bgr);r2=new Mat(r1.Size(),MatType.CV_8UC1,new Scalar(0));r3=r2.Clone();}
            else {r1=rm.Clone();r2=gm.Clone();r3=bm.Clone();}
            imageResult1=NewImg(r1);imageResult2=NewImg(r2);imageResult3=NewImg(r3);
        }
        public static void TupleAbs(OpenCvDotNet.CvTuple t, out OpenCvDotNet.CvTuple abs) { abs=CvD(TD(t).Select(Math.Abs).ToArray());
        }
        public static void TupleAcos(OpenCvDotNet.CvTuple t, out OpenCvDotNet.CvTuple ACos) { ACos=CvD(TD(t).Select(Math.Acos).ToArray());
        }
        public static void TupleAdd(OpenCvDotNet.CvTuple s1, OpenCvDotNet.CvTuple s2, out OpenCvDotNet.CvTuple sum) { var a=TD(s1); var b=TD(s2);var r=new double[Math.Max(a.Length,b.Length)];for(int i=0;i<r.Length;i++)r[i]=D0At(a,i)+D0At(b,i);sum=CvD(r);
        }
        public static void TupleAnd(OpenCvDotNet.CvTuple t1, OpenCvDotNet.CvTuple t2, out OpenCvDotNet.CvTuple and) { var a=TD(t1); var b=TD(t2);var r=new int[Math.Max(a.Length,b.Length)];for(int i=0;i<r.Length;i++)r[i]=((int)D0At(a,i))&((int)D0At(b,i));and=CvI(r);
        }
        public static void TupleAsin(OpenCvDotNet.CvTuple t, out OpenCvDotNet.CvTuple ASin) { ASin=CvD(TD(t).Select(Math.Asin).ToArray());
        }
        public static void TupleBor(OpenCvDotNet.CvTuple t1, OpenCvDotNet.CvTuple t2, out OpenCvDotNet.CvTuple BOr) { var a=TD(t1); var b=TD(t2);var r=new int[Math.Max(a.Length,b.Length)];for(int i=0;i<r.Length;i++)r[i]=((int)D0At(a,i))|((int)D0At(b,i));BOr=CvI(r);
        }
        public static void TupleConcat(OpenCvDotNet.CvTuple t1, OpenCvDotNet.CvTuple t2, out OpenCvDotNet.CvTuple concat) {
            double[] a=TD(t1),b=TD(t2);
            if(TS(t1).Length>0&&TS(t2).Length>0&&(S0(t1).Length>0||S0(t2).Length>0))
            { var sa=new List<string>(TS(t1));sa.AddRange(TS(t2));concat=CvS(sa.ToArray()); }
            else { var r=new double[a.Length+b.Length];Array.Copy(a,r,a.Length);Array.Copy(b,0,r,a.Length,b.Length);concat=CvD(r); }
        }
        public static void TupleCos(OpenCvDotNet.CvTuple t, out OpenCvDotNet.CvTuple cos) { cos=CvD(TD(t).Select(Math.Cos).ToArray());
        }
        public static void TupleDeg(OpenCvDotNet.CvTuple rad, out OpenCvDotNet.CvTuple deg) { deg=CvD(TD(rad).Select(v=>v*180.0/Math.PI).ToArray());
        }
        public static void TupleEqual(OpenCvDotNet.CvTuple t1, OpenCvDotNet.CvTuple t2, out OpenCvDotNet.CvTuple equal) {
            double[] a=TD(t1),b=TD(t2);var r=new int[Math.Max(a.Length,b.Length)];for(int i=0;i<r.Length;i++)r[i]=Math.Abs(D0At(a,i)-D0At(b,i))<1e-9?1:0;equal=CvI(r);
        }
        public static void TupleFind(OpenCvDotNet.CvTuple tuple, OpenCvDotNet.CvTuple toFind, out OpenCvDotNet.CvTuple indices) {
            double[] a=TD(tuple),b=TD(toFind);var idx=new List<int>();
            foreach(var v in b)for(int i=0;i<a.Length;i++)if(Math.Abs(a[i]-v)<1e-9){idx.Add(i);break;}
            if(idx.Count==0)idx.Add(-1);indices=CvI(idx.ToArray());
        }
        public static void TupleFindFirst(OpenCvDotNet.CvTuple tuple, OpenCvDotNet.CvTuple toFind, out OpenCvDotNet.CvTuple index) {
            double[] a=TD(tuple);double v=D0(toFind);int k=-1;for(int i=0;i<a.Length;i++)if(Math.Abs(a[i]-v)<1e-9){k=i;break;}index=H1(k);
        }
        public static void TupleGenConst(OpenCvDotNet.CvTuple length, OpenCvDotNet.CvTuple constVal, out OpenCvDotNet.CvTuple newtuple) {
            int n=Math.Max(0,I0(length,0));var r=new double[n];double v=D0(constVal);for(int i=0;i<n;i++)r[i]=v;newtuple=CvD(r);
        }
        public static void TupleGreater(OpenCvDotNet.CvTuple t1, OpenCvDotNet.CvTuple t2, out OpenCvDotNet.CvTuple greater) {
            var a=TD(t1); var b=TD(t2);var r=new int[Math.Max(a.Length,b.Length)];for(int i=0;i<r.Length;i++)r[i]=D0At(a,i)>D0At(b,i)?1:0;greater=CvI(r);
        }
        public static void TupleGreaterEqual(OpenCvDotNet.CvTuple t1, OpenCvDotNet.CvTuple t2, out OpenCvDotNet.CvTuple greatereq) {
            var a=TD(t1); var b=TD(t2);var r=new int[Math.Max(a.Length,b.Length)];for(int i=0;i<r.Length;i++)r[i]=D0At(a,i)>=D0At(b,i)?1:0;greatereq=CvI(r);
        }
        public static void TupleInt(OpenCvDotNet.CvTuple t, out OpenCvDotNet.CvTuple intVal) { intVal=CvI(TD(t).Select(v=>(int)Math.Round(v)).ToArray());
        }
        public static void TupleLength(OpenCvDotNet.CvTuple tuple, out OpenCvDotNet.CvTuple length) { int n;try{n=tuple.TupleLength();}catch{try{n=tuple.Length;}catch{n=TD(tuple).Length;}}length=H1(n);
        }
        public static void TupleMax(OpenCvDotNet.CvTuple tuple, out OpenCvDotNet.CvTuple max) { var a=TD(tuple);max=a.Length>0?H1(a.Max()):new CvTuple();
        }
        public static void TupleMean(OpenCvDotNet.CvTuple tuple, out OpenCvDotNet.CvTuple mean) { var a=TD(tuple);mean=a.Length>0?H1(a.Average()):new CvTuple();
        }
        public static void TupleMedian(OpenCvDotNet.CvTuple tuple, out OpenCvDotNet.CvTuple median) {
            var a=TD(tuple);if(a.Length==0){median=new CvTuple();return;}Array.Sort(a);median=H1(a.Length%2==1?a[a.Length/2]:(a[a.Length/2-1]+a[a.Length/2])/2);
        }
        public static void TupleMin(OpenCvDotNet.CvTuple tuple, out OpenCvDotNet.CvTuple min) { var a=TD(tuple);min=a.Length>0?H1(a.Min()):new CvTuple();
        }
        public static void TupleMult(OpenCvDotNet.CvTuple p1, OpenCvDotNet.CvTuple p2, out OpenCvDotNet.CvTuple prod) {
            var a=TD(p1); var b=TD(p2);var r=new double[Math.Max(a.Length,b.Length)];for(int i=0;i<r.Length;i++)r[i]=D0At(a,i)*D0At(b,i);prod=CvD(r);
        }
        public static void TupleNotEqual(OpenCvDotNet.CvTuple t1, OpenCvDotNet.CvTuple t2, out OpenCvDotNet.CvTuple nequal) {
            var a=TD(t1); var b=TD(t2);var r=new int[Math.Max(a.Length,b.Length)];for(int i=0;i<r.Length;i++)r[i]=Math.Abs(D0At(a,i)-D0At(b,i))<1e-9?0:1;nequal=CvI(r);
        }
        public static void TupleOr(OpenCvDotNet.CvTuple t1, OpenCvDotNet.CvTuple t2, out OpenCvDotNet.CvTuple or) {
            var a=TD(t1); var b=TD(t2);var r=new int[Math.Max(a.Length,b.Length)];for(int i=0;i<r.Length;i++)r[i]=((int)D0At(a,i))|((int)D0At(b,i));or=CvI(r);
        }
        public static void TupleRad(OpenCvDotNet.CvTuple deg, out OpenCvDotNet.CvTuple rad) { rad=CvD(TD(deg).Select(v=>v*Math.PI/180.0).ToArray());
        }
        public static void TupleRegexpMatch(OpenCvDotNet.CvTuple data, OpenCvDotNet.CvTuple expression, out OpenCvDotNet.CvTuple matches) {
            var ss=TS(data);string ex=S0(expression,".*");var ms=new List<string>();
            try{foreach(var s in ss)if(Regex.IsMatch(s??"",ex))ms.Add(s);}catch{}
            matches=CvS(ms.ToArray());
        }
        public static void TupleRegexpSelect(OpenCvDotNet.CvTuple data, OpenCvDotNet.CvTuple expression, out OpenCvDotNet.CvTuple selection) { TupleRegexpMatch(data,expression,out selection);
        }
        public static void TupleSelect(OpenCvDotNet.CvTuple tuple, OpenCvDotNet.CvTuple index, out OpenCvDotNet.CvTuple selected) {
            double[] a=TD(tuple),ix=TD(index);var r=new double[ix.Length];
            for(int i=0;i<ix.Length;i++){int k=(int)Math.Round(ix[i]);if(k<0)k+=a.Length;r[i]=k>=0&&k<a.Length?a[k]:0;}
            selected=CvD(r);
        }
        public static void TupleSelectRange(OpenCvDotNet.CvTuple tuple, OpenCvDotNet.CvTuple leftindex, OpenCvDotNet.CvTuple rightindex, out OpenCvDotNet.CvTuple selected) {
            var a=TD(tuple);int l=I0(leftindex),u=I0(rightindex);var first=new List<double>();
            if(l>=0&&u>=l&&u<a.Length)for(int i=l;i<=u;i++)first.Add(a[i]);selected=CvD(first.ToArray());
        }
        public static void TupleSin(OpenCvDotNet.CvTuple t, out OpenCvDotNet.CvTuple sin) { sin=CvD(TD(t).Select(Math.Sin).ToArray());
        }
        public static void TupleSort(OpenCvDotNet.CvTuple tuple, out OpenCvDotNet.CvTuple sorted) {
            var a=TD(tuple);Array.Sort(a);sorted=CvD(a);
        }
        public static void TupleSortIndex(OpenCvDotNet.CvTuple tuple, out OpenCvDotNet.CvTuple indices) {
            var a=TD(tuple);var ix=Enumerable.Range(0,a.Length).ToArray();
            Array.Sort(a,ix);indices=CvI(ix);
        }
        public static void TupleSplit(OpenCvDotNet.CvTuple stringVal, OpenCvDotNet.CvTuple separator, out OpenCvDotNet.CvTuple substrings) {
            string sep=S0(separator," ");var parts=new List<string>();
            foreach(var s in TS(stringVal))if(s!=null)parts.AddRange(s.Split(new[]{sep},StringSplitOptions.None));
            substrings=CvS(parts.ToArray());
        }
        public static void TupleSubstr(OpenCvDotNet.CvTuple stringVal, OpenCvDotNet.CvTuple position1, OpenCvDotNet.CvTuple position2, out OpenCvDotNet.CvTuple substring) {
            var ss=TS(stringVal);double[] p1=TD(position1),p2=TD(position2);var r=new string[ss.Length];
            for(int i=0;i<ss.Length;i++){int a=(int)D0At(p1,i),b=(int)D0At(p2,i);string s=ss[i]??"";
                if(a<0)a=0;if(b>=s.Length)b=s.Length-1;r[i]=a<=b&&a<s.Length?s.Substring(a,b-a+1):"";}
            substring=CvS(r);
        }
        public static void Union1(OpenCvDotNet.CvObject region, out OpenCvDotNet.CvObject regionUnion) {
            var list=Objs(region);
            int h=0,w=0;
            foreach(var o in list){var m=Mask(M(o)); h=Math.Max(h,m.Rows); w=Math.Max(w,m.Cols);}
            if(h==0||w==0){ regionUnion=NewReg(new Mat(1,1,MatType.CV_8UC1,new Scalar(0))); return; }
            var acc=new Mat(h,w,MatType.CV_8UC1,new Scalar(0));
            foreach(var o in list){
                var m0=Mask(M(o));
                using(var m=PadCanvas(m0,h,w)) Cv2.BitwiseOr(acc,m,acc);
            }
            regionUnion=NewReg(acc);
        }
        public static void Union2(OpenCvDotNet.CvObject region1, OpenCvDotNet.CvObject region2, out OpenCvDotNet.CvObject regionUnion) {
            var a0=Mask(M(region1)); var b0=Mask(M(region2));
            int h=Math.Max(a0.Rows,b0.Rows), w=Math.Max(a0.Cols,b0.Cols);
            using(var a=PadCanvas(a0,h,w)) using(var b=PadCanvas(b0,h,w)) {
                var r=new Mat(); Cv2.BitwiseOr(a,b,r); regionUnion=NewReg(r);
            }
        }
        public static void VarThreshold(OpenCvDotNet.CvObject image, out OpenCvDotNet.CvObject region, OpenCvDotNet.CvTuple maskWidth, OpenCvDotNet.CvTuple maskHeight, OpenCvDotNet.CvTuple stdDevScale, OpenCvDotNet.CvTuple absThreshold, OpenCvDotNet.CvTuple lightDark) {
            // 原版 的 var_threshold：窗口内取**标准差** σ，判据为
            //   light: g >= mean + max(StdDevScale*σ, AbsThreshold)
            //   dark : g <= mean - max(StdDevScale*σ, AbsThreshold)
            // 原实现把 mean|g-mean|（平均绝对偏差，≈0.8σ）当 σ 用，阈值系统性偏紧约 20%，
            // 弱对比区整片漏检。这里改用 E[g^2]-E[g]^2 的真标准差。
            var g = Gray(M(image));
            int w = Math.Max(3, Math.Abs(I0(maskWidth, 15))), h = Math.Max(3, Math.Abs(I0(maskHeight, 15)));
            var gf = new Mat(); g.ConvertTo(gf, MatType.CV_32F);
            var g2 = new Mat(); Cv2.Multiply(gf, gf, g2);
            var mean = new Mat(); Cv2.Blur(gf, mean, new Size(w, h), new Point(-1, -1), BorderTypes.Reflect);
            var mean2 = new Mat(); Cv2.Blur(g2, mean2, new Size(w, h), new Point(-1, -1), BorderTypes.Reflect);
            var vari = new Mat(); Cv2.Multiply(mean, mean, vari);        // mean^2
            Cv2.Subtract(mean2, vari, vari);                             // E[g^2] - mean^2
            Cv2.Max(vari, new Scalar(0), vari);                          // 数值误差可能出微负
            var sd = new Mat(); Cv2.Sqrt(vari, sd);
            double ss = D0(stdDevScale, 0.5), at = D0(absThreshold, 10);
            bool light = S0(lightDark, "light").ToLowerInvariant().StartsWith("light");
            var r = new Mat(g.Size(), MatType.CV_8UC1, new Scalar(0));
            for (int y = 0; y < g.Height; y++)
                for (int x = 0; x < g.Width; x++)
                {
                    double m = mean.At<float>(y, x), s = sd.At<float>(y, x), v = gf.At<float>(y, x);
                    double t = Math.Max(ss * s, at);
                    if ((light && v >= m + t) || (!light && v <= m - t)) SB(r, y, x, 255);
                }
            gf.Dispose(); g2.Dispose(); mean.Dispose(); mean2.Dispose(); vari.Dispose(); sd.Dispose();
            region = NewReg(r);
        }
        public static void VectorAngleToRigid(OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple angle1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2, OpenCvDotNet.CvTuple angle2, out OpenCvDotNet.CvTuple homMat2D) {
            double a1=D0(angle1),a2=D0(angle2),r1=D0(row1),c1=D0(column1),r2=D0(row2),c2=D0(column2);
            double cp=Math.Cos(a2-a1),sp=Math.Sin(a2-a1);
            // 原版 旋转约定（同 HomMat2dRotate）：row' = cp*row + sp*col, col' = -sp*row + cp*col
            var rot=new double[,]{{cp,sp,0},{-sp,cp,0},{0,0,1}};
            var t1=new double[,]{{1,0,-r1},{0,1,-c1},{0,0,1}};
            var t2=new double[,]{{1,0,r2},{0,1,c2},{0,0,1}};
            homMat2D=CvMT(Mul(t2,Mul(rot,t1)));
        }
        public static void VectorToHomMat2d(OpenCvDotNet.CvTuple px, OpenCvDotNet.CvTuple py, OpenCvDotNet.CvTuple qx, OpenCvDotNet.CvTuple qy, out OpenCvDotNet.CvTuple homMat2D) {
            // 原版: Px/Py 为源点 row/column，Qx/Qy 为目标点 row/column。
            // 求最小二乘仿射：row' = a*row + b*col + c;  col' = d*row + e*col + f
            double[] pr=TD(px), pc=TD(py), qr=TD(qx), qc=TD(qy);
            int n=Math.Min(Math.Min(pr.Length,pc.Length),Math.Min(qr.Length,qc.Length));
            if(n<3){ homMat2D=CvMT(new double[,]{{1,0,0},{0,1,0},{0,0,1}}); return; }
            double Srr=0,Src=0,Scr=0,Scc=0,Sr=0,Sc=0;
            double SrR=0,ScR=0,SR=0, SrC=0,ScC=0,SC=0;
            for(int i=0;i<n;i++){
                double r=pr[i], c=pc[i], R=qr[i], C=qc[i];
                Srr+=r*r; Src+=r*c; Scc+=c*c; Sr+=r; Sc+=c;
                SrR+=r*R; ScR+=c*R; SR+=R;
                SrC+=r*C; ScC+=c*C; SC+=C;
            }
            double[] rowAbc = Solve3(Srr,Src,Sr, Src,Scc,Sc, Sr,Sc,n, SrR,ScR,SR);
            double[] colDef = Solve3(Srr,Src,Sr, Src,Scc,Sc, Sr,Sc,n, SrC,ScC,SC);
            homMat2D=CvMT(new double[,]{{rowAbc[0],rowAbc[1],rowAbc[2]},{colDef[0],colDef[1],colDef[2]},{0,0,1}});
        }
        /// <summary>3x3 线性方程组求解（高斯消元 + 部分主元）。奇异时返回平移近似。</summary>
        private static double[] Solve3(double a11,double a12,double a13,double a21,double a22,double a23,double a31,double a32,double a33,
                                       double b1,double b2,double b3)
        {
            double[,] m = { { a11,a12,a13,b1 }, { a21,a22,a23,b2 }, { a31,a32,a33,b3 } };
            for (int k = 0; k < 3; k++)
            {
                int piv = k; double best = Math.Abs(m[k, k]);
                for (int i = k + 1; i < 3; i++) { double v = Math.Abs(m[i, k]); if (v > best) { best = v; piv = i; } }
                if (best < 1e-12) return new double[] { 0, 0, 0 };
                if (piv != k) for (int j = 0; j < 4; j++) { double t = m[k, j]; m[k, j] = m[piv, j]; m[piv, j] = t; }
                for (int i = k + 1; i < 3; i++)
                {
                    double f = m[i, k] / m[k, k];
                    for (int j = k; j < 4; j++) m[i, j] -= f * m[k, j];
                }
            }
            double x3 = m[2, 3] / m[2, 2];
            double x2 = (m[1, 3] - m[1, 2] * x3) / m[1, 1];
            double x1 = (m[0, 3] - m[0, 1] * x2 - m[0, 2] * x3) / m[0, 0];
            return new double[] { x1, x2, x3 };
        }
        public static void WriteImage(OpenCvDotNet.CvObject image, OpenCvDotNet.CvTuple format, OpenCvDotNet.CvTuple fillColor, OpenCvDotNet.CvTuple fileName) {
            string fn=S0(fileName);try{CvImageIo.WriteMat(M(image),fn);}catch{}
        }
        public static void WriteObject(OpenCvDotNet.CvObject objectVal, OpenCvDotNet.CvTuple fileName) {
            try{var m=M(objectVal);if(!m.Empty())CvImageIo.WriteMat(m,S0(fileName));}catch{}
        }
        public static void WriteString(OpenCvDotNet.CvTuple windowHandle, OpenCvDotNet.CvTuple stringVal) { CallWin(windowHandle,w=>w.WriteString(stringVal));
        }
        public static void WriteTuple(OpenCvDotNet.CvTuple tuple, OpenCvDotNet.CvTuple fileName) {
            var sb=new StringBuilder();double[] d=TD(tuple);string[] ss=TS(tuple);
            if(ss.Length>0&&S0(tuple).Length>0)foreach(var s in ss)sb.AppendLine("s"+s);
            else foreach(var v in d)sb.AppendLine("d"+v.ToString(CultureInfo.InvariantCulture));
            try{File.WriteAllText(S0(fileName),sb.ToString());}catch{}
        }

        #region ---------------- ZXing 条码/二维码解码 ----------------

        /// <summary>OpenCV Mat -> 灰度字节缓冲（只取第一通道）。</summary>
        private static void ZXingGray(Mat mat, out byte[] gray, out int w, out int h)
        {
            gray = null; w = 0; h = 0;
            if (mat == null || mat.Empty()) return;
            Mat g = mat;
            bool own = false;
            if (mat.Channels() > 1) { g = new Mat(); Cv2.CvtColor(mat, g, ColorConversionCodes.BGR2GRAY); own = true; }
            try
            {
                if (g.Type() != MatType.CV_8UC1) { g.ConvertTo(g, MatType.CV_8UC1); }
                w = g.Cols; h = g.Rows;
                gray = MatBytes(g);
                if (gray == null || gray.Length < w * h) { gray = null; w = 0; h = 0; }
            }
            finally { if (own) g.Dispose(); }
        }

        /// <summary>ZXing 亮度源：直接包住灰度缓冲，避免逐像素 SetPixel。</summary>
        private sealed class GrayLuminanceSource : ZXing.LuminanceSource
        {
            private readonly byte[] _gray;
            private readonly int _w, _h;
            internal GrayLuminanceSource(byte[] gray, int w, int h) : base(w, h) { _gray = gray; _w = w; _h = h; }
            public override byte[] Matrix { get { return _gray; } }
            public override byte[] getRow(int y, byte[] row)
            {
                if (row == null || row.Length < _w) row = new byte[_w];
                Array.Copy(_gray, y * _w, row, 0, _w);
                return row;
            }
        }

        private static readonly object _zxLock = new object();

        private static ZXing.Result ZXingDecode(Mat mat, List<ZXing.BarcodeFormat> formats)
        {
            byte[] gray; int w, h;
            ZXingGray(mat, out gray, out w, out h);
            if (gray == null) return null;
            lock (_zxLock)
            {
                try
                {
                    var reader = new ZXing.BarcodeReaderGeneric();
                    var opt = reader.Options;
                    opt.TryHarder = true;
                    opt.PossibleFormats = formats;
                    reader.AutoRotate = true;
                    return reader.Decode(new GrayLuminanceSource(gray, w, h));
                }
                catch (Exception ex)
                {
                    // 静默吞异常会让“二维码识别不出来”无从排查：置 WHTECH_QR_TRACE=1 输出到 stderr。
                    if (Environment.GetEnvironmentVariable("WHTECH_QR_TRACE") == "1")
                        Console.Error.WriteLine("[QR解码异常] " + ex);
                    return null;
                }
            }
        }

        /// <summary>解码结果的四角（原版 row/column 顺序）。</summary>
        private static Point2d[] ZXingQuad(ZXing.Result r)
        {
            try
            {
                var pts = r.ResultPoints;
                if (pts == null || pts.Length == 0) return null;
                var quad = new Point2d[pts.Length];
                for (int i = 0; i < pts.Length; i++) quad[i] = new Point2d(pts[i].Y, pts[i].X);
                return quad;
            }
            catch { return null; }
        }

        private static List<ZXing.BarcodeFormat> DataCodeFormats(string symbolType)
        {
            string t = (symbolType ?? "").ToLowerInvariant();
            var list = new List<ZXing.BarcodeFormat>();
            if (t.Contains("data matrix")) { list.Add(ZXing.BarcodeFormat.DATA_MATRIX); return list; }
            if (t.Contains("pdf417")) { list.Add(ZXing.BarcodeFormat.PDF_417); return list; }
            if (t.Contains("aztec")) { list.Add(ZXing.BarcodeFormat.AZTEC); return list; }
            if (t.Contains("qr")) { list.Add(ZXing.BarcodeFormat.QR_CODE); return list; }
            if (t.Contains("maxicode")) { list.Add(ZXing.BarcodeFormat.MAXICODE); return list; }
            // 未指定：常见二维码全部尝试
            list.Add(ZXing.BarcodeFormat.QR_CODE);
            list.Add(ZXing.BarcodeFormat.DATA_MATRIX);
            list.Add(ZXing.BarcodeFormat.AZTEC);
            list.Add(ZXing.BarcodeFormat.PDF_417);
            return list;
        }

        private static List<ZXing.BarcodeFormat> BarFormats(string codeType)
        {
            string t = (codeType ?? "auto").ToLowerInvariant();
            var list = new List<ZXing.BarcodeFormat>();
            if (t.Contains("128")) { list.Add(ZXing.BarcodeFormat.CODE_128); return list; }
            if (t.Contains("39")) { list.Add(ZXing.BarcodeFormat.CODE_39); return list; }
            if (t.Contains("93")) { list.Add(ZXing.BarcodeFormat.CODE_93); return list; }
            if (t.Contains("ean-13") || t.Contains("ean13")) { list.Add(ZXing.BarcodeFormat.EAN_13); return list; }
            if (t.Contains("ean-8") || t.Contains("ean8")) { list.Add(ZXing.BarcodeFormat.EAN_8); return list; }
            if (t.Contains("upc-a") || t.Contains("upca")) { list.Add(ZXing.BarcodeFormat.UPC_A); return list; }
            if (t.Contains("itf")) { list.Add(ZXing.BarcodeFormat.ITF); return list; }
            if (t.Contains("codabar")) { list.Add(ZXing.BarcodeFormat.CODABAR); return list; }
            list.Add(ZXing.BarcodeFormat.CODE_128);
            list.Add(ZXing.BarcodeFormat.CODE_39);
            list.Add(ZXing.BarcodeFormat.EAN_13);
            list.Add(ZXing.BarcodeFormat.EAN_8);
            list.Add(ZXing.BarcodeFormat.UPC_A);
            list.Add(ZXing.BarcodeFormat.ITF);
            return list;
        }

        #endregion
        #endregion
    }
}
