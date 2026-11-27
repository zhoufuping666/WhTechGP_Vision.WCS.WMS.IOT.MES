// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: marker type plus internal helpers shared by the compatibility layer.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;

using OpenCvSharp;

namespace OpenCvDotNet
{
    public class OpenCvAPI
    {
        private System.Boolean isPlatform64;
        private System.Boolean isWindows;

        public OpenCvAPI()
        {
            isPlatform64 = IntPtr.Size == 8;
            isWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;
        }

        /// <summary>Indicates whether the process runs on a 64 bit runtime.</summary>
        internal bool IsPlatform64 { get { return isPlatform64; } }

        /// <summary>Indicates whether the process runs on Windows.</summary>
        internal bool IsWindows { get { return isWindows; } }
    }

    /// <summary>
    /// Shared helpers for the OpenCV backed 原版 compatibility layer.
    /// Everything here is internal so the public surface of the stubs is unchanged.
    /// </summary>
    internal static class CvCompatUtil
    {
        private static int s_handleSeed = 100000;

        /// <summary>Creates a unique, non-zero handle used to mark CvHandle objects as initialized.</summary>
        internal static IntPtr NewHandle()
        {
            return new IntPtr(Interlocked.Increment(ref s_handleSeed));
        }

        #region CvTuple conversion helpers

        internal static double[] ToDoubles(CvTuple tuple)
        {
            if (tuple == null) return new double[0];
            try
            {
                double[] arr = tuple.ToDArr();
                if (arr != null) return arr;
            }
            catch { /* fall through to element wise conversion */ }

            int len = 0;
            try { len = tuple.Length; } catch { return new double[0]; }
            double[] result = new double[len];
            for (int i = 0; i < len; i++)
            {
                try
                {
                    CvTupleElements el = tuple[i];
                    switch (tuple.Type)
                    {
                        case CvTupleType.STRING:
                            double d;
                            result[i] = double.TryParse(el.S, out d) ? d : 0.0;
                            break;
                        default:
                            result[i] = el.D;
                            break;
                    }
                }
                catch { result[i] = 0.0; }
            }
            return result;
        }

        internal static double ToDouble(CvTuple tuple, double defaultValue = 0.0)
        {
            if (tuple == null) return defaultValue;
            double[] values = ToDoubles(tuple);
            return values.Length > 0 ? values[0] : defaultValue;
        }

        internal static int ToInt(CvTuple tuple, int defaultValue = 0)
        {
            return (int)Math.Round(ToDouble(tuple, defaultValue));
        }

