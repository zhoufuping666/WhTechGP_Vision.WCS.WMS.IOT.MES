// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation (OpenCV-backed 原版 compatibility layer).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;
using OpenCvSharp;
using Point = OpenCvSharp.Point;
using Size = OpenCvSharp.Size;

namespace OpenCvDotNet
{
    [Serializable]
    public class CvRegion : CvObject
    {
        public CvRegion() { _objClass = "region"; }
        public CvRegion(System.IntPtr key) { _objClass = "region"; this.Key = key; }
        public CvRegion(System.IntPtr key, System.Boolean copy) { _objClass = "region"; this.Key = key; }
        /// <summary>兼容：允许把区域直接当作轮廓使用（原版 中两者同为 CvObject 家族）。</summary>
        public static implicit operator CvXLDCont(CvRegion region)
        {
            return region == null ? null : new CvXLDCont(region);
        }
        public CvRegion(OpenCvDotNet.CvObject obj)
        {
            _objClass = "region";
            CopyFrom(obj);
            _objClass = "region";
        }
        public CvRegion(OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2)
            : this(FirstValue(row1), FirstValue(column1), FirstValue(row2), FirstValue(column2)) { }
        public CvRegion(System.Double row1, System.Double column1, System.Double row2, System.Double column2)
        {
            _objClass = "region";
            GenRectangle1(row1, column1, row2, column2);
        }
        public CvRegion(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple radius1, OpenCvDotNet.CvTuple radius2, OpenCvDotNet.CvTuple startAngle, OpenCvDotNet.CvTuple endAngle)
            : this(FirstValue(row), FirstValue(column), FirstValue(phi), FirstValue(radius1), FirstValue(radius2), FirstValue(startAngle), FirstValue(endAngle)) { }
        public CvRegion(System.Double row, System.Double column, System.Double phi, System.Double radius1, System.Double radius2, System.Double startAngle, System.Double endAngle)
        {
            _objClass = "region";
            GenEllipse(row, column, phi, radius1, radius2);
        }
        public CvRegion(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple radius, OpenCvDotNet.CvTuple startAngle, OpenCvDotNet.CvTuple endAngle)
            : this(FirstValue(row), FirstValue(column), FirstValue(radius)) { }
        public CvRegion(System.Double row, System.Double column, System.Double radius, System.Double startAngle, System.Double endAngle)
        {
            _objClass = "region";
            GenCircle(row, column, radius);
        }
        public CvRegion(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple radius)
            : this(FirstValue(row), FirstValue(column), FirstValue(radius)) { }
        public CvRegion(System.Double row, System.Double column, System.Double radius)
        {
            _objClass = "region";
            GenCircle(row, column, radius);
        }
        public CvRegion(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
        {
            _objClass = "region";
            byte[] payload = CvSer.Get(info);
            if (payload != null && payload.Length > 0) CvSer.ReadPayload(payload, this);
        }

        public OpenCvDotNet.CvRegion this[OpenCvDotNet.CvTuple index]
        {
            get
            {
                int i = IndexFromTuple(index);
                if (_items.Count > 0)
                {
                    if (i < 1 || i > _items.Count) return new CvRegion();
                    CvRegion item = _items[i - 1] as CvRegion;
                    return item != null ? item : new CvRegion();
                }
                if (i == 1 && IsInitialized())
                {
                    CvRegion result = new CvRegion();
                    result.CopyFrom(this);
                    return result;
                }
                return new CvRegion();
            }
            set { /* index assignment is not supported (safe no-op) */ }
        }

        public OpenCvDotNet.CvTuple Area
        {
            get
            {
                CvTuple row, col;
                return AreaCenter(out row, out col);
            }
            set { /* read-only value */ }
        }

        public OpenCvDotNet.CvTuple Row
        {
            get
            {
                CvTuple row, col;
                AreaCenter(out row, out col);
                return row;
            }
            set { /* read-only value */ }
        }

        public OpenCvDotNet.CvTuple Column
        {
            get
            {
                CvTuple row, col;
                AreaCenter(out row, out col);
                return col;
            }
            set { /* read-only value */ }
        }

        private Mat EnsureMask(int rows, int cols)
        {
            rows = Math.Max(1, rows);
            cols = Math.Max(1, cols);
            Mat current = FirstMat();
            if (current != null && current.Rows >= rows && current.Cols >= cols &&
                current.Type() == MatType.CV_8UC1)
                return current;
            Mat dst = new Mat(rows, cols, MatType.CV_8UC1);
            dst.SetTo(new Scalar(0));
            if (current != null && current.Rows > 0 && current.Cols > 0)
            {
                int h = Math.Min(current.Rows, rows);
                int w = Math.Min(current.Cols, cols);
                Mat srcRoi = current.SubMat(new Rect(0, 0, w, h));
                Mat dstRoi = dst.SubMat(new Rect(0, 0, w, h));
                srcRoi.CopyTo(dstRoi);
            }
            SetSingleMat(dst);
            return dst;
        }

        private void ClearMask()
        {
            Mat m = FirstMat();
            if (m != null) m.SetTo(new Scalar(0));
            _items.Clear();
        }

        public OpenCvDotNet.CvRegion AffineTransRegion(OpenCvDotNet.CvHomMat2D homMat2D, System.String interpolate)
        {
            CvRegion result = Clone();
            double[] h = HomMatrix(homMat2D);
            Mat src = FirstMat();
            if (h == null || h.Length < 6 || src == null) return result;

            List<Point> points = ForegroundPoints(src);
            if (points.Count == 0) return result;
            double minX = double.MaxValue, maxX = double.MinValue;
            double minY = double.MaxValue, maxY = double.MinValue;
            List<Point2d> transformed = new List<Point2d>(points.Count);
            foreach (Point p in points)
            {
                double x = h[0] * p.X + h[1] * p.Y + h[2];
                double y = h[3] * p.X + h[4] * p.Y + h[5];
                transformed.Add(new Point2d(x, y));
                if (x < minX) minX = x; if (x > maxX) maxX = x;
                if (y < minY) minY = y; if (y > maxY) maxY = y;
            }
            int offsetX = (int)Math.Floor(minX) - 1;
            int offsetY = (int)Math.Floor(minY) - 1;
            int w = (int)Math.Ceiling(maxX) - offsetX + 2;
            int ht = (int)Math.Ceiling(maxY) - offsetY + 2;
            Mat dst = new Mat(Math.Max(1, ht), Math.Max(1, w), MatType.CV_8UC1);
            dst.SetTo(new Scalar(0));
            byte[] mask = new byte[dst.Rows * dst.Cols];
            foreach (Point2d p in transformed)
            {
                int x = (int)Math.Round(p.X) - offsetX;
                int y = (int)Math.Round(p.Y) - offsetY;
                if (x < 0 || x >= dst.Cols || y < 0 || y >= dst.Rows) continue;
                mask[y * dst.Cols + x] = 255;
            }
            CvImageOps.Write(dst, mask);
            result.SetSingleMat(dst);
            return result;
        }

        internal static double[] HomMatrix(CvHomMat2D homMat2D)
        {
            if (homMat2D == null) return null;
            Type type = homMat2D.GetType();
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            string[] names = { "Mat", "HomMat2D", "HomMat2d", "Data", "Values", "ToArray", "Array", "matrix", "_mat", "mat" };
            foreach (string name in names)
            {
                PropertyInfo prop = type.GetProperty(name, flags);
                if (prop != null)
                {
                    double[] arr = ToDoubleArray(prop.GetValue(homMat2D, null));
                    if (arr != null && arr.Length >= 6) return arr;
                }
                FieldInfo field = type.GetField(name, flags);
                if (field != null)
                {
                    double[] arr = ToDoubleArray(field.GetValue(homMat2D));
                    if (arr != null && arr.Length >= 6) return arr;
                }
            }
            foreach (FieldInfo field in type.GetFields(flags))
            {
                double[] arr = ToDoubleArray(field.GetValue(homMat2D));
                if (arr != null && arr.Length >= 6) return arr;
            }
            foreach (PropertyInfo prop in type.GetProperties(flags))
            {
                if (prop.GetIndexParameters().Length > 0) continue;
                try
                {
                    double[] arr = ToDoubleArray(prop.GetValue(homMat2D, null));
                    if (arr != null && arr.Length >= 6) return arr;
                }
                catch (Exception) { }
            }
            // HomMat2dIdentity() may initialise an internal tuple; try the RawData of CvData.
            if (homMat2D is CvData)
            {
                double[] arr = ToDoubleArray(((CvData)homMat2D).RawData);
                if (arr != null && arr.Length >= 6) return arr;
            }
            return null;
        }

        private static double[] ToDoubleArray(object value)
        {
            if (value == null) return null;
            double[] direct = value as double[];
            if (direct != null) return direct.Length >= 6 ? direct : null;
            CvTuple tuple = value as CvTuple;
            if (tuple != null)
            {
                double[] values = tuple.ToDArr();
                return values != null && values.Length >= 6 ? values : null;
            }
            float[] floats = value as float[];
            if (floats != null && floats.Length >= 6)
            {
                double[] result = new double[floats.Length];
                for (int i = 0; i < floats.Length; i++) result[i] = floats[i];
                return result;
            }
            return null;
        }

        public OpenCvDotNet.CvTuple AreaCenter(out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column)
        {
            // 对象组语义：connection / select_shape 的结果是“多个对象”，
            // area_center 必须逐对象返回元组，不能只算第一个（与 count_obj / select_obj 一致）。
            if (_items.Count > 0)
            {
                int n = _items.Count;
                double[] areas = new double[n];
                double[] rows = new double[n];
                double[] cols = new double[n];
                for (int i = 0; i < n; i++)
                {
                    CvRegion part = _items[i] as CvRegion;
                    if (part == null)
                    {
                        areas[i] = 0; rows[i] = 0; cols[i] = 0;
                        continue;
                    }
                    double pr, pc;
                    areas[i] = part.AreaCenter(out pr, out pc);
                    rows[i] = pr;
                    cols[i] = pc;
                }
                row = TupleOf(rows);
                column = TupleOf(cols);
                return TupleOf(areas);
            }
            double r, c;
            int area = AreaCenter(out r, out c);
            row = TupleOf(r);
            column = TupleOf(c);
            return TupleOf((double)area);
        }

        public System.Int32 AreaCenter(out System.Double row, out System.Double column)
        {
            row = 0; column = 0;
            Mat m = FirstMat();
            if (m == null) return 0;
            byte[] data = CvImageOps.Read(m, 1);
            double sumRow = 0, sumCol = 0;
            long count = 0;
            for (int y = 0; y < m.Rows; y++)
            {
                for (int x = 0; x < m.Cols; x++)
                {
                    if (data[y * m.Cols + x] == 0) continue;
                    sumRow += y; sumCol += x; count++;
                }
            }
            if (count == 0) return 0;
            row = sumRow / count;
            column = sumCol / count;
            return (int)count;
        }

        public OpenCvDotNet.CvRegion Clone()
        {
            CvRegion result = new CvRegion();
            result.CopyFrom(this);
            return result;
        }

        public OpenCvDotNet.CvRegion Closing(OpenCvDotNet.CvRegion structElement)
        {
            return Morphology(this, structElement, true, true);
        }

        public OpenCvDotNet.CvRegion ConcatObj(OpenCvDotNet.CvRegion objects2)
        {
            CvRegion result = new CvRegion();
            result.CopyFrom(this);
            if (objects2 != null)
            {
                foreach (SharedMat sm in objects2._mats)
                {
                    if (sm == null) continue;
                    sm.AddRef();
                    result._mats.Add(sm);
                }
                foreach (CvObject item in objects2._items) result._items.Add(item);
            }
            return result;
        }

        public OpenCvDotNet.CvRegion Connection()
        {
            // 与 CvOperatorSet.Connection 语义对齐：结果是“对象组”，每个连通域一个 region。
            // 原实现继承了 Clone() 的整块 mask（result._mats 仍指向未分割的原图），
            // 于是 area / area_center 依旧返回整块面积，且异常被 catch 吞掉 —— 静默出错。
            CvRegion result = new CvRegion();
            result._objClass = "region";

            // 源 mask 集合：对象组要逐个展开，不能只取 FirstMat。
            List<Mat> sources = new List<Mat>();
            if (_items.Count > 0)
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    CvRegion part = _items[i] as CvRegion;
                    if (part == null) continue;
                    if (part._items.Count > 0)
                    {
                        CvRegion nested = part.Connection();
                        for (int k = 0; k < nested._items.Count; k++) result._items.Add(nested._items[k]);
                    }
                    else
                    {
                        Mat pm = part.FirstMat();
                        if (pm != null) sources.Add(pm);
                    }
                }
            }
            else
            {
                for (int i = 0; i < _mats.Count; i++)
                {
                    Mat m = GetMat(i);
                    if (m != null) sources.Add(m);
                }
            }

