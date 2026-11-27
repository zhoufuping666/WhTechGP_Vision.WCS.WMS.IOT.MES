// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation (OpenCV-backed 原版 compatibility layer).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;
using OpenCvSharp;
using Point = OpenCvSharp.Point;
using Size = OpenCvSharp.Size;

namespace OpenCvDotNet
{
    /// <summary>
    /// 图片读取统一入口。
    /// Windows 上 OpenCV 的 ImRead 不支持非 ASCII 路径——中文文件名会直接返回空 Mat，
    /// 仿真图片、用户选择的图片路径只要带中文就“读不出图”。统一改为先读字节再 ImDecode，
    /// 字节读取失败时回退一次 ImRead 兼容网络路径等特殊场景。
    /// </summary>
    internal static class CvImageIo
    {
        internal static Mat ReadMat(string fileName)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(fileName);
                if (bytes.Length > 0)
                {
                    var decoded = Cv2.ImDecode(bytes, ImreadModes.Unchanged);
                    if (decoded != null && !decoded.Empty()) return decoded;
                    decoded?.Dispose();
                }
            }
            catch { /* 文件不存在 / IO 权限 / 非图片内容，走 ImRead 回退 */ }
            try { return Cv2.ImRead(fileName, ImreadModes.Unchanged); }
            catch { return null; }
        }

        /// <summary>
        /// 写图片。ImWrite 同样不支持非 ASCII 路径（中文目录/文件名静默失败），
        /// 统一改为编码字节后写文件，失败时回退一次 ImWrite。
        /// </summary>
        internal static bool WriteMat(Mat mat, string fileName)
        {
            if (mat == null || mat.Empty() || string.IsNullOrEmpty(fileName)) return false;
            try
            {
                string ext = Path.GetExtension(fileName);
                if (string.IsNullOrEmpty(ext)) ext = ".png";
                if (Cv2.ImEncode(ext, mat, out byte[] buf) && buf != null && buf.Length > 0)
                {
                    File.WriteAllBytes(fileName, buf);
                    return true;
                }
            }
            catch { /* 目录不存在 / IO 权限，走 ImWrite 回退 */ }
            try { return Cv2.ImWrite(fileName, mat); }
            catch { return false; }
        }
    }

    internal static class CvImageOps
    {
        internal static int PixelSizeOf(string type)
        {
            string t = (type ?? "byte").ToLowerInvariant();
            if (t == "real" || t == "float" || t == "float4") return 4;
            if (t == "double" || t == "float8") return 8;
            if (t == "int2" || t == "uint2" || t == "short" || t == "ushort") return 2;
            if (t == "int4" || t == "int" || t == "uint4") return 4;
            return 1;
        }

        internal static MatType TypeOf(int pixelSize)
        {
            if (pixelSize == 4) return MatType.CV_32FC1;
            if (pixelSize == 8) return MatType.CV_64FC1;
            if (pixelSize == 2) return MatType.CV_16UC1;
            return MatType.CV_8UC1;
        }

        internal static string TypeNameOf(Mat mat)
        {
            if (mat == null) return "byte";
            MatType depth = mat.Depth();
            if (depth == MatType.CV_32F) return "real";
            if (depth == MatType.CV_64F) return "double";
            if (depth == MatType.CV_16U || depth == MatType.CV_16S) return "uint2";
            if (depth == MatType.CV_32S) return "int4";
            return "byte";
        }

        internal static byte[] Read(Mat mat, int pixelSize)
        {
            int len = mat == null ? 0 : mat.Rows * mat.Cols * pixelSize;
            byte[] buffer = new byte[len];
            if (len > 0 && mat.Data != IntPtr.Zero)
                Marshal.Copy(mat.Data, buffer, 0, len);
            return buffer;
        }

        internal static void Write(Mat mat, byte[] buffer)
        {
            if (mat == null || buffer == null || buffer.Length == 0 || mat.Data == IntPtr.Zero) return;
            Marshal.Copy(buffer, 0, mat.Data, buffer.Length);
        }

        internal static double Decode(byte[] buffer, int index, int pixelSize)
        {
            if (buffer == null || index < 0 || index + pixelSize > buffer.Length) return 0.0;
            if (pixelSize == 2) return BitConverter.ToUInt16(buffer, index);
            if (pixelSize == 4) return BitConverter.ToSingle(buffer, index);
            if (pixelSize == 8) return BitConverter.ToDouble(buffer, index);
            return buffer[index];
        }

        internal static void Encode(byte[] buffer, int index, int pixelSize, double value)
        {
            if (buffer == null || index < 0 || index + pixelSize > buffer.Length) return;
            if (pixelSize == 2)
            {
                int v = (int)Math.Max(0, Math.Min(65535, Math.Round(value)));
                byte[] b = BitConverter.GetBytes((ushort)v);
                Array.Copy(b, 0, buffer, index, 2);
            }
            else if (pixelSize == 4)
            {
                byte[] b = BitConverter.GetBytes((float)value);
                Array.Copy(b, 0, buffer, index, 4);
            }
            else if (pixelSize == 8)
            {
                byte[] b = BitConverter.GetBytes(value);
                Array.Copy(b, 0, buffer, index, 8);
            }
            else
            {
                buffer[index] = (byte)Math.Max(0, Math.Min(255, Math.Round(value)));
            }
        }

        internal static CvImage MakeImage(Mat mat, int pixelSize)
        {
            CvImage image = new CvImage();
            if (mat != null)
            {
                image.SetSingleMat(mat);
                image._pixelSize = pixelSize;
            }
            return image;
        }
    }

    [Serializable]
    public class CvImage : CvObject
    {
        // Domain (region of interest) mask. Non-zero means pixel belongs to the domain.
        internal Mat _domainMask;

        public CvImage() { }
        public CvImage(System.IntPtr key) { this.Key = key; }
        public CvImage(System.IntPtr key, System.Boolean copy) { this.Key = key; /* TODO: legacy handle import */ }
        public CvImage(OpenCvDotNet.CvObject obj)
        {
            CopyFrom(obj);
            _objClass = "image";
            CvImage src = obj as CvImage;
            if (src != null && src._domainMask != null)
                _domainMask = src._domainMask.Clone();
        }
        public CvImage(System.String type, System.Int32 width, System.Int32 height, System.IntPtr pixelPointer)
        {
            GenImage1(type, width, height, pixelPointer);
        }
        public CvImage(System.String type, System.Int32 width, System.Int32 height)
        {
            GenImageConst(type, width, height);
        }
        public CvImage(OpenCvDotNet.CvTuple fileName) { ReadImage(fileName); }
        public CvImage(System.String fileName) { ReadImage(fileName); }
        public CvImage(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
        {
            _objClass = "image";
            byte[] payload = CvSer.Get(info);
            if (payload != null && payload.Length > 0) CvSer.ReadPayload(payload, this);
        }

        public OpenCvDotNet.CvImage this[OpenCvDotNet.CvTuple index]
        {
            get
            {
                int i = IndexFromTuple(index);
                return (i >= 1 && i <= _mats.Count) ? ShareChannel(i - 1) : new CvImage();
            }
            set { /* index assignment is not supported (safe no-op) */ }
        }

        /// <summary>
        /// 取通道图像的共享视图。必须给原 SharedMat 增加引用计数，否则调用方 Dispose 通道图时
        /// 会把原图的 Mat 一并释放，后续绘制触发原生内存访问冲突（多通道图片显示第二次即崩溃）。
        /// </summary>
        internal CvImage ShareChannel(int index)
        {
            CvImage image = new CvImage();
            if (index >= 0 && index < _mats.Count)
            {
                SharedMat sm = _mats[index];
                if (sm != null)
                {
                    sm.AddRef();
                    image._mats.Add(sm);
                    image._pixelSize = _pixelSize;
                    image._objClass = "image";
                }
            }
            return image;
        }

        private Mat ActiveMask()
        {
            Mat m = FirstMat();
            if (m == null) return null;
            if (_domainMask == null || _domainMask.Rows != m.Rows || _domainMask.Cols != m.Cols)
            {
                if (_domainMask != null) _domainMask.Dispose();
                _domainMask = new Mat(m.Rows, m.Cols, MatType.CV_8UC1);
                _domainMask.SetTo(new Scalar(255));
            }
            return _domainMask;
        }

        public OpenCvDotNet.CvImage AccessChannel(System.Int32 channel)
        {
            if (channel < 1 || channel > _mats.Count) return new CvImage();
            return ShareChannel(channel - 1);
        }

        public OpenCvDotNet.CvRegion BinaryThreshold(System.String method, System.String lightDark, out OpenCvDotNet.CvTuple usedThreshold)
        {
            double threshold;
            CvRegion region = BinaryThresholdCore(method, lightDark, out threshold);
            usedThreshold = TupleOf(threshold);
            return region;
        }

        public OpenCvDotNet.CvRegion BinaryThreshold(System.String method, System.String lightDark, out System.Int32 usedThreshold)
        {
            double threshold;
            CvRegion region = BinaryThresholdCore(method, lightDark, out threshold);
            usedThreshold = (int)Math.Round(threshold);
            return region;
        }

        private CvRegion BinaryThresholdCore(string method, string lightDark, out double usedThreshold)
        {
            Mat m = FirstMat();
            CvRegion region = new CvRegion();
            usedThreshold = 0;
            if (m == null) return region;

            string mm = (method ?? "max_separability").ToLowerInvariant();
            bool dark = (lightDark ?? "dark").ToLowerInvariant().Contains("dark");

            // 灰度直方图（归一化到 0..255，16bit 反算回原值）
            byte[] data = CvImageOps.Read(m, _pixelSize);
            double[] hist = new double[256];
            double scale = m.Depth() == MatType.CV_16U ? 255.0 / 65535.0 : 1.0;
            for (int i = 0; i < data.Length; i++)
            {
                double v = CvImageOps.Decode(data, i * _pixelSize, _pixelSize) * scale;
                int b = (int)Math.Round(v);
                if (b < 0) b = 0;
                if (b > 255) b = 255;
                hist[b]++;
            }

            double t;
            if (mm.Contains("smooth")) t = SmoothHistoThreshold(hist);
            else t = MaxSeparabilityThreshold(hist);

            // 原实现算出了 t 却忘了回写，调用方拿到的 usedThreshold 恒为 0。
            double tRaw = scale == 1.0 ? t : t / scale;
            usedThreshold = tRaw;

            // 原版 语义：'dark' 返回 g <= t 的暗区，'light' 返回 g > t 的亮区。
            if (dark) return Threshold(0, tRaw);
            return Threshold(tRaw + 1e-6, m.Depth() == MatType.CV_16U ? 65535.0 : 255.0);
        }

        /// <summary>
        /// 最大类间方差（Otsu）阈值。存在多个等价最优阈值（双峰间无像素）时取区间中点，
        /// 与 原版 max_separability 的落点一致；OpenCV 的 Otsu 在这种情形下取区间左端点。
        /// </summary>
        private static double MaxSeparabilityThreshold(double[] hist)
        {
            double total = 0, sumAll = 0;
            for (int v = 0; v < 256; v++) { total += hist[v]; sumAll += v * hist[v]; }
            if (total <= 0) return 0;

            double sumB = 0, wB = 0, best = -1;
            int first = 0, last = 0;
            for (int v = 0; v < 256; v++)
            {
                wB += hist[v];
                if (wB <= 0) continue;
                double wF = total - wB;
                if (wF <= 0) break;
                sumB += v * hist[v];
                double mB = sumB / wB, mF = (sumAll - sumB) / wF;
                double between = wB * wF * (mB - mF) * (mB - mF);
                if (between > best * (1 + 1e-9)) { best = between; first = v; last = v; }
                else if (between >= best * (1 - 1e-9)) { last = v; }
            }
            if (best <= 0) return 0;
            return (first + last) / 2.0;
        }

        /// <summary>smooth_histo：平滑直方图后在两个主峰之间取谷底。</summary>
        private static double SmoothHistoThreshold(double[] hist)
        {
            double[] k = new double[] { 0.06136, 0.24477, 0.38774, 0.24477, 0.06136 };
            double[] s = new double[256];
            for (int v = 0; v < 256; v++)
            {
                double acc = 0, wsum = 0;
                for (int d = -2; d <= 2; d++)
                {
                    int idx = v + d;
                    if (idx < 0 || idx > 255) continue;
                    acc += hist[idx] * k[d + 2];
                    wsum += k[d + 2];
                }
                s[v] = wsum > 0 ? acc / wsum : 0;
            }
            int p1 = 0, p2 = 255;
            double m1 = -1, m2 = -1;
            for (int v = 0; v < 128; v++) if (s[v] > m1) { m1 = s[v]; p1 = v; }
            for (int v = 128; v < 256; v++) if (s[v] > m2) { m2 = s[v]; p2 = v; }
            if (p1 >= p2) return MaxSeparabilityThreshold(hist);
            int best = p1;
            double minv = double.MaxValue;
            for (int v = p1; v <= p2; v++) if (s[v] < minv) { minv = s[v]; best = v; }
            return best;
        }

        public OpenCvDotNet.CvImage ChangeFormat(System.Int32 width, System.Int32 height)
        {
            Mat m = FirstMat();
            if (m == null || width <= 0 || height <= 0) return new CvImage();
            Mat dst = new Mat();
            Cv2.Resize(m, dst, new Size(width, height), 0, 0, InterpolationFlags.Linear);
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public OpenCvDotNet.CvImage Clone()
        {
            CvImage result = new CvImage();
            result.CopyFrom(this);
            if (_domainMask != null) result._domainMask = _domainMask.Clone();
            return result;
        }

        public OpenCvDotNet.CvImage ConcatObj(OpenCvDotNet.CvImage objects2)
        {
            CvImage result = new CvImage();
            result.CopyFrom(this);
            if (objects2 != null)
            {
                foreach (SharedMat sm in objects2._mats)
                {
                    if (sm == null) continue;
                    sm.AddRef();
                    result._mats.Add(sm);
                }
                result._pixelSize = objects2._pixelSize;
            }
            return result;
        }

        public OpenCvDotNet.CvImage CopyImage()
        {
            CvImage result = new CvImage();
            foreach (SharedMat sm in _mats)
            {
                if (sm == null || sm.Mat == null) continue;
                result.AddMat(sm.Mat.Clone());
            }
            result._pixelSize = _pixelSize;
            if (_domainMask != null) result._domainMask = _domainMask.Clone();
            return result;
        }

        public OpenCvDotNet.CvTuple CountChannels()
        {
            return TupleOf((double)_mats.Count);
        }

        public OpenCvDotNet.CvNCCModel CreateNccModel(OpenCvDotNet.CvTuple numLevels, System.Double angleStart, System.Double angleExtent, OpenCvDotNet.CvTuple angleStep, System.String metric)
        {
            return new CvNCCModel(this, CvCompatUtil.ToInt(numLevels, 1), angleStart, angleExtent,
                                 CvCompatUtil.ToDouble(angleStep), metric);
        }

        public OpenCvDotNet.CvNCCModel CreateNccModel(System.Int32 numLevels, System.Double angleStart, System.Double angleExtent, System.Double angleStep, System.String metric)
        {
            return new CvNCCModel(this, numLevels, angleStart, angleExtent, angleStep, metric);
        }

        public OpenCvDotNet.CvShapeModel CreateScaledShapeModel(OpenCvDotNet.CvTuple numLevels, System.Double angleStart, System.Double angleExtent, OpenCvDotNet.CvTuple angleStep, System.Double scaleMin, System.Double scaleMax, OpenCvDotNet.CvTuple scaleStep, OpenCvDotNet.CvTuple optimization, System.String metric, OpenCvDotNet.CvTuple contrast, OpenCvDotNet.CvTuple minContrast)
        {
            CvShapeModel scaled = new CvShapeModel();
            scaled.CreateScaledShapeModel(this, numLevels, angleStart, angleExtent, angleStep,
                                          scaleMin, scaleMax, angleStep, optimization, metric, contrast, minContrast);
            return scaled;
        }

        public OpenCvDotNet.CvShapeModel CreateScaledShapeModel(System.Int32 numLevels, System.Double angleStart, System.Double angleExtent, System.Double angleStep, System.Double scaleMin, System.Double scaleMax, System.Double scaleStep, System.String optimization, System.String metric, System.Int32 contrast, System.Int32 minContrast)
        {
            CvShapeModel scaled = new CvShapeModel();
            scaled.CreateScaledShapeModel(this, numLevels, angleStart, angleExtent, angleStep,
                                          scaleMin, scaleMax, scaleStep, optimization, metric, contrast, minContrast);
            return scaled;
        }

        public OpenCvDotNet.CvShapeModel CreateShapeModel(OpenCvDotNet.CvTuple numLevels, System.Double angleStart, System.Double angleExtent, OpenCvDotNet.CvTuple angleStep, OpenCvDotNet.CvTuple optimization, System.String metric, OpenCvDotNet.CvTuple contrast, OpenCvDotNet.CvTuple minContrast)
        {
            return new CvShapeModel(this, new CvTuple(numLevels), angleStart, angleExtent,
                                   new CvTuple(angleStep), new CvTuple(optimization ?? "auto"), metric,
                                   new CvTuple(contrast), new CvTuple(minContrast));
        }

        public OpenCvDotNet.CvShapeModel CreateShapeModel(System.Int32 numLevels, System.Double angleStart, System.Double angleExtent, System.Double angleStep, System.String optimization, System.String metric, System.Int32 contrast, System.Int32 minContrast)
        {
            return new CvShapeModel(this, numLevels, angleStart, angleExtent, angleStep, optimization, metric, contrast, minContrast);
        }

        public OpenCvDotNet.CvImage CropDomain()
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            Mat mask = ActiveMask();
            int x0 = m.Cols, y0 = m.Rows, x1 = -1, y1 = -1;
            byte[] mb = CvImageOps.Read(mask, 1);
            for (int y = 0; y < mask.Rows; y++)
            {
                for (int x = 0; x < mask.Cols; x++)
                {
                    if (mb[y * mask.Cols + x] == 0) continue;
                    if (x < x0) x0 = x; if (x > x1) x1 = x;
                    if (y < y0) y0 = y; if (y > y1) y1 = y;
                }
            }
            if (x1 < 0)
            {
                CvImage empty = new CvImage();
                empty.GenImageConst("byte", 1, 1);
                return empty;
            }
            Rect rect = new Rect(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            CvImage result = new CvImage();
            foreach (SharedMat sm in _mats)
            {
                if (sm == null || sm.Mat == null) continue;
                result.AddMat(sm.Mat.SubMat(rect).Clone());
            }
            result._pixelSize = _pixelSize;
            result._domainMask = mask.SubMat(rect).Clone();
            return result;
        }

        public OpenCvDotNet.CvImage Decompose3(out OpenCvDotNet.CvImage image2, out OpenCvDotNet.CvImage image3)
        {
            image2 = new CvImage();
            image3 = new CvImage();
            if (_mats.Count >= 3)
            {
                image2 = AccessChannel(2);
                image3 = AccessChannel(3);
                return AccessChannel(1);
            }
            CvImage same = Clone();
            image2 = Clone();
            image3 = Clone();
            return same;
        }

        public static OpenCvDotNet.CvImage Deserialize(System.IO.Stream stream)
        {
            CvImage image = new CvImage();
            if (stream == null) return image;
            try
            {
                using (var br = new System.IO.BinaryReader(stream, System.Text.Encoding.UTF8, true))
                    CvSer.ReadObject(br, image);
            }
            catch { }
            return image;
        }

        public void DumpWindowImage(OpenCvDotNet.CvWindow windowHandle)
        {
            // 从指定窗口抓取当前显示内容覆盖本图像（dump_window_image 的实例形式）
            if (windowHandle == null) return;
            CvObject grabbed;
            CvOperatorSet.DumpWindowImage(out grabbed, new CvTuple((CvHandle)windowHandle));
            var img = grabbed as CvImage;
            if (img != null) CvOperatorSet.ReplaceContent(this, img);
        }

        public OpenCvDotNet.CvXLDCont EdgesSubPix(System.String filter, System.Double alpha, OpenCvDotNet.CvTuple low, OpenCvDotNet.CvTuple high)
        {
            return EdgesCore(FirstValue(low), FirstValue(high));
        }

        public OpenCvDotNet.CvXLDCont EdgesSubPix(System.String filter, System.Double alpha, System.Int32 low, System.Int32 high)
        {
            return EdgesCore(low, high);
        }

        private CvXLDCont EdgesCore(double low, double high)
        {
            CvXLDCont result = new CvXLDCont();
            Mat m = FirstMat();
            if (m == null) return result;
            Mat gray = m.Channels() == 1 ? m : new Mat();
            if (m.Channels() > 1) Cv2.CvtColor(m, gray, ColorConversionCodes.BGR2GRAY);
            Mat edges = new Mat();
            Cv2.Canny(gray, edges, Math.Max(0, low), Math.Max(1, high));
            Point[][] contours;
            HierarchyIndex[] hierarchy;
            Cv2.FindContours(edges, out contours, out hierarchy, RetrievalModes.List, ContourApproximationModes.ApproxSimple);
            foreach (Point[] contour in contours)
            {
                List<Point2d> points = new List<Point2d>();
                foreach (Point p in contour) points.Add(new Point2d(p.X, p.Y));
                if (points.Count > 1) result.AddContour(points);
            }
            edges.Dispose();
            if (!ReferenceEquals(gray, m)) gray.Dispose();
            return result;
        }

        public OpenCvDotNet.CvImage Emphasize(System.Int32 maskWidth, System.Int32 maskHeight, System.Double factor)
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            Mat blur = new Mat();
            Cv2.Blur(m, blur, new Size(Math.Max(1, maskWidth), Math.Max(1, maskHeight)));
            Mat dst = new Mat();
            Cv2.AddWeighted(m, 1.0 + factor, blur, -factor, 0, dst);
            blur.Dispose();
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public void FindNccModel(OpenCvDotNet.CvNCCModel modelID, System.Double angleStart, System.Double angleExtent, System.Double minScore, System.Int32 numMatches, System.Double maxOverlap, System.String subPixel, OpenCvDotNet.CvTuple numLevels, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple angle, out OpenCvDotNet.CvTuple score)
        {
            if (modelID == null)
            {
                row = TupleOf(new double[0]); column = TupleOf(new double[0]);
                angle = TupleOf(new double[0]); score = TupleOf(new double[0]);
                return;
            }
            modelID.FindNccModel(this, angleStart, angleExtent, minScore, numMatches, maxOverlap,
                                 subPixel, CvCompatUtil.ToInt(numLevels, 1), out row, out column, out angle, out score);
        }

        public void FindNccModel(OpenCvDotNet.CvNCCModel modelID, System.Double angleStart, System.Double angleExtent, System.Double minScore, System.Int32 numMatches, System.Double maxOverlap, System.String subPixel, System.Int32 numLevels, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple angle, out OpenCvDotNet.CvTuple score)
        {
            if (modelID == null)
            {
                row = TupleOf(new double[0]); column = TupleOf(new double[0]);
                angle = TupleOf(new double[0]); score = TupleOf(new double[0]);
                return;
            }
            modelID.FindNccModel(this, angleStart, angleExtent, minScore, numMatches, maxOverlap,
                                 subPixel, numLevels, out row, out column, out angle, out score);
        }

        public void FindScaledShapeModel(OpenCvDotNet.CvShapeModel modelID, System.Double angleStart, System.Double angleExtent, System.Double scaleMin, System.Double scaleMax, OpenCvDotNet.CvTuple minScore, System.Int32 numMatches, System.Double maxOverlap, OpenCvDotNet.CvTuple subPixel, OpenCvDotNet.CvTuple numLevels, System.Double greediness, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple angle, out OpenCvDotNet.CvTuple scale, out OpenCvDotNet.CvTuple score)
        {
            if (modelID == null)
            {
                row = TupleOf(new double[0]); column = TupleOf(new double[0]); angle = TupleOf(new double[0]);
                scale = TupleOf(new double[0]); score = TupleOf(new double[0]);
                return;
            }
            modelID.FindScaledShapeModel(this, angleStart, angleExtent, scaleMin, scaleMax,
                                         new CvTuple(minScore), numMatches, maxOverlap,
                                         new CvTuple(subPixel ?? "true"), new CvTuple(numLevels), greediness,
                                         out row, out column, out angle, out scale, out score);
        }

        public void FindScaledShapeModel(OpenCvDotNet.CvShapeModel modelID, System.Double angleStart, System.Double angleExtent, System.Double scaleMin, System.Double scaleMax, System.Double minScore, System.Int32 numMatches, System.Double maxOverlap, System.String subPixel, System.Int32 numLevels, System.Double greediness, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple angle, out OpenCvDotNet.CvTuple scale, out OpenCvDotNet.CvTuple score)
        {
            if (modelID == null)
            {
                row = TupleOf(new double[0]); column = TupleOf(new double[0]); angle = TupleOf(new double[0]);
                scale = TupleOf(new double[0]); score = TupleOf(new double[0]);
                return;
            }
            modelID.FindScaledShapeModel(this, angleStart, angleExtent, scaleMin, scaleMax,
                                         minScore, numMatches, maxOverlap, subPixel, numLevels, greediness,
                                         out row, out column, out angle, out scale, out score);
        }

        public void FindScaledShapeModels(OpenCvDotNet.CvShapeModel[] modelIDs, OpenCvDotNet.CvTuple angleStart, OpenCvDotNet.CvTuple angleExtent, OpenCvDotNet.CvTuple scaleMin, OpenCvDotNet.CvTuple scaleMax, OpenCvDotNet.CvTuple minScore, OpenCvDotNet.CvTuple numMatches, OpenCvDotNet.CvTuple maxOverlap, OpenCvDotNet.CvTuple subPixel, OpenCvDotNet.CvTuple numLevels, OpenCvDotNet.CvTuple greediness, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple angle, out OpenCvDotNet.CvTuple scale, out OpenCvDotNet.CvTuple score, out OpenCvDotNet.CvTuple model)
        {
            // 直接复用形状模型上的多模型查找实现，避免这里退化成空壳
            CvShapeModel.FindScaledShapeModels(this, modelIDs, angleStart, angleExtent, scaleMin, scaleMax,
                                              minScore, numMatches, maxOverlap, subPixel, numLevels, greediness,
                                              out row, out column, out angle, out scale, out score, out model);
        }

        public void FindScaledShapeModels(OpenCvDotNet.CvShapeModel modelIDs, System.Double angleStart, System.Double angleExtent, System.Double scaleMin, System.Double scaleMax, System.Double minScore, System.Int32 numMatches, System.Double maxOverlap, System.String subPixel, System.Int32 numLevels, System.Double greediness, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple angle, out OpenCvDotNet.CvTuple scale, out OpenCvDotNet.CvTuple score, out OpenCvDotNet.CvTuple model)
        {
            if (modelIDs == null)
            {
                row = TupleOf(new double[0]); column = TupleOf(new double[0]); angle = TupleOf(new double[0]);
                scale = TupleOf(new double[0]); score = TupleOf(new double[0]); model = TupleOf(new double[0]);
                return;
            }
            modelIDs.FindScaledShapeModel(this, angleStart, angleExtent, scaleMin, scaleMax, minScore,
                                          numMatches, maxOverlap, subPixel, numLevels, greediness,
                                          out row, out column, out angle, out scale, out score);
            // 单模型入口：原版 语义下 model 索引恒为 0，长度与命中数一致
            model = new CvTuple();
            for (int i = 0; i < score.Length; i++) model.Append(new CvTuple(0));
        }

        public OpenCvDotNet.CvImage GaussFilter(System.Int32 size) { return GaussImage(size); }

        public OpenCvDotNet.CvImage GaussImage(System.Int32 size)
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            int k = Math.Max(1, size | 1);
            Mat dst = new Mat();
            Cv2.GaussianBlur(m, dst, new Size(k, k), 0);
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public void GenImage1(System.String type, System.Int32 width, System.Int32 height, System.IntPtr pixelPointer)
        {
            if (width <= 0 || height <= 0) return;
            int ps = CvImageOps.PixelSizeOf(type);
            Mat mat = new Mat(height, width, CvImageOps.TypeOf(ps));
            int len = width * height * ps;
            if (pixelPointer != IntPtr.Zero && len > 0)
            {
                byte[] buffer = new byte[len];
                Marshal.Copy(pixelPointer, buffer, 0, len);
                CvImageOps.Write(mat, buffer);
            }
            SetSingleMat(mat);
            _pixelSize = ps;
            _domainMask = null;
        }

        public void GenImage1Extern(System.String type, System.Int32 width, System.Int32 height, System.IntPtr pixelPointer, System.IntPtr clearProc)
        {
            // The pixel buffer is copied, so no external lifetime is required.
            GenImage1(type, width, height, pixelPointer);
        }

        public void GenImageConst(System.String type, System.Int32 width, System.Int32 height)
        {
            if (width <= 0 || height <= 0) return;
            int ps = CvImageOps.PixelSizeOf(type);
            Mat mat = new Mat(height, width, CvImageOps.TypeOf(ps));
            mat.SetTo(new Scalar(0));
            SetSingleMat(mat);
            _pixelSize = ps;
            _domainMask = null;
        }

        public void GenImageInterleaved(System.IntPtr pixelPointer, System.String colorFormat, System.Int32 originalWidth, System.Int32 originalHeight, System.Int32 alignment, System.String type, System.Int32 imageWidth, System.Int32 imageHeight, System.Int32 startRow, System.Int32 startColumn, System.Int32 bitsPerChannel, System.Int32 bitShift)
        {
            if (pixelPointer == IntPtr.Zero || originalWidth <= 0 || originalHeight <= 0) return;
            int bytesPerPixel = Math.Max(1, bitsPerChannel / 8) * 3;
            int len = originalWidth * originalHeight * bytesPerPixel;
            byte[] buffer = new byte[len];
            Marshal.Copy(pixelPointer, buffer, 0, len);
            Mat interleaved = new Mat(originalHeight, originalWidth, MatType.CV_8UC3);
            CvImageOps.Write(interleaved, buffer);
            Mat rgb = new Mat();
            string fmt = (colorFormat ?? "bgr").ToLowerInvariant();
            if (fmt.Contains("rgb")) interleaved.CopyTo(rgb);
            else Cv2.CvtColor(interleaved, rgb, ColorConversionCodes.BGR2RGB);
            Mat[] channels = Cv2.Split(rgb);
            SetSingleMat(null);
            foreach (Mat channel in channels) AddMat(channel);
            _pixelSize = 1;
            interleaved.Dispose();
            rgb.Dispose();
        }

        public OpenCvDotNet.CvImage GenImageProto(OpenCvDotNet.CvTuple grayval)
        {
            return GenImageProto(FirstValue(grayval));
        }

        public OpenCvDotNet.CvImage GenImageProto(System.Double grayval)
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            Mat dst = new Mat();
            m.CopyTo(dst);
            dst.SetTo(new Scalar(grayval));
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public OpenCvDotNet.CvRegion GetDomain()
        {
            Mat m = FirstMat();
            CvRegion region = new CvRegion();
            if (m == null) return region;
            Mat mask = ActiveMask();
            region.SetSingleMat(mask.Clone());
            region._pixelSize = 1;
            return region;
        }

        public OpenCvDotNet.CvTuple GetGrayval(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column)
        {
            double[] rows = Values(row);
            double[] cols = Values(column);
            int n = Math.Min(rows.Length, cols.Length);
            double[] result = new double[n];
            Mat m = FirstMat();
            byte[] data = m != null ? CvImageOps.Read(m, _pixelSize) : null;
            for (int i = 0; i < n; i++)
            {
                if (m == null || data == null) continue;
                int r = (int)rows[i], c = (int)cols[i];
                if (r < 0 || r >= m.Rows || c < 0 || c >= m.Cols) continue;
                result[i] = CvImageOps.Decode(data, (r * m.Cols + c) * _pixelSize, _pixelSize);
            }
            return TupleOf(result);
        }

        public OpenCvDotNet.CvTuple GetGrayval(System.Int32 row, System.Int32 column)
        {
            Mat m = FirstMat();
            if (m == null || row < 0 || row >= m.Rows || column < 0 || column >= m.Cols)
                return TupleOf(0.0);
            byte[] data = CvImageOps.Read(m, _pixelSize);
            return TupleOf(CvImageOps.Decode(data, (row * m.Cols + column) * _pixelSize, _pixelSize));
        }

        public OpenCvDotNet.CvTuple GetImagePointer1(out OpenCvDotNet.CvTuple type, out OpenCvDotNet.CvTuple width, out OpenCvDotNet.CvTuple height)
        {
            Mat m = FirstMat();
            type = TupleOf(m != null ? CvImageOps.TypeNameOf(m) : "byte");
            width = TupleOf((double)(m != null ? m.Cols : 0));
            height = TupleOf((double)(m != null ? m.Rows : 0));
            return TupleOf(m != null && m.Data != IntPtr.Zero ? (double)m.Data.ToInt64() : 0.0);
        }

        public System.IntPtr GetImagePointer1(out System.String type, out System.Int32 width, out System.Int32 height)
        {
            Mat m = FirstMat();
            type = m != null ? CvImageOps.TypeNameOf(m) : "byte";
            width = m != null ? m.Cols : 0;
            height = m != null ? m.Rows : 0;
            return m != null ? m.Data : IntPtr.Zero;
        }

        public void GetImageSize(out OpenCvDotNet.CvTuple width, out OpenCvDotNet.CvTuple height)
        {
            Mat m = FirstMat();
            width = TupleOf((double)(m != null ? m.Cols : 0));
            height = TupleOf((double)(m != null ? m.Rows : 0));
        }

        public void GetImageSize(out System.Int32 width, out System.Int32 height)
        {
            Mat m = FirstMat();
            width = m != null ? m.Cols : 0;
            height = m != null ? m.Rows : 0;
        }

        public OpenCvDotNet.CvImage GrayClosingRect(System.Int32 maskHeight, System.Int32 maskWidth)
        {
            return MorphRect(MorphTypes.Close, maskHeight, maskWidth);
        }

        public OpenCvDotNet.CvImage GrayDilation(OpenCvDotNet.CvImage SE)
        {
            Mat m = FirstMat();
            Mat kernel = SE != null ? SE.FirstMat() : null;
            if (m == null || kernel == null) return new CvImage();
            Mat dst = new Mat();
            Cv2.Dilate(m, dst, kernel);
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public OpenCvDotNet.CvImage GrayDilationRect(System.Int32 maskHeight, System.Int32 maskWidth)
        {
            return MorphRect(null, maskHeight, maskWidth, true);
        }

        public OpenCvDotNet.CvImage GrayErosion(OpenCvDotNet.CvImage SE)
        {
            Mat m = FirstMat();
            Mat kernel = SE != null ? SE.FirstMat() : null;
            if (m == null || kernel == null) return new CvImage();
            Mat dst = new Mat();
            Cv2.Erode(m, dst, kernel);
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public OpenCvDotNet.CvImage GrayErosionRect(System.Int32 maskHeight, System.Int32 maskWidth)
        {
            return MorphRect(null, maskHeight, maskWidth, false);
        }

        public OpenCvDotNet.CvImage GrayOpeningRect(System.Int32 maskHeight, System.Int32 maskWidth)
        {
            return MorphRect(MorphTypes.Open, maskHeight, maskWidth);
        }

        private CvImage MorphRect(MorphTypes? op, int maskHeight, int maskWidth, bool? dilate = null)
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            Mat kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(Math.Max(1, maskWidth), Math.Max(1, maskHeight)));
            Mat dst = new Mat();
            if (dilate.HasValue)
            {
                if (dilate.Value) Cv2.Dilate(m, dst, kernel);
                else Cv2.Erode(m, dst, kernel);
            }
            else
            {
                Cv2.MorphologyEx(m, dst, op.Value, kernel);
            }
            kernel.Dispose();
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public OpenCvDotNet.CvImage Illuminate(System.Int32 maskWidth, System.Int32 maskHeight, System.Double factor)
        {
            // 原版 illuminate：new = round((val - mean) * Factor) + orig（byte 图 val=127）。
            // 原实现直接转调 Emphasize，两者效果完全不同（illuminate 压照明不均，emphasize 锐化）。
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            Mat r = CvOperatorSet.EnhanceCore(m, maskWidth, maskHeight, factor, true);
            return CvImageOps.MakeImage(r, _pixelSize);
        }

        public OpenCvDotNet.CvTuple Intensity(OpenCvDotNet.CvRegion regions, out OpenCvDotNet.CvTuple deviation)
        {
            double dev;
            double mean = Intensity(regions, out dev);
            deviation = TupleOf(dev);
            return TupleOf(mean);
        }

        public System.Double Intensity(OpenCvDotNet.CvRegion regions, out System.Double deviation)
        {
            // 原版 intensity：区域像素的均值与标准差（不是 (max+min)/2 与 (max-min)/2，
            // 那是把极值统计冒充成灰度统计，用在灰度判断上会系统性算错）。
            Mat m = FirstMat();
            deviation = 0;
            if (m == null) return 0;
            byte[] data = CvImageOps.Read(m, _pixelSize);
            byte[] regionMask = null;
            Mat regionMat = regions != null ? regions.FirstMat() : null;
            if (regionMat != null && regionMat.Rows == m.Rows && regionMat.Cols == m.Cols)
                regionMask = CvImageOps.Read(regionMat, 1);
            byte[] domain = ActiveMask() != null ? CvImageOps.Read(ActiveMask(), 1) : null;
            double sum = 0, sq = 0; int n = 0;
            int count = m.Rows * m.Cols;
            for (int i = 0; i < count; i++)
            {
                if (regionMask != null && regionMask[i] == 0) continue;
                if (domain != null && domain[i] == 0) continue;
                double v = CvImageOps.Decode(data, i * _pixelSize, _pixelSize);
                sum += v; sq += v * v; n++;
            }
            if (n == 0) return 0;
            double mean = sum / n;
            deviation = Math.Sqrt(Math.Max(0, sq / n - mean * mean));
            return mean;
        }

        public OpenCvDotNet.CvImage InvertImage()
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            return CvImageOps.MakeImage(CvOperatorSet.InvertCore(m), _pixelSize);
        }

        public OpenCvDotNet.CvImage MeanImage(System.Int32 maskWidth, System.Int32 maskHeight)
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            Mat dst = new Mat();
            Cv2.Blur(m, dst, new Size(Math.Max(1, maskWidth), Math.Max(1, maskHeight)));
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public void MeasurePairs(OpenCvDotNet.CvMeasure measureHandle, System.Double sigma, System.Double threshold, System.String transition, System.String select, out OpenCvDotNet.CvTuple rowEdgeFirst, out OpenCvDotNet.CvTuple columnEdgeFirst, out OpenCvDotNet.CvTuple amplitudeFirst, out OpenCvDotNet.CvTuple rowEdgeSecond, out OpenCvDotNet.CvTuple columnEdgeSecond, out OpenCvDotNet.CvTuple amplitudeSecond, out OpenCvDotNet.CvTuple intraDistance, out OpenCvDotNet.CvTuple interDistance)
        {
            if (measureHandle != null)
            {
                measureHandle.MeasurePairs(this, sigma, threshold, transition, select,
                    out rowEdgeFirst, out columnEdgeFirst, out amplitudeFirst,
                    out rowEdgeSecond, out columnEdgeSecond, out amplitudeSecond,
                    out intraDistance, out interDistance);
                return;
            }
            rowEdgeFirst = TupleOf(new double[0]); columnEdgeFirst = TupleOf(new double[0]);
            amplitudeFirst = TupleOf(new double[0]); rowEdgeSecond = TupleOf(new double[0]);
            columnEdgeSecond = TupleOf(new double[0]); amplitudeSecond = TupleOf(new double[0]);
            intraDistance = TupleOf(new double[0]); interDistance = TupleOf(new double[0]);
        }

        public void MeasurePos(OpenCvDotNet.CvMeasure measureHandle, System.Double sigma, System.Double threshold, System.String transition, System.String select, out OpenCvDotNet.CvTuple rowEdge, out OpenCvDotNet.CvTuple columnEdge, out OpenCvDotNet.CvTuple amplitude, out OpenCvDotNet.CvTuple distance)
        {
            if (measureHandle != null)
            {
                measureHandle.MeasurePos(this, sigma, threshold, transition, select,
                    out rowEdge, out columnEdge, out amplitude, out distance);
                return;
            }
            rowEdge = TupleOf(new double[0]); columnEdge = TupleOf(new double[0]);
            amplitude = TupleOf(new double[0]); distance = TupleOf(new double[0]);
        }

        public OpenCvDotNet.CvImage MedianImage(System.String maskType, System.Int32 radius, OpenCvDotNet.CvTuple margin)
        {
            return MedianImage(maskType, radius, "mirrored");
        }

        public OpenCvDotNet.CvImage MedianImage(System.String maskType, System.Int32 radius, System.String margin)
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            // 与静态入口共用实现：maskType（circle/square）与 margin（mirrored/continued/数值）均生效。
            Mat dst = CvOperatorSet.MedianCore(m, maskType, Math.Max(1, radius), margin);
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public void MinMaxGray(OpenCvDotNet.CvRegion regions, OpenCvDotNet.CvTuple percent, out OpenCvDotNet.CvTuple min, out OpenCvDotNet.CvTuple max, out OpenCvDotNet.CvTuple range)
        {
            double mn, mx, rg;
            MinMaxGray(regions, FirstValue(percent), out mn, out mx, out rg);
            min = TupleOf(mn); max = TupleOf(mx); range = TupleOf(rg);
        }

        public void MinMaxGray(OpenCvDotNet.CvRegion regions, System.Double percent, out System.Double min, out System.Double max, out System.Double range)
        {
            Mat m = FirstMat();
            if (m == null) { min = 0; max = 0; range = 0; return; }
            byte[] data = CvImageOps.Read(m, _pixelSize);
            byte[] regionMask = null;
            Mat regionMat = regions != null ? regions.FirstMat() : null;
            if (regionMat != null && regionMat.Rows == m.Rows && regionMat.Cols == m.Cols)
                regionMask = CvImageOps.Read(regionMat, 1);
            byte[] domain = ActiveMask() != null ? CvImageOps.Read(ActiveMask(), 1) : null;
            // 原版：percent>0 时两端各剔除 percent/2 % 的极值（合计 percent），
            // 原实现直接忽略该参数，percent 一大 min/max 就被飞点污染。
            List<double> vals = new List<double>();
            int count = m.Rows * m.Cols;
            for (int i = 0; i < count; i++)
            {
                if (regionMask != null && regionMask[i] == 0) continue;
                if (domain != null && domain[i] == 0) continue;
                vals.Add(CvImageOps.Decode(data, i * _pixelSize, _pixelSize));
            }
            if (vals.Count == 0) { min = 0; max = 0; range = 0; return; }
            int trim = (int)Math.Floor(vals.Count * Math.Max(0, percent) / 100.0 / 2.0);
            if (trim > 0)
            {
                vals.Sort();
                min = vals[trim];
                max = vals[vals.Count - 1 - trim];
            }
            else
            {
                double lo = vals[0], hi = vals[0];
                for (int i = 1; i < vals.Count; i++) { if (vals[i] < lo) lo = vals[i]; if (vals[i] > hi) hi = vals[i]; }
                min = lo; max = hi;
            }
            range = max - min;
        }

        public OpenCvDotNet.CvImage MirrorImage(System.String mode)
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            // 原版：'row'=上下翻转(行序颠倒)、'column'=左右翻转、'diagonal'=沿主对角线转置、
            // 'anti_diagonal'=沿副对角线转置。原实现把 'diagonal' 当成 Flip(-1)（180°旋转），方向全错。
            string md = (mode ?? "row").ToLowerInvariant();
            Mat dst = new Mat();
            if (md.Contains("diagonal"))
            {
                Cv2.Transpose(m, dst);
                if (md.Contains("anti")) { Mat t = dst; dst = new Mat(); Cv2.Flip(t, dst, (FlipMode)(-1)); t.Dispose(); }
            }
            else
            {
                int flipCode = md.Contains("column") ? 1 : 0;
                Cv2.Flip(m, dst, (FlipMode)flipCode);
            }
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public void OverpaintRegion(OpenCvDotNet.CvRegion region, OpenCvDotNet.CvTuple grayval, System.String type)
        {
            OverpaintCore(region, FirstValue(grayval));
        }

        public void OverpaintRegion(OpenCvDotNet.CvRegion region, System.Double grayval, System.String type)
        {
            OverpaintCore(region, grayval);
        }

        internal void OverpaintCore(CvRegion region, double grayval)
        {
            Mat m = FirstMat();
            Mat regionMat = region != null ? region.FirstMat() : null;
            if (m == null || regionMat == null) return;
            int count = Math.Min(m.Rows * m.Cols, regionMat.Rows * regionMat.Cols);
            byte[] data = CvImageOps.Read(m, _pixelSize);
            byte[] mask = CvImageOps.Read(regionMat, 1);
            for (int i = 0; i < count; i++)
            {
                if (mask[i] == 0) continue;
                CvImageOps.Encode(data, i * _pixelSize, _pixelSize, grayval);
            }
            CvImageOps.Write(m, data);
        }

        public OpenCvDotNet.CvImage PaintRegion(OpenCvDotNet.CvRegion region, OpenCvDotNet.CvTuple grayval, System.String type)
        {
            return PaintRegion(region, FirstValue(grayval), type);
        }

        public OpenCvDotNet.CvImage PaintRegion(OpenCvDotNet.CvRegion region, System.Double grayval, System.String type)
        {
            CvImage result = Clone();
            result.OverpaintCore(region, grayval);
            return result;
        }

        public void ReadImage(OpenCvDotNet.CvTuple fileName)
        {
            ReadImage(ToStringOfTuple(fileName));
        }

        public void ReadImage(System.String fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return;
            Mat img = CvImageIo.ReadMat(fileName);
            if (img == null || img.Empty())
            {
                if (img != null) img.Dispose();
                return;
            }
            _pixelSize = img.Depth() == MatType.CV_32F ? 4 :
                         (img.Depth() == MatType.CV_16U || img.Depth() == MatType.CV_16S) ? 2 : 1;
            SetSingleMat(null);
            if (img.Channels() == 1)
            {
                AddMat(img.Clone());
            }
            else
            {
                Mat rgb = new Mat();
                Cv2.CvtColor(img, rgb, img.Channels() == 4 ? ColorConversionCodes.BGRA2RGB : ColorConversionCodes.BGR2RGB);
                Mat[] channels = Cv2.Split(rgb);
                foreach (Mat channel in channels) AddMat(channel);
                rgb.Dispose();
            }
            img.Dispose();
            if (_domainMask != null) { _domainMask.Dispose(); _domainMask = null; }
            _objClass = "image";
        }

        private static string ToStringOfTuple(CvTuple tuple)
        {
            string text = tuple != null ? tuple.ToString() : string.Empty;
            if (text.Length >= 2 && text[0] == '\'' && text[text.Length - 1] == '\'')
                text = text.Substring(1, text.Length - 2);
            return text;
        }

        public OpenCvDotNet.CvImage ReduceDomain(OpenCvDotNet.CvRegion region)
        {
            CvImage result = Clone();
            if (region == null) return result;
            Mat regionMat = region.FirstMat();
            Mat first = result.FirstMat();
            if (regionMat == null || first == null)
                return result;

            if (regionMat.Rows != first.Rows || regionMat.Cols != first.Cols)
            {
                // 区域掩膜是按"包围到最右下角"存的（见 GenRectangle1/GenCircle 的 EnsureMask(r2+1, c2+1)），
                // 尺寸通常小于图像。以前这里直接 return，等于**整个 ROI 被静默忽略**：
                // 斑点分析先 ReduceDomain 再 Threshold(0,80)，结果把区域外的黑底也当成缺陷——
                // 表现是"ROI 明明画了却越界报缺陷"。正确做法是把掩膜嵌进整图大小的画布再继续。
                var full = new Mat(first.Rows, first.Cols, MatType.CV_8UC1, new Scalar(0));
                int w = Math.Min(regionMat.Cols, first.Cols);
                int h = Math.Min(regionMat.Rows, first.Rows);
                using (var src = regionMat.SubMat(0, h, 0, w))
                using (var dst = full.SubMat(0, h, 0, w))
                {
                    src.CopyTo(dst);
                }
                regionMat = full;
            }

            byte[] mask = CvImageOps.Read(regionMat, 1);
            foreach (SharedMat sm in result._mats)
            {
                if (sm == null || sm.Mat == null) continue;
                byte[] data = CvImageOps.Read(sm.Mat, _pixelSize);
                for (int i = 0; i < mask.Length; i++)
                {
                    if (mask[i] != 0) continue;
                    CvImageOps.Encode(data, i * _pixelSize, _pixelSize, 0);
                }
                CvImageOps.Write(sm.Mat, data);
            }
            if (result._domainMask != null) result._domainMask.Dispose();
            result._domainMask = regionMat.Clone();
            return result;
        }

        public OpenCvDotNet.CvImage RotateImage(OpenCvDotNet.CvTuple phi, System.String interpolation)
        {
            return RotateImage(FirstValue(phi), interpolation);
        }

        public OpenCvDotNet.CvImage RotateImage(System.Double phi, System.String interpolation)
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            double angle = phi;
            if (angle > 180) angle -= 360;
            if (angle < -180) angle += 360;
            Mat rot = Cv2.GetRotationMatrix2D(new Point2f(m.Cols / 2f, m.Rows / 2f), angle, 1.0);
            Mat dst = new Mat();
            InterpolationFlags flags = (interpolation != null && interpolation.ToLowerInvariant().Contains("nearest"))
                ? InterpolationFlags.Nearest : InterpolationFlags.Linear;
            Cv2.WarpAffine(m, dst, rot, new Size(m.Cols, m.Rows), flags);
            rot.Dispose();
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public OpenCvDotNet.CvImage ScaleImage(OpenCvDotNet.CvTuple mult, OpenCvDotNet.CvTuple add)
        {
            return ScaleImage(FirstValue(mult), FirstValue(add));
        }

        public OpenCvDotNet.CvImage ScaleImage(System.Double mult, System.Double add)
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            Mat dst = new Mat();
            m.ConvertTo(dst, m.Type(), mult, add);
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public void Serialize(System.IO.Stream stream)
        {
            if (stream == null) return;
            using (var bw = new System.IO.BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                CvSer.WriteObject(bw, this);
        }

        public OpenCvDotNet.CvSerializedItem SerializeImage()
        {
            using (var ms = new System.IO.MemoryStream())
            {
                Serialize(ms);
                return new CvSerializedItem(ms.ToArray());
            }
        }

        // 原版 原版 的 CvImage 提供无参 Serialize()（返回 CvSerializedItem）与
        // Deserialize(CvSerializedItem)，这里保持同名同签名，便于直接替换。
        public OpenCvDotNet.CvSerializedItem Serialize()
        {
            return SerializeImage();
        }

        public void Deserialize(OpenCvDotNet.CvSerializedItem serializedItem)
        {
            if (serializedItem == null) return;
            byte[] data = serializedItem.GetData();
            if (data == null || data.Length == 0) return;
            CvSer.ReadPayload(data, this);
        }

        public OpenCvDotNet.CvImage SmoothImage(System.String filter, System.Double alpha)
        {
            Mat m = FirstMat();
            if (m == null) return new CvImage();
            // 与静态入口共用同一换算（σ(deriche2)=0.885/α 等），避免两入口语义走散。
            Mat dst = CvOperatorSet.SmoothCore(m, filter, alpha);
            return CvImageOps.MakeImage(dst, _pixelSize);
        }

        public OpenCvDotNet.CvRegion Threshold(OpenCvDotNet.CvTuple minGray, OpenCvDotNet.CvTuple maxGray)
        {
            return Threshold(FirstValue(minGray), FirstValue(maxGray));
        }

        public OpenCvDotNet.CvRegion Threshold(System.Double minGray, System.Double maxGray)
        {
            CvRegion region = new CvRegion();
            Mat m = FirstMat();
            if (m == null) return region;
            Mat mask = new Mat(m.Rows, m.Cols, MatType.CV_8UC1);
            byte[] data = CvImageOps.Read(m, _pixelSize);
            byte[] dst = new byte[m.Rows * m.Cols];
            byte[] domain = ActiveMask() != null ? CvImageOps.Read(ActiveMask(), 1) : null;
            for (int i = 0; i < dst.Length; i++)
            {
                double v = CvImageOps.Decode(data, i * _pixelSize, _pixelSize);
                dst[i] = (v >= minGray && v <= maxGray && (domain == null || domain[i] != 0)) ? (byte)255 : (byte)0;
            }
            CvImageOps.Write(mask, dst);
            region.SetSingleMat(mask);
            region._pixelSize = 1;
            region._objClass = "region";
            return region;
        }

        public OpenCvDotNet.CvImage TransFromRgb(OpenCvDotNet.CvImage imageGreen, OpenCvDotNet.CvImage imageBlue, out OpenCvDotNet.CvImage imageResult2, out OpenCvDotNet.CvImage imageResult3, System.String colorSpace)
        {
            imageResult2 = new CvImage();
            imageResult3 = new CvImage();
            Mat red = FirstMat();
            Mat green = imageGreen != null ? imageGreen.FirstMat() : null;
            Mat blue = imageBlue != null ? imageBlue.FirstMat() : null;
            if (red == null || green == null || blue == null) return Clone();

            Mat rgb = new Mat();
            Cv2.Merge(new Mat[] { red, green, blue }, rgb);
            Mat bgr = new Mat();
            Cv2.CvtColor(rgb, bgr, ColorConversionCodes.RGB2BGR);
            Mat dst = new Mat();
            string space = (colorSpace ?? "").ToLowerInvariant().Replace("'", "");
            ColorConversionCodes? code = null;
            if (space.Contains("hsv")) code = ColorConversionCodes.BGR2HSV;
            else if (space.Contains("hsi") || space.Contains("hls")) code = ColorConversionCodes.BGR2HLS;
            else if (space.Contains("lab") || space.Contains("cielab")) code = ColorConversionCodes.BGR2Lab;
            else if (space.Contains("yuv") || space.Contains("ycrcb")) code = ColorConversionCodes.BGR2YCrCb;

            if (!code.HasValue) bgr.CopyTo(dst);
            else Cv2.CvtColor(bgr, dst, code.Value);
            Mat[] channels = Cv2.Split(dst);
            if (channels.Length >= 3)
            {
                imageResult2 = CvImageOps.MakeImage(channels[1], _pixelSize);
                imageResult3 = CvImageOps.MakeImage(channels[2], _pixelSize);
                rgb.Dispose(); bgr.Dispose(); dst.Dispose();
                return CvImageOps.MakeImage(channels[0], _pixelSize);
            }
            rgb.Dispose(); bgr.Dispose(); dst.Dispose();
            return Clone();
        }

        public OpenCvDotNet.CvRegion VarThreshold(System.Int32 maskWidth, System.Int32 maskHeight, OpenCvDotNet.CvTuple stdDevScale, OpenCvDotNet.CvTuple absThreshold, System.String lightDark)
        {
            return VarThreshold(maskWidth, maskHeight, FirstValue(stdDevScale), FirstValue(absThreshold), lightDark);
        }

        public OpenCvDotNet.CvRegion VarThreshold(System.Int32 maskWidth, System.Int32 maskHeight, System.Double stdDevScale, System.Double absThreshold, System.String lightDark)
        {
            CvRegion region = new CvRegion();
            Mat m = FirstMat();
            if (m == null) return region;
            Mat mean = new Mat();
            Cv2.Blur(m, mean, new Size(Math.Max(1, maskWidth), Math.Max(1, maskHeight)));
            byte[] data = CvImageOps.Read(m, _pixelSize);
            byte[] meanData = CvImageOps.Read(mean, _pixelSize);
            Mat mask = new Mat(m.Rows, m.Cols, MatType.CV_8UC1);
            byte[] dst = new byte[m.Rows * m.Cols];
            bool dark = (lightDark ?? "dark").ToLowerInvariant().Contains("dark");
            for (int i = 0; i < dst.Length; i++)
            {
                double v = CvImageOps.Decode(data, i * _pixelSize, _pixelSize);
                double local = CvImageOps.Decode(meanData, i * _pixelSize, _pixelSize);
                double threshold = local + stdDevScale * Math.Abs(v - local) + absThreshold;
                bool inside = dark ? (v <= threshold) : (v >= threshold);
                dst[i] = inside ? (byte)255 : (byte)0;
            }
            CvImageOps.Write(mask, dst);
            mean.Dispose();
            region.SetSingleMat(mask);
            region._pixelSize = 1;
            return region;
        }

        public void WriteImage(System.String format, OpenCvDotNet.CvTuple fillColor, OpenCvDotNet.CvTuple fileName)
        {
            WriteImage(format, (int)FirstValue(fillColor), ToStringOfTuple(fileName));
        }

        public void WriteImage(System.String format, System.Int32 fillColor, System.String fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return;
            Mat m = FirstMat();
            if (m == null || m.Empty()) return;
            try
            {
                if (m.Channels() == 1)
                {
                    CvImageIo.WriteMat(m, fileName);
                }
                else
                {
                    Mat bgr = new Mat();
                    Cv2.CvtColor(m, bgr, m.Channels() == 4 ? ColorConversionCodes.RGBA2BGR : ColorConversionCodes.RGB2BGR);
                    CvImageIo.WriteMat(bgr, fileName);
                    bgr.Dispose();
                }
            }
            catch (Exception)
            {
                // TODO: map unsupported formats (e.g. "png best", "tiff") to ImWrite params.
            }
        }

        /// <summary>原版 reports the pixel type, e.g. "byte", "uint2", "real".</summary>
        public OpenCvDotNet.CvTuple GetImageType()
        {
            if (_mats == null || _mats.Count == 0) return new CvTuple("byte");
            Mat p = _mats[0].Mat;
            switch (p.Depth())
            {
                case MatType.CV_8U: return new CvTuple("byte");
                case MatType.CV_8S: return new CvTuple("byte");
                case MatType.CV_16U: return new CvTuple("uint2");
                case MatType.CV_16S: return new CvTuple("int2");
                case MatType.CV_32S: return new CvTuple("int4");
                case MatType.CV_32F: return new CvTuple("real");
                case MatType.CV_64F: return new CvTuple("real");
                default: return new CvTuple("byte");
            }
        }

        public void MinMaxGray(OpenCvDotNet.CvImage image, System.Double percent, out System.Double min, out System.Double max, out System.Double range)
        {
            MinMaxGray(image == null ? null : image.GetDomain(), percent, out min, out max, out range);
        }

        public void MinMaxGray(OpenCvDotNet.CvImage image, OpenCvDotNet.CvTuple percent, out OpenCvDotNet.CvTuple min, out OpenCvDotNet.CvTuple max, out OpenCvDotNet.CvTuple range)
        {
            double mn, mx, rg;
            MinMaxGray(image, FirstValue(percent), out mn, out mx, out rg);
            min = new CvTuple(mn); max = new CvTuple(mx); range = new CvTuple(rg);
        }

        public void AreaCenter(out System.Double area, out System.Double row, out System.Double column)
        {
            CvRegion reg = GetDomain();
            int a = reg.AreaCenter(out row, out column);
            area = a;
        }

        public OpenCvDotNet.CvTuple AreaCenter()
        {
            double a, r, c;
            AreaCenter(out a, out r, out c);
            return new CvTuple(new[] { a, r, c });
        }
    }
}