        internal static string ToStr(object value, string defaultValue = "")
        {
            if (value is CvTuple) return ToStr((CvTuple)value, defaultValue);
            if (value is string) return (string)value;
            if (value == null) return defaultValue;
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        internal static string ToStr(CvTuple tuple, string defaultValue = "")
        {
            if (tuple == null) return defaultValue;
            try { return tuple.S ?? defaultValue; }
            catch
            {
                try { return tuple.Length > 0 ? tuple[0].S ?? defaultValue : defaultValue; }
                catch { return defaultValue; }
            }
        }

        internal static string[] ToStrings(CvTuple tuple)
        {
            if (tuple == null) return new string[0];
            try
            {
                if (tuple.SArr != null) return tuple.SArr;
            }
            catch { }
            int len = 0;
            try { len = tuple.Length; } catch { return new string[0]; }
            string[] result = new string[len];
            for (int i = 0; i < len; i++)
            {
                try { result[i] = tuple[i].S ?? ""; } catch { result[i] = ""; }
            }
            return result;
        }

        internal static CvTuple ToTuple(IEnumerable<double> values)
        {
            if (values == null) return new CvTuple();
            List<double> list = values as List<double> ?? new List<double>(values);
            return new CvTuple(list.ToArray());
        }

        internal static CvTuple ToTuple(double value) { return new CvTuple(value); }

        #endregion

        #region Image <-> Mat conversion

        /// <summary>
        /// Extracts the first channel of a 原版 image as an 8 bit OpenCV Mat (owned by the caller).
        /// 直接读取兼容层内部承载的 Mat（CvObject.FirstMat），不依赖 GetImagePointer1；
        /// 后者在本实现里是"尽力而为"的指针导出，返回 IntPtr.Zero 时会让所有基于像素的算子静默失效
        /// （例如卡尺测量返回 0 条边）。返回值始终是新分配的 Mat，调用方可安全 Dispose。
        /// </summary>
        internal static Mat ToGray8(CvObject image)
        {
            if (image == null) return null;
            try
            {
                Mat src = image.FirstMat();
                if (src != null && !src.Empty())
                {
                    if (src.Channels() == 1 && src.Type() == MatType.CV_8UC1) return src.Clone();
                    if (src.Channels() == 1) { var c1 = new Mat(); src.ConvertTo(c1, MatType.CV_8UC1); return c1; }
                    var g = new Mat(); Cv2.CvtColor(src, g, ColorConversionCodes.BGR2GRAY); return g;
                }
            }
            catch { }

            CvImage img = image as CvImage ?? new CvImage(image);
            IntPtr ptr = IntPtr.Zero;
            int width = 0, height = 0;
            string type = "byte";

            // Preferred overload: out string/int/int
            try { ptr = img.GetImagePointer1(out type, out width, out height); }
            catch { ptr = IntPtr.Zero; }

            if (ptr == IntPtr.Zero || width <= 0 || height <= 0)
            {
                // Fallback: CvTuple overload
                try
                {
                    CvTuple tp, wp, hp;
                    CvTuple p = img.GetImagePointer1(out tp, out wp, out hp);
                    ptr = p != null ? p.IP : IntPtr.Zero;
                    type = ToStr(tp, "byte");
                    width = ToInt(wp);
                    height = ToInt(hp);
                }
                catch { }
            }

            if (ptr == IntPtr.Zero || width <= 0 || height <= 0) return null;

            MatType mt;
            switch ((type ?? "byte").ToLowerInvariant())
            {
                case "real": mt = MatType.CV_32FC1; break;
                case "uint2":
                case "short":
                case "int2": mt = MatType.CV_16UC1; break;
                default: mt = MatType.CV_8UC1; break;
            }

            Mat source;
            try { source = Mat.FromPixelData(height, width, mt, ptr); }
            catch { return null; }

            try
            {
                Mat dst = new Mat();
                if (mt == MatType.CV_8UC1)
                    source.CopyTo(dst);
                else
                    Cv2.ConvertScaleAbs(source, dst);
                return dst;
            }
            finally
            {
                source.Dispose();
            }
        }

        /// <summary>Wraps an 8 bit OpenCV Mat into a new CvImage (owned by the caller).</summary>
        internal static CvImage ToHImage(Mat mat)
        {
            if (mat == null) return new CvImage();
            Mat gray = mat.Channels() == 1 ? mat : null;
            bool disposeGray = false;
            if (gray == null)
            {
                gray = new Mat();
                Cv2.CvtColor(mat, gray, ColorConversionCodes.BGR2GRAY);
                disposeGray = true;
            }
            try
            {
                Mat g8 = gray.Type() == MatType.CV_8UC1 ? gray : null;
                bool disposeG8 = false;
                if (g8 == null)
                {
                    g8 = new Mat();
                    Cv2.ConvertScaleAbs(gray, g8);
                    disposeG8 = true;
                }
                try
                {
                    int w = g8.Cols, h = g8.Rows;
                    byte[] data = new byte[w * h];
                    Marshal.Copy(g8.Data, data, 0, data.Length);
                    IntPtr buffer = Marshal.AllocHGlobal(data.Length);
                    try
                    {
                        Marshal.Copy(data, 0, buffer, data.Length);
                        // GenImage1 copies the pixels in the 原版 compatible implementation.
                        return new CvImage("byte", w, h, buffer);
                    }
                    finally { Marshal.FreeHGlobal(buffer); }
                }
                finally { if (disposeG8) g8.Dispose(); }
            }
            finally { if (disposeGray) gray.Dispose(); }
        }

        #endregion

        #region XLD contour helpers

        /// <summary>
        /// Extracts contour points from an CvXLDCont. The generated stub has no point getter,
        /// so several common representation names are probed via reflection.
        /// </summary>
        internal static bool TryGetContourPoints(CvXLDCont contour, out double[] rows, out double[] cols)
        {
            rows = new double[0];
            cols = new double[0];
            if (contour == null) return false;

            // 1. Standard 原版 API method, if present.
            try
            {
                MethodInfo mi = contour.GetType().GetMethod("GetContourXld",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    new[] { typeof(CvTuple).MakeByRefType(), typeof(CvTuple).MakeByRefType() },
                    null);
                if (mi != null)
                {
                    object[] args = { null, null };
                    mi.Invoke(contour, args);
                    rows = ToDoubles(args[0] as CvTuple);
                    cols = ToDoubles(args[1] as CvTuple);
                    if (rows.Length > 0 && rows.Length == cols.Length) return true;
                }
            }
            catch { }

            // 2. Probe fields/properties on the whole inheritance chain.
            double[] r = null, c = null;
            List<object> pointLists = new List<object>();
            Type t = contour.GetType();
            while (t != null && t != typeof(object))
            {
                const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                foreach (FieldInfo f in t.GetFields(flags))
                {
                    if (TryArrayMember(f.Name, f.GetValue(contour), ref r, ref c)) { }
                    else CollectPointList(f.GetValue(contour), pointLists);
                }
                foreach (PropertyInfo p in t.GetProperties(flags))
                {
                    if (p.GetIndexParameters().Length != 0) continue;
                    object val;
                    try { val = p.GetValue(contour, null); } catch { continue; }
                    if (TryArrayMember(p.Name, val, ref r, ref c)) { }
                    else CollectPointList(val, pointLists);
                }
                t = t.BaseType;
            }

            if (r != null && c != null && r.Length > 0 && r.Length == c.Length)
            {
                rows = r; cols = c;
                return true;
            }

            // 3. Point lists (List<Point2f[]>, Point2d[], VectorOfPoint, ...)
            foreach (object list in pointLists)
            {
                if (TryPointsFromList(list, out r, out c)) break;
            }
            if (r != null && c != null && r.Length > 0 && r.Length == c.Length)
            {
                rows = r; cols = c;
                return true;
            }

            // 4. Public 原版 conversion: contour -> region -> points.
            try
            {
                using (CvRegion region = contour.GenRegionContourXld("margin"))
                {
                    if (region != null)
                    {
                        CvTuple rr, cc;
                        region.GetRegionPoints(out rr, out cc);
                        rows = ToDoubles(rr);
                        cols = ToDoubles(cc);
                        if (rows.Length > 0 && rows.Length == cols.Length) return true;
                    }
                }
            }
            catch { }

            rows = new double[0];
            cols = new double[0];
            return false;
        }

        private static bool TryArrayMember(string name, object value, ref double[] rows, ref double[] cols)
        {
            if (value == null) return false;
            string n = name.ToLowerInvariant();
            bool isRow = n.Contains("row") || n.EndsWith("r") || n.Contains("y");
            bool isCol = n.Contains("col") || n.Contains("x");
            if (!isRow && !isCol) return false;

            double[] arr = null;
            CvTuple tuple = value as CvTuple;
            if (tuple != null) arr = ToDoubles(tuple);
            else if (value is double[]) arr = (double[])value;
            else if (value is float[]) { float[] f = (float[])value; arr = Array.ConvertAll(f, x => (double)x); }
            else if (value is int[]) { int[] f = (int[])value; arr = Array.ConvertAll(f, x => (double)x); }
            else if (value is IList) arr = ToDoubleArray(value as IList);
            if (arr == null) return false;

            if (isRow && !isCol) rows = arr;
            else if (isCol && !isRow) cols = arr;
            else if (isRow && isCol)
            {
                // Ambiguous name; treat as rows when rows are still missing.
                if (rows == null) rows = arr; else if (cols == null) cols = arr;
            }
            return rows != null || cols != null;
        }

        private static double[] ToDoubleArray(IList list)
        {
            double[] result = new double[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                object v = list[i];
                if (v is double) result[i] = (double)v;
                else if (v is float) result[i] = (float)v;
                else if (v is int) result[i] = (int)v;
                else if (v is CvTuple) result[i] = ToDouble(v as CvTuple);
            }
            return result;
        }

        private static void CollectPointList(object value, List<object> lists)
        {
            if (value == null) return;
            string tn = value.GetType().FullName ?? "";
            if (tn.IndexOf("Point", StringComparison.OrdinalIgnoreCase) >= 0 ||
                value is IEnumerable)
            {
                if (value is string) return;
                lists.Add(value);
            }
        }

        private static bool TryPointsFromList(object list, out double[] rows, out double[] cols)
        {
            rows = new double[0];
            cols = new double[0];
            if (list == null) return false;
            List<double> rr = new List<double>();
            List<double> cc = new List<double>();
            try
            {
                foreach (object outer in (IEnumerable)list)
                {
                    if (outer is IEnumerable)
                    {
                        foreach (object pt in (IEnumerable)outer) AddPoint(pt, rr, cc);
                    }
                    else AddPoint(outer, rr, cc);
                }
            }
            catch { }
            if (rr.Count == 0) return false;
            rows = rr.ToArray();
            cols = cc.ToArray();
            return true;
        }

        private static void AddPoint(object pt, List<double> rows, List<double> cols)
        {
            if (pt == null) return;
            Type t = pt.GetType();
            PropertyInfo px = t.GetProperty("X");
            PropertyInfo py = t.GetProperty("Y");
            if (px != null && py != null)
            {
                try
                {
                    cols.Add(Convert.ToDouble(px.GetValue(pt, null)));
                    rows.Add(Convert.ToDouble(py.GetValue(pt, null)));
                }
                catch { }
            }
        }

        internal static CvXLDCont ToContour(IList<double> rows, IList<double> cols)
        {
            if (rows == null || cols == null || rows.Count == 0)
                return new CvXLDCont();
            return new CvXLDCont(ToTuple(rows), ToTuple(cols));
        }

        #endregion

        #region Misc helpers

        internal static string SafeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            return name.Trim().Trim('\'', '"');
        }

        internal static double Deg2Rad(double deg) { return deg * Math.PI / 180.0; }
        internal static double Rad2Deg(double rad) { return rad * 180.0 / Math.PI; }

        internal static bool ParseAuto(CvTuple value, out double number)
        {
            number = 0;
            if (value == null) return true;
            string s = "";
            try { s = value.S; } catch { }
            if (string.IsNullOrEmpty(s))
            {
                number = ToDouble(value);
                return false;
            }
            return s.Trim().ToLowerInvariant() == "auto";
        }

        #endregion
    }
}