            for (int si = 0; si < sources.Count; si++)
            {
                Mat src = sources[si];
                if (src == null || src.Empty()) continue;
                if (src.Channels() != 1)
                {
                    Mat g = new Mat();
                    Cv2.CvtColor(src, g, ColorConversionCodes.BGR2GRAY);
                    SplitConnected(g, result, true);
                }
                else SplitConnected(src, result, false);
            }

            if (result._items.Count == 0) result._items.Add(Clone());
            return result;
        }

        /// <summary>8 邻接连通域分割（原版 默认 neighborhood 为 8）。</summary>
        private static void SplitConnected(Mat src, CvRegion result, bool disposeSrc)
        {
            Mat labels = new Mat(), stats = new Mat(), centroids = new Mat();
            try
            {
                int n = Cv2.ConnectedComponentsWithStats(src, labels, stats, centroids,
                    PixelConnectivity.Connectivity8, MatType.CV_32S);
                for (int i = 1; i < n; i++)
                {
                    Mat mask = new Mat(src.Size(), MatType.CV_8UC1, new Scalar(0));
                    using (Mat cmp = new Mat())
                    {
                        Cv2.Compare(labels, new Scalar(i), cmp, CmpType.EQ);
                        cmp.CopyTo(mask);
                    }
                    CvRegion part = new CvRegion();
                    part._objClass = "region";
                    part.SetSingleMat(mask);
                    result._items.Add(part);
                }
            }
            catch { }
            finally
            {
                labels.Dispose();
                stats.Dispose();
                centroids.Dispose();
                if (disposeSrc) src.Dispose();
            }
        }

        public static OpenCvDotNet.CvRegion Deserialize(System.IO.Stream stream)
        {
            CvRegion region = new CvRegion();
            if (stream == null) return region;
            try
            {
                using (var br = new System.IO.BinaryReader(stream, System.Text.Encoding.UTF8, true))
                    CvSer.ReadObject(br, region);
            }
            catch { }
            return region;
        }

        public OpenCvDotNet.CvRegion Difference(OpenCvDotNet.CvRegion sub)
        {
            return BooleanWith(sub, false);
        }

        public OpenCvDotNet.CvRegion FillUpShape(System.String feature, OpenCvDotNet.CvTuple min, OpenCvDotNet.CvTuple max)
        {
            return FillUpShape(feature, FirstValue(min), FirstValue(max));
        }

        public OpenCvDotNet.CvRegion FillUpShape(System.String feature, System.Double min, System.Double max)
        {
            // 原版 fill_up_shape：只填「内部孔洞」，外轮廓保持不变。
            // 旧实现用 3x3 闭运算近似，会同时改变外轮廓（边界被膨胀/收缩），属于错误语义。
            // 正确做法：对背景做连通域分析，不与图像边框相连、且面积在 [min,max] 的连通域即为孔洞，填掉。
            Mat m = FirstMat();
            if (m == null) return new CvRegion();

            Mat bin = new Mat();
            Cv2.Threshold(m, bin, 0, 255, ThresholdTypes.Binary);

            Mat bg = new Mat();
            Cv2.BitwiseNot(bin, bg);

            Mat labels = new Mat(), stats = new Mat(), centroids = new Mat();
            int n = Cv2.ConnectedComponentsWithStats(bg, labels, stats, centroids,
                                                    PixelConnectivity.Connectivity8, MatType.CV_32S);

            Mat filled = bin.Clone();
            int w = bin.Cols, h = bin.Rows;
            double lo = min, hi = max;
            for (int i = 1; i < n; i++)          // 0 号为背景，跳过
            {
                int left = stats.At<int>(i, 0), top = stats.At<int>(i, 1);
                int bw = stats.At<int>(i, 2), bh = stats.At<int>(i, 3);
                int area = stats.At<int>(i, 4);
                bool touchesBorder = left <= 0 || top <= 0 || left + bw >= w || top + bh >= h;
                if (touchesBorder) continue;     // 与边界相连的是外部背景，不是孔洞
                if (area < lo || area > hi) continue;
                using (Mat mask = new Mat())
                {
                    Cv2.Compare(labels, new Scalar(i), mask, CmpType.EQ);
                    filled.SetTo(new Scalar(255), mask);
                }
            }
            bin.Dispose(); bg.Dispose(); labels.Dispose(); stats.Dispose(); centroids.Dispose();

            CvRegion result = new CvRegion();
            result.SetSingleMat(filled);
            return result;
        }

        public void GenCircle(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple radius)
        {
            GenCircle(FirstValue(row), FirstValue(column), FirstValue(radius));
        }

        public void GenCircle(System.Double row, System.Double column, System.Double radius)
        {
            if (radius <= 0) { ClearMask(); return; }
            int rows = (int)Math.Ceiling(row + radius + 1);
            int cols = (int)Math.Ceiling(column + radius + 1);
            Mat m = EnsureMask(rows, cols);
            byte[] data = new byte[m.Rows * m.Cols];
            double rr = radius * radius;
            int y0 = Math.Max(0, (int)Math.Floor(row - radius - 1));
            int y1 = Math.Min(m.Rows - 1, (int)Math.Ceiling(row + radius + 1));
            int x0 = Math.Max(0, (int)Math.Floor(column - radius - 1));
            int x1 = Math.Min(m.Cols - 1, (int)Math.Ceiling(column + radius + 1));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    double dx = x - column, dy = y - row;
                    if (dx * dx + dy * dy <= rr) data[y * m.Cols + x] = 255;
                }
            }
            CvImageOps.Write(m, data);
            _items.Clear();
        }

        public OpenCvDotNet.CvXLDCont GenContourRegionXld(System.String mode)
        {
            CvXLDCont result = new CvXLDCont();
            Mat m = FirstMat();
            if (m == null) return result;
            // 原版 语义：'border' 只取外边界，'border_holes'/'inner'/'full' 含洞轮廓。
            // 此前 mode 被忽略、一律 RETR_LIST。
            string gm = (mode ?? "border").ToLowerInvariant().Trim('\'');
            RetrievalModes rm = gm.StartsWith("border") && !gm.Contains("hole")
                ? RetrievalModes.External : RetrievalModes.List;
            Point[][] contours;
            HierarchyIndex[] hierarchy;
            Cv2.FindContours(m, out contours, out hierarchy,
                rm, ContourApproximationModes.ApproxSimple);
            foreach (Point[] contour in contours)
            {
                List<Point2d> points = new List<Point2d>();
                foreach (Point p in contour) points.Add(new Point2d(p.X, p.Y));
                if (points.Count > 1) result.AddContour(points);
            }
            return result;
        }

        public void GenEllipse(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple radius1, OpenCvDotNet.CvTuple radius2)
        {
            GenEllipse(FirstValue(row), FirstValue(column), FirstValue(phi), FirstValue(radius1), FirstValue(radius2));
        }

        public void GenEllipse(System.Double row, System.Double column, System.Double phi, System.Double radius1, System.Double radius2)
        {
            if (radius1 <= 0 || radius2 <= 0) { ClearMask(); return; }
            double reach = Math.Max(radius1, radius2) + 2;
            Mat m = EnsureMask((int)Math.Ceiling(row + reach), (int)Math.Ceiling(column + reach));
            byte[] data = new byte[m.Rows * m.Cols];
            double cos = Math.Cos(-phi), sin = Math.Sin(-phi);
            for (int y = 0; y < m.Rows; y++)
            {
                for (int x = 0; x < m.Cols; x++)
                {
                    double dx = x - column, dy = y - row;
                    double px = cos * dx - sin * dy;
                    double py = sin * dx + cos * dy;
                    double v = (px * px) / (radius1 * radius1) + (py * py) / (radius2 * radius2);
                    if (v <= 1.0) data[y * m.Cols + x] = 255;
                }
            }
            CvImageOps.Write(m, data);
            _items.Clear();
        }

        public void GenEmptyRegion()
        {
            ClearData();
            _objClass = "region";
        }

        public void GenRectangle1(OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2)
        {
            GenRectangle1(FirstValue(row1), FirstValue(column1), FirstValue(row2), FirstValue(column2));
        }

        public void GenRectangle1(System.Double row1, System.Double column1, System.Double row2, System.Double column2)
        {
            int r1 = (int)Math.Round(Math.Min(row1, row2));
            int r2 = (int)Math.Round(Math.Max(row1, row2));
            int c1 = (int)Math.Round(Math.Min(column1, column2));
            int c2 = (int)Math.Round(Math.Max(column1, column2));
            Mat m = EnsureMask(r2 + 1, c2 + 1);
            byte[] data = new byte[m.Rows * m.Cols];
            for (int y = Math.Max(0, r1); y <= Math.Min(m.Rows - 1, r2); y++)
                for (int x = Math.Max(0, c1); x <= Math.Min(m.Cols - 1, c2); x++)
                    data[y * m.Cols + x] = 255;
            CvImageOps.Write(m, data);
            _items.Clear();
        }

        public void GenRectangle2(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple length1, OpenCvDotNet.CvTuple length2)
        {
            GenRectangle2(FirstValue(row), FirstValue(column), FirstValue(phi), FirstValue(length1), FirstValue(length2));
        }

        public void GenRectangle2(System.Double row, System.Double column, System.Double phi, System.Double length1, System.Double length2)
        {
            if (length1 <= 0 || length2 <= 0) { ClearMask(); return; }
            double reach = Math.Max(length1, length2) + 2;
            Mat m = EnsureMask((int)Math.Ceiling(row + reach), (int)Math.Ceiling(column + reach));
            byte[] data = new byte[m.Rows * m.Cols];
            double cos = Math.Cos(-phi), sin = Math.Sin(-phi);
            for (int y = 0; y < m.Rows; y++)
            {
                for (int x = 0; x < m.Cols; x++)
                {
                    double dx = x - column, dy = y - row;
                    double px = cos * dx - sin * dy;
                    double py = sin * dx + cos * dy;
                    if (Math.Abs(px) <= length1 && Math.Abs(py) <= length2) data[y * m.Cols + x] = 255;
                }
            }
            CvImageOps.Write(m, data);
            _items.Clear();
        }

        public void GenRegionLine(OpenCvDotNet.CvTuple beginRow, OpenCvDotNet.CvTuple beginCol, OpenCvDotNet.CvTuple endRow, OpenCvDotNet.CvTuple endCol)
        {
            GenRegionLine((int)FirstValue(beginRow), (int)FirstValue(beginCol), (int)FirstValue(endRow), (int)FirstValue(endCol));
        }

        public void GenRegionLine(System.Int32 beginRow, System.Int32 beginCol, System.Int32 endRow, System.Int32 endCol)
        {
            int rows = Math.Max(beginRow, endRow) + 2;
            int cols = Math.Max(beginCol, endCol) + 2;
            Mat m = EnsureMask(rows, cols);
            Cv2.Line(m, new Point(Math.Max(0, beginCol), Math.Max(0, beginRow)),
                        new Point(Math.Max(0, endCol), Math.Max(0, endRow)), new Scalar(255), 1);
            _items.Clear();
        }

        public void GenRegionPolygonFilled(OpenCvDotNet.CvTuple rows, OpenCvDotNet.CvTuple columns)
        {
            double[] rs = Values(rows), cs = Values(columns);
            int n = Math.Min(rs.Length, cs.Length);
            if (n == 0) return;
            int maxR = 0, maxC = 0;
            for (int i = 0; i < n; i++)
            {
                maxR = Math.Max(maxR, (int)rs[i] + 1);
                maxC = Math.Max(maxC, (int)cs[i] + 1);
            }
            Mat m = EnsureMask(maxR, maxC);
            Point[] points = new Point[n];
            for (int i = 0; i < n; i++)
                points[i] = new Point(Math.Max(0, (int)cs[i]), Math.Max(0, (int)rs[i]));
            Cv2.FillConvexPoly(m, points, new Scalar(255));
            _items.Clear();
        }

        public void GetRegionPoints(out OpenCvDotNet.CvTuple rows, out OpenCvDotNet.CvTuple columns)
        {
            List<Point> points = ForegroundPoints(FirstMat());
            double[] r = new double[points.Count];
            double[] c = new double[points.Count];
            for (int i = 0; i < points.Count; i++) { r[i] = points[i].Y; c[i] = points[i].X; }
            rows = TupleOf(r);
            columns = TupleOf(c);
        }

        private static List<OpenCvSharp.Point> ForegroundPoints(Mat m)
        {
            List<OpenCvSharp.Point> points = new List<OpenCvSharp.Point>();
            if (m == null) return points;
            byte[] data = CvImageOps.Read(m, 1);
            for (int y = 0; y < m.Rows; y++)
                for (int x = 0; x < m.Cols; x++)
                    if (data[y * m.Cols + x] != 0) points.Add(new OpenCvSharp.Point(x, y));
            return points;
        }

        public OpenCvDotNet.CvTuple Intensity(OpenCvDotNet.CvImage image, out OpenCvDotNet.CvTuple deviation)
        {
            double dev;
            double mean = Intensity(image, out dev);
            deviation = TupleOf(dev);
            return TupleOf(mean);
        }

        public System.Double Intensity(OpenCvDotNet.CvImage image, out System.Double deviation)
        {
            double min, max, range;
            MinMaxGray(image, 0.0, out min, out max, out range);
            deviation = (max - min) / 2.0;
            return (max + min) / 2.0;
        }

        public void MinMaxGray(OpenCvDotNet.CvImage image, OpenCvDotNet.CvTuple percent, out OpenCvDotNet.CvTuple min, out OpenCvDotNet.CvTuple max, out OpenCvDotNet.CvTuple range)
        {
            double mn, mx, rg;
            MinMaxGray(image, FirstValue(percent), out mn, out mx, out rg);
            min = TupleOf(mn); max = TupleOf(mx); range = TupleOf(rg);
        }

        public void MinMaxGray(OpenCvDotNet.CvImage image, System.Double percent, out System.Double min, out System.Double max, out System.Double range)
        {
            min = 0; max = 0; range = 0;
            if (image == null) return;
            Mat regionMat = FirstMat();
            if (regionMat == null) return;
            int channels = image._mats.Count;
            // 原版：percent>0 时两端各剔除 percent/2 % 的极值再取 min/max（与静态入口同口径）。
            double trimPct = Math.Max(0, percent) / 100.0 / 2.0;
            for (int ch = 0; ch < channels; ch++)
            {
                Mat m = image.GetMat(ch);
                if (m == null) continue;
                byte[] region = CvImageOps.Read(regionMat, 1);
                byte[] data = CvImageOps.Read(m, image._pixelSize);
                int n = Math.Min(data.Length / image._pixelSize, region.Length);
                var vals = new List<double>();
                for (int i = 0; i < n; i++)
                {
                    if (region[i] == 0) continue;
                    vals.Add(CvImageOps.Decode(data, i * image._pixelSize, image._pixelSize));
                }
                if (vals.Count == 0) continue;
                double mn, mx;
                int trim = (int)Math.Floor(vals.Count * trimPct);
                if (trim > 0 && vals.Count - 2 * trim > 0)
                {
                    vals.Sort();
                    mn = vals[trim]; mx = vals[vals.Count - 1 - trim];
                }
                else { mn = double.MaxValue; mx = double.MinValue; foreach (double v in vals) { if (v < mn) mn = v; if (v > mx) mx = v; } }
                min = mn; max = mx;
                range = mx - mn;
                break;
            }
        }

        private static CvRegion Morphology(CvRegion first, CvRegion structure, bool close, bool dummy)
        {
            CvRegion result = new CvRegion();
            Mat m = first != null ? first.FirstMat() : null;
            Mat kernel = structure != null ? structure.FirstMat() : null;
            if (m == null || kernel == null) return result;
            Mat dst = new Mat();
            try
            {
                Cv2.MorphologyEx(m, dst, close ? MorphTypes.Close : MorphTypes.Open, kernel);
            }
            catch (Exception)
            {
                dst = m.Clone();
            }
            result.SetSingleMat(dst);
            return result;
        }

        public OpenCvDotNet.CvRegion Opening(OpenCvDotNet.CvRegion structElement)
        {
            return Morphology(this, structElement, false, false);
        }

        public void OverpaintRegion(OpenCvDotNet.CvImage image, OpenCvDotNet.CvTuple grayval, System.String type)
        {
            OverpaintRegion(image, FirstValue(grayval), type);
        }

        public void OverpaintRegion(OpenCvDotNet.CvImage image, System.Double grayval, System.String type)
        {
            if (image != null) image.OverpaintCore(this, grayval);
        }

        public OpenCvDotNet.CvImage PaintRegion(OpenCvDotNet.CvImage image, OpenCvDotNet.CvTuple grayval, System.String type)
        {
            return PaintRegion(image, FirstValue(grayval), type);
        }

        public OpenCvDotNet.CvImage PaintRegion(OpenCvDotNet.CvImage image, System.Double grayval, System.String type)
        {
            if (image != null) return image.PaintRegion(this, grayval, type);
            return new CvImage();
        }

        public OpenCvDotNet.CvRegion SelectShapeStd(System.String shape, System.Double percent)
        {
            CvRegion result = new CvRegion();
            List<CvRegion> regions = new List<CvRegion>();
            if (_items.Count > 0)
            {
                foreach (CvObject item in _items)
                {
                    CvRegion r = item as CvRegion;
                    if (r != null) regions.Add(r);
                }
            }
            else regions.Add(Clone());

            // 原版 语义（select_shape_std）：按 shape 指定的特征值选出最大者，
            // percent=0~100 表示容差——保留特征值 >= 最大值×percent/100 的区域。
            // 此前实现忽略 shape、把 percent 当“按数量截前 N 个”：5 个区域传 70 会保留 4 个，
            // 而 原版 只保留面积不低于最大面积 70% 的那几个（通常 1~2 个）。
            string feat = (shape ?? "max_area").ToLowerInvariant().Trim('\'');
            bool byRect = feat.Contains("rectangle");
            double best = 0;
            double[] vals = new double[regions.Count];
            for (int i = 0; i < regions.Count; i++)
            {
                if (byRect)
                {
                    // rectangularity：面积与最小外接矩形面积之比（越接近 1 越方正）
                    regions[i].SmallestRectangle2(out double r0, out double c0, out double p0, out double l1, out double l2);
                    double wh = Math.Max(1.0, 4 * l1 * l2);
                    int ar = regions[i].AreaCenter(out double _ad1, out double _ad2);
                    vals[i] = wh > 0 ? ar / wh : 0;
                }
                else
                {
                    vals[i] = regions[i].AreaCenter(out double _ad3, out double _ad4);
                }
                if (vals[i] > best) best = vals[i];
            }
            double lo = best * Math.Max(0, Math.Min(100, percent)) / 100.0;
            for (int i = 0; i < regions.Count; i++)
            {
                if (vals[i] + 1e-9 < lo) continue;
                CvRegion item = new CvRegion();
                item.CopyFrom(regions[i]);
                result._items.Add(item);
            }
            if (result._items.Count == 0 && regions.Count > 0)
            {
                CvRegion item = new CvRegion();
                item.CopyFrom(regions[0]);
                result._items.Add(item);
            }
            return result;
        }

        public void Serialize(System.IO.Stream stream)
        {
            if (stream == null) return;
            using (var bw = new System.IO.BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                CvSer.WriteObject(bw, this);
        }

        // 与原版 原版 对齐的无参 Serialize()/Deserialize(CvSerializedItem)
        public OpenCvDotNet.CvSerializedItem Serialize()
        {
            using (var ms = new System.IO.MemoryStream())
            {
                Serialize(ms);
                return new CvSerializedItem(ms.ToArray());
            }
        }

        public void Deserialize(OpenCvDotNet.CvSerializedItem serializedItem)
        {
            if (serializedItem == null) return;
            byte[] data = serializedItem.GetData();
            if (data != null && data.Length > 0) CvSer.ReadPayload(data, this);
        }

        public OpenCvDotNet.CvRegion ShapeTrans(System.String type)
        {
            string t = (type ?? "").ToLowerInvariant();
            if (t.Contains("rectangle2"))
            {
                double r, c, phi, l1, l2;
                SmallestRectangle2(out r, out c, out phi, out l1, out l2);
                CvRegion result = new CvRegion();
                result.GenRectangle2(r, c, phi, l1, l2);
                return result;
            }
            if (t.Contains("rectangle1") || t.Contains("bounding"))
            {
                Mat m = FirstMat();
                CvRegion result = new CvRegion();
                if (m == null) return result;
                List<Point> points = ForegroundPoints(m);
                if (points.Count == 0) return result;
                int minX = int.MaxValue, maxX = 0, minY = int.MaxValue, maxY = 0;
                foreach (Point p in points)
                {
                    if (p.X < minX) minX = p.X; if (p.X > maxX) maxX = p.X;
                    if (p.Y < minY) minY = p.Y; if (p.Y > maxY) maxY = p.Y;
                }
                result.GenRectangle1((double)minY, (double)minX, (double)maxY, (double)maxX);
                return result;
            }
            return Clone();
        }

        public void SmallestCircle(out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple radius)
        {
            // 对象组语义（与 area_center 一致）：connection / select_shape 的结果是多个对象，
            // 必须逐对象返回元组；只算第一个会让测量结果与对象数量对不上。
            if (_items.Count > 0)
            {
                var rows = new double[_items.Count];
                var cols = new double[_items.Count];
                var rads = new double[_items.Count];
                for (int i = 0; i < _items.Count; i++)
                {
                    var part = _items[i] as CvRegion;
                    if (part == null) continue;
                    part.SmallestCircle(out rows[i], out cols[i], out rads[i]);
                }
                row = TupleOf(rows); column = TupleOf(cols); radius = TupleOf(rads);
                return;
            }

            double r, c, rad;
            SmallestCircle(out r, out c, out rad);
            row = TupleOf(r); column = TupleOf(c); radius = TupleOf(rad);
        }

        public void SmallestCircle(out System.Double row, out System.Double column, out System.Double radius)
        {
            row = 0; column = 0; radius = 0;
            // 单值重载拿不到"区域元组"：容器时取面积最大的那一项。
            // 以前直接用 FirstMat()，容器返回 null → 全部输出 0，
            // 表现为"MeasureCircle 有 ROI 就测不出圆"，很容易被误判成算子没实现。
            List<Point> points = ForegroundPoints(PrimaryRegion().FirstMat());
            if (points.Count == 0) return;
            double sx = 0, sy = 0;
            foreach (Point p in points) { sx += p.X; sy += p.Y; }
            double cx = sx / points.Count, cy = sy / points.Count;
            double maxDist = 0;
            foreach (Point p in points)
            {
                double d = Math.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy));
                if (d > maxDist) maxDist = d;
            }
            column = cx; row = cy; radius = maxDist;
        }

        /// <summary>
        /// 取"可用的单个区域"：容器（connection/select_shape 结果）返回面积最大的一项，否则返回自身。
        /// 单值 API（SmallestCircle/SmallestRectangle2 的 double 重载）必须经过它，否则读到空 Mat。
        /// </summary>
        private CvRegion PrimaryRegion()
        {
            if (_items.Count == 0) return this;

            CvRegion best = null;
            double bestArea = -1;
            foreach (CvObject item in _items)
            {
                var r = item as CvRegion;
                if (r == null) continue;
                double a = r.Area.D;
                if (a > bestArea)
                {
                    bestArea = a;
                    best = r;
                }
            }
            return best ?? this;
        }

        public void SmallestRectangle2(out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple phi, out OpenCvDotNet.CvTuple length1, out OpenCvDotNet.CvTuple length2)
        {
            double r, c, p, l1, l2;
            SmallestRectangle2(out r, out c, out p, out l1, out l2);
            row = TupleOf(r); column = TupleOf(c); phi = TupleOf(p);
            length1 = TupleOf(l1); length2 = TupleOf(l2);
        }

        public void SmallestRectangle2(out System.Double row, out System.Double column, out System.Double phi, out System.Double length1, out System.Double length2)
        {
            // 与静态入口共用同一实现（Length1=长边、Phi=长边与列轴的角），避免两入口语义走散。
            // 容器先取面积最大项：静态实现走 M(regions) → FirstMat()，容器会是空 Mat → 全 0。
            CvRegion src = PrimaryRegion();
            CvOperatorSet.SmallestRectangle2(src, out OpenCvDotNet.CvTuple r, out OpenCvDotNet.CvTuple c, out OpenCvDotNet.CvTuple p, out OpenCvDotNet.CvTuple l1, out OpenCvDotNet.CvTuple l2);
            row = r.D; column = c.D; phi = p.D; length1 = l1.D; length2 = l2.D;
        }

        public System.Int32 TestRegionPoint(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column)
        {
            return TestRegionPoint((int)FirstValue(row), (int)FirstValue(column));
        }

        public System.Int32 TestRegionPoint(System.Int32 row, System.Int32 column)
        {
            Mat m = FirstMat();
            if (m == null || row < 0 || row >= m.Rows || column < 0 || column >= m.Cols) return 0;
            byte[] data = CvImageOps.Read(m, 1);
            return data[row * m.Cols + column] != 0 ? 1 : 0;
        }

        public OpenCvDotNet.CvRegion Union1()
        {
            CvRegion result = new CvRegion();
            Mat acc = null;
            foreach (CvObject item in _items.Count > 0 ? _items : new List<CvObject> { this })
            {
                CvRegion region = item as CvRegion;
                Mat m = region != null ? region.FirstMat() : null;
                if (m == null) continue;
                if (acc == null)
                {
                    acc = new Mat(m.Rows, m.Cols, MatType.CV_8UC1);
                    acc.SetTo(new Scalar(0));
                }
                else if (acc.Rows < m.Rows || acc.Cols < m.Cols)
                {
                    Mat bigger = new Mat(Math.Max(acc.Rows, m.Rows), Math.Max(acc.Cols, m.Cols), MatType.CV_8UC1);
                    bigger.SetTo(new Scalar(0));
                    Mat roi = bigger.SubMat(new Rect(0, 0, acc.Cols, acc.Rows));
                    acc.CopyTo(roi);
                    acc.Dispose();
                    acc = bigger;
                }
                byte[] a = CvImageOps.Read(acc, 1);
                byte[] b = CvImageOps.Read(m, 1);
                for (int y = 0; y < m.Rows; y++)
                    for (int x = 0; x < m.Cols; x++)
                        if (b[y * m.Cols + x] != 0) a[y * acc.Cols + x] = 255;
                CvImageOps.Write(acc, a);
            }
            if (acc != null) result.SetSingleMat(acc);
            return result;
        }

        public OpenCvDotNet.CvRegion Union2(OpenCvDotNet.CvRegion region2)
        {
            return BooleanWith(region2, true);
        }

        private CvRegion BooleanWith(CvRegion other, bool union)
        {
            CvRegion result = new CvRegion();
            Mat a = FirstMat();
            Mat b = other != null ? other.FirstMat() : null;
            if (a == null) { if (b != null) result.SetSingleMat(b.Clone()); return result; }
            int rows = Math.Max(a.Rows, b != null ? b.Rows : 0);
            int cols = Math.Max(a.Cols, b != null ? b.Cols : 0);
            Mat dst = new Mat(rows, cols, MatType.CV_8UC1);
            dst.SetTo(new Scalar(0));
            byte[] da = new byte[rows * cols];
            byte[] source = CvImageOps.Read(a, 1);
            for (int y = 0; y < a.Rows; y++)
                for (int x = 0; x < a.Cols; x++)
                    if (source[y * a.Cols + x] != 0) da[y * cols + x] = 255;
            byte[] db = CvImageOps.Read(b, 1);
            for (int y = 0; y < (b != null ? b.Rows : 0); y++)
            {
                for (int x = 0; x < b.Cols; x++)
                {
                    if (db[y * b.Cols + x] == 0) continue;
                    if (union) da[y * cols + x] = 255;
                    else da[y * cols + x] = 0;
                }
            }
            CvImageOps.Write(dst, da);
            result.SetSingleMat(dst);
            return result;
        }

        /// <summary>
        /// 统计区域内连通域个数。
        /// 与 Connection() 不同：不切 mask、不建子对象，直接对整幅 mask 做一次
        /// connectedComponents，百毫秒级降到毫秒级，专门给「计数」类输出用。
        /// </summary>
        public int CountBlobs()
        {
            try
            {
                // 对象组：逐个累加
                if (_items.Count > 0)
                {
                    int sum = 0;
                    foreach (CvObject item in _items)
                        if (item is CvRegion r) sum += r.CountBlobs();
                    return sum;
                }

                Mat src = FirstMat();
                if (src == null || src.Empty()) return 0;

                Mat gray = new Mat();
                Mat bin = new Mat();
                Mat labels = new Mat();
                try
                {
                    if (src.Channels() != 1) Cv2.CvtColor(src, gray, ColorConversionCodes.BGR2GRAY);
                    else src.CopyTo(gray);

                    // 任何非零像素即前景
                    Cv2.Threshold(gray, bin, 0.5, 255, ThresholdTypes.Binary);

                    int n = Cv2.ConnectedComponents(bin, labels, PixelConnectivity.Connectivity8);
                    return Math.Max(0, n - 1); // 去掉背景标签
                }
                finally
                {
                    gray.Dispose();
                    bin.Dispose();
                    labels.Dispose();
                }
            }
            catch { return 0; }
        }
    }
}
