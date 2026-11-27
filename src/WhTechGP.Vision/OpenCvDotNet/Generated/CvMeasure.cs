// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: 1D edge measurement (caliper) along a rectangle or circular arc.
// A grayscale profile is sampled across the measure rectangle, Gaussian smoothed and
// differentiated; edges are detected by gradient threshold and transition polarity.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    [Serializable]
    public class CvMeasure : CvHandle, ISerializable
    {
        // Rectangle geometry. Phi is the direction of the measure (long) axis.
        private double _row, _column, _phi, _length1, _length2;
        private double _centerRow, _centerCol, _radius, _angleStart, _angleExtent, _annulusRadius;
        private bool _arc;
        private int _width, _height;
        private string _interpolation = "nearest_neighbor";

        private void MarkInitialized()
        {
            if (this.Handle == IntPtr.Zero) this.Handle = CvCompatUtil.NewHandle();
        }

        #region Constructors

        public CvMeasure() { MarkInitialized(); }

        public CvMeasure(IntPtr handle)
        {
            this.Handle = handle == IntPtr.Zero ? CvCompatUtil.NewHandle() : handle;
        }

        public CvMeasure(CvHandle handle)
        {
            this.Handle = handle != null && handle.Handle != IntPtr.Zero ? handle.Handle : CvCompatUtil.NewHandle();
        }

        public CvMeasure(CvTuple centerRow, CvTuple centerCol, CvTuple radius, CvTuple angleStart,
            CvTuple angleExtent, CvTuple annulusRadius, int width, int height, string interpolation)
        {
            InitArc(CvCompatUtil.ToDouble(centerRow), CvCompatUtil.ToDouble(centerCol),
                CvCompatUtil.ToDouble(radius), CvCompatUtil.ToDouble(angleStart),
                CvCompatUtil.ToDouble(angleExtent), CvCompatUtil.ToDouble(annulusRadius),
                width, height, interpolation);
        }

        public CvMeasure(double centerRow, double centerCol, double radius, double angleStart,
            double angleExtent, double annulusRadius, int width, int height, string interpolation)
        {
            InitArc(centerRow, centerCol, radius, angleStart, angleExtent, annulusRadius, width, height, interpolation);
        }

        public CvMeasure(CvTuple row, CvTuple column, CvTuple phi, CvTuple length1, CvTuple length2,
            int width, int height, string interpolation)
        {
            InitRectangle(CvCompatUtil.ToDouble(row), CvCompatUtil.ToDouble(column),
                CvCompatUtil.ToDouble(phi), CvCompatUtil.ToDouble(length1), CvCompatUtil.ToDouble(length2),
                width, height, interpolation);
        }

        public CvMeasure(double row, double column, double phi, double length1, double length2,
            int width, int height, string interpolation)
        {
            InitRectangle(row, column, phi, length1, length2, width, height, interpolation);
        }

        public CvMeasure(SerializationInfo info, StreamingContext context)
        {
            byte[] payload = CvSer.Get(info);
            if (payload != null && payload.Length > 0)
            {
                try
                {
                    using (MemoryStream ms = new MemoryStream(payload))
                    using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                    {
                        _row = br.ReadDouble(); _column = br.ReadDouble(); _phi = br.ReadDouble();
                        _length1 = br.ReadDouble(); _length2 = br.ReadDouble();
                        _width = br.ReadInt32(); _height = br.ReadInt32();
                    }
                    MarkInitialized();
                    return;
                }
                catch { }
            }
            try
            {
                _row = info.GetDouble("row");
                _column = info.GetDouble("column");
                _phi = info.GetDouble("phi");
                _length1 = info.GetDouble("length1");
                _length2 = info.GetDouble("length2");
                _width = info.GetInt32("width");
                _height = info.GetInt32("height");
            }
            catch { }
            MarkInitialized();
        }

        private void InitRectangle(double row, double column, double phi, double length1, double length2,
            int width, int height, string interpolation)
        {
            _arc = false;
            _row = row; _column = column; _phi = phi;
            _length1 = length1; _length2 = length2;
            _width = width; _height = height;
            _interpolation = interpolation ?? "nearest_neighbor";
            MarkInitialized();
        }

        private void InitArc(double centerRow, double centerCol, double radius, double angleStart,
            double angleExtent, double annulusRadius, int width, int height, string interpolation)
        {
            _arc = true;
            _centerRow = centerRow; _centerCol = centerCol;
            _radius = radius; _angleStart = angleStart; _angleExtent = angleExtent;
            _annulusRadius = annulusRadius;
            _width = width; _height = height;
            _interpolation = interpolation ?? "nearest_neighbor";
            // Arc measurements are approximated by a tangential rectangle at the arc center.
            double mid = angleStart + angleExtent / 2.0;
            _row = centerRow + radius * Math.Sin(mid);
            _column = centerCol + radius * Math.Cos(mid);
            _phi = mid + Math.PI / 2.0;
            _length1 = Math.Abs(radius * angleExtent / 2.0);
            _length2 = annulusRadius;
            MarkInitialized();
        }

        public void GenMeasureRectangle2(CvTuple row, CvTuple column, CvTuple phi, CvTuple length1,
            CvTuple length2, int width, int height, string interpolation)
        {
            InitRectangle(CvCompatUtil.ToDouble(row), CvCompatUtil.ToDouble(column), CvCompatUtil.ToDouble(phi),
                CvCompatUtil.ToDouble(length1), CvCompatUtil.ToDouble(length2), width, height, interpolation);
        }

        public void GenMeasureRectangle2(double row, double column, double phi, double length1,
            double length2, int width, int height, string interpolation)
        {
            InitRectangle(row, column, phi, length1, length2, width, height, interpolation);
        }

        #endregion

        #region Profile / edge detection

        private sealed class Edge
        {
            internal double Row, Col, Amplitude;
            internal double Position; // signed position along the measure axis
            internal double Strength; // |derivative| peak,用于最小间距抑制
        }

        /// <summary>
        /// 读取原始位深的灰度（不降到 8bit）。float / 16bit 图的亚像素信息必须保留，
        /// 否则测量前就被量化掉，后续再精细也补不回来。
        /// </summary>
        private static double[] GetPixels(CvImage image, out int w, out int h)
        {
            w = 0; h = 0;
            if (image == null) return null;
            OpenCvSharp.Mat m = image.FirstMat();
            if (m == null || m.Empty()) return null;
            w = m.Cols; h = m.Rows;
            int ps = image._pixelSize;
            byte[] raw = CvImageOps.Read(m, ps);
            double[] pix = new double[w * h];
            for (int i = 0; i < pix.Length; i++)
                pix[i] = CvImageOps.Decode(raw, i * ps, ps);
            return pix;
        }

        private static double SampleBilinear(double[] px, int w, int h, double row, double col)
        {
            if (px == null || w <= 0 || h <= 0) return 0;
            if (row < 0 || col < 0 || row > h - 1 || col > w - 1) return 0;
            int r0 = (int)row, c0 = (int)col;
            int r1 = r0 + 1 < h ? r0 + 1 : r0;
            int c1 = c0 + 1 < w ? c0 + 1 : c0;
            double fr = row - r0, fc = col - c0;
            double v00 = px[r0 * w + c0], v01 = px[r0 * w + c1];
            double v10 = px[r1 * w + c0], v11 = px[r1 * w + c1];
            return v00 * (1 - fr) * (1 - fc) + v01 * (1 - fr) * fc
                 + v10 * fr * (1 - fc) + v11 * fr * fc;
        }

        /// <summary>
        /// 卡尺 1D 边缘检测（与 原版 measure_pos/measure_pairs 语义对齐）：
        /// 1) 沿测量方向按 0.5 像素步长双线性采样，Length2 方向取平均（抗噪）；
        /// 2) 高斯平滑后求中心差分导数；
        /// 3) 非极大值抑制 + 最小间距，取导数局部极值；
        /// 4) 抛物线插值得到亚像素位置；
        /// 5) amplitude = 边缘两侧灰度均值差（Δg），与 原版 的 edge amplitude 同量纲。
        /// </summary>
        private List<Edge> DetectEdges(CvImage image, double sigma, double threshold, string transition)
        {
            int w, h;
            double[] pixels = GetPixels(image, out w, out h);
            if (pixels == null) return new List<Edge>();
            return DetectEdges(pixels, w, h, sigma, threshold, transition);
        }

        private List<Edge> DetectEdges(double[] pixels, int w, int h, double sigma, double threshold, string transition)
        {
            List<Edge> edges = new List<Edge>();
            if (pixels == null || w <= 0 || h <= 0) return edges;

            const double step = 0.5;                       // 采样步长（像素）
            double half = Math.Max(1.0, Math.Abs(_length1));
            double band = Math.Max(0.0, Math.Abs(_length2));
            int samples = (int)Math.Ceiling(2 * half / step) + 1;
            if (samples < 5) samples = 5;
            double[] profile = new double[samples];
            double[] positions = new double[samples];
            double ct = Math.Cos(_phi), st = Math.Sin(_phi);

            int bandSteps = Math.Max(1, (int)Math.Ceiling(2 * band));
            for (int i = 0; i < samples; i++)
            {
                double t = -half + i * step;
                positions[i] = t;
                double sum = 0;
                for (int k = 0; k <= bandSteps; k++)
                {
                    double s = -band + 2 * band * k / bandSteps;
                    double x = _column + t * ct - s * st;
                    double y = _row + t * st + s * ct;
                    sum += SampleBilinear(pixels, w, h, y, x);
                }
                profile[i] = sum / (bandSteps + 1);
            }

            // 高斯平滑（sigma 单位：像素）
            double ssigma = Math.Max(0.3, sigma);
            int radius = Math.Max(1, (int)Math.Ceiling(3 * ssigma / step));
            double[] kernel = new double[2 * radius + 1];
            double ksum = 0;
            for (int i = -radius; i <= radius; i++)
            {
                double kv = Math.Exp(-(i * step) * (i * step) / (2 * ssigma * ssigma));
                kernel[i + radius] = kv;
                ksum += kv;
            }
            for (int i = 0; i < kernel.Length; i++) kernel[i] /= ksum;
            double[] smooth = new double[samples];
            for (int i = 0; i < samples; i++)
            {
                double sum = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int idx = Math.Max(0, Math.Min(samples - 1, i + k));
                    sum += profile[idx] * kernel[k + radius];
                }
                smooth[i] = sum;
            }

            // 中心差分导数（每像素）
            double[] deriv = new double[samples];
            for (int i = 1; i < samples - 1; i++)
                deriv[i] = (smooth[i + 1] - smooth[i - 1]) / (2 * step);

            // NMS：严格局部极大（用绝对值），并记录亚像素位置
            List<Edge> cand = new List<Edge>();
            int ampSpan = Math.Max(4, (int)Math.Round(6.0 * ssigma / step));
            for (int i = 1; i < samples - 1; i++)
            {
                double d = deriv[i];
                if (Math.Abs(d) < threshold) continue;
                if (Math.Abs(d) <= Math.Abs(deriv[i - 1]) || Math.Abs(d) < Math.Abs(deriv[i + 1])) continue;
                // 幅度需要两侧都能取到，否则标定不可靠
                if (i - ampSpan < 0 || i + ampSpan >= samples) continue;

                double dl = deriv[i - 1], dr = deriv[i + 1];
                double denom = dl - 2 * d + dr;
                double off = Math.Abs(denom) > 1e-12 ? 0.5 * (dl - dr) / denom : 0.0;
                if (off > 1) off = 1; else if (off < -1) off = -1;

                double t = positions[i] + off * step;

                // amplitude = 两侧灰度均值差（原版 的 edge amplitude 就是灰度差）。
                // 取样必须避开高斯过渡带：从 3σ 取到 6σ 的平台区，否则幅度被压小。
                int near = Math.Max(2, (int)Math.Round(3.0 * ssigma / step));
                int far = Math.Max(near + 1, (int)Math.Round(6.0 * ssigma / step));
                if (i - far < 0 || i + far >= samples)
                {
                    far = Math.Min(i, samples - 1 - i);
                    near = Math.Max(1, far / 2);
                }
                if (far < 2) continue;
                double left = 0, right = 0;
                int cnt = 0;
                for (int q = near; q <= far; q++) { left += smooth[i - q]; right += smooth[i + q]; cnt++; }
                left /= cnt; right /= cnt;

                Edge e = new Edge();
                e.Row = _row + t * st;
                e.Col = _column + t * ct;
                e.Position = t;
                e.Amplitude = right - left;
                e.Strength = Math.Abs(d);
                cand.Add(e);
            }

            // 最小间距抑制：同一个阶跃只保留最强的一条，避免亮带/暗带被拆成两条
            cand.Sort((a, b) => b.Strength.CompareTo(a.Strength));
            double minGap = Math.Max(0.7, ssigma);
            List<Edge> kept = new List<Edge>();
            foreach (Edge e in cand)
            {
                bool tooClose = false;
                foreach (Edge k in kept)
                    if (Math.Abs(k.Position - e.Position) < minGap) { tooClose = true; break; }
                if (!tooClose) kept.Add(e);
            }
            kept.Sort((a, b) => a.Position.CompareTo(b.Position));

            // Transition 解析：基础极性 + strongest 修饰
            string tr = (transition ?? "all").ToLowerInvariant().Trim();
            bool strongest = tr.EndsWith("_strongest");
            if (strongest) tr = tr.Substring(0, tr.Length - "_strongest".Length);

            List<Edge> filtered = new List<Edge>();
            foreach (Edge e in kept)
            {
                if (tr == "positive") { if (e.Amplitude > 0) filtered.Add(e); }
                else if (tr == "negative") { if (e.Amplitude < 0) filtered.Add(e); }
                else filtered.Add(e);
            }

            if (strongest)
            {
                Edge bestPos = null, bestNeg = null;
                foreach (Edge e in filtered)
                {
                    if (e.Amplitude > 0 && (bestPos == null || e.Amplitude > bestPos.Amplitude)) bestPos = e;
                    if (e.Amplitude < 0 && (bestNeg == null || e.Amplitude < bestNeg.Amplitude)) bestNeg = e;
                }
                filtered.Clear();
                if (tr == "positive") { if (bestPos != null) filtered.Add(bestPos); }
                else if (tr == "negative") { if (bestNeg != null) filtered.Add(bestNeg); }
                else
                {
                    if (bestPos != null) filtered.Add(bestPos);
                    if (bestNeg != null) filtered.Add(bestNeg);
                    filtered.Sort((a, b) => a.Position.CompareTo(b.Position));
                }
            }

            filtered.Sort((a, b) => a.Position.CompareTo(b.Position));
            edges = filtered;
            return edges;
        }

        /// <summary>
        /// 供 Metrology 等内部模块复用的像素级测量入口：
        /// 返回每个边缘的 [row, column, amplitude, position]。
        /// </summary>
        internal List<double[]> MeasureFromPixels(byte[] pixels, int w, int h,
            double sigma, double threshold, string transition, string select)
        {
            double[] px = new double[pixels != null ? pixels.Length : 0];
            for (int i = 0; i < px.Length; i++) px[i] = pixels[i];
            List<Edge> edges = Select(DetectEdges(px, w, h, sigma, threshold, transition), select);
            List<double[]> result = new List<double[]>(edges.Count);
            foreach (Edge e in edges)
                result.Add(new double[] { e.Row, e.Col, e.Amplitude, e.Position });
            return result;
        }

        private static List<Edge> Select(List<Edge> edges, string select)
        {
            if (select == null) return edges;
            string s = select.ToLowerInvariant();
            if (s == "first" && edges.Count > 0) return new List<Edge> { edges[0] };
            if (s == "last" && edges.Count > 0) return new List<Edge> { edges[edges.Count - 1] };
            return edges;
        }

        public void MeasurePairs(CvImage image, double sigma, double threshold, string transition,
            string select,
            out CvTuple rowEdgeFirst, out CvTuple columnEdgeFirst, out CvTuple amplitudeFirst,
            out CvTuple rowEdgeSecond, out CvTuple columnEdgeSecond, out CvTuple amplitudeSecond,
            out CvTuple intraDistance, out CvTuple interDistance)
        {
            // 原版 语义：边对 = (第一条边, 第二条边)，
            //   transition='positive' -> 第一条为上升沿、第二条为下降沿（亮条）
            //   transition='negative' -> 第一条为下降沿、第二条为上升沿（暗条）
            //   transition='all'      -> 按位置顺序两两配对
            string tr = (transition ?? "all").ToLowerInvariant().Trim();
            if (tr.EndsWith("_strongest")) tr = tr.Substring(0, tr.Length - "_strongest".Length);

            List<Edge> all = DetectEdges(image, sigma, threshold, "all");

            List<Edge> first = new List<Edge>(), second = new List<Edge>();
            if (tr == "positive" || tr == "negative")
            {
                double want = tr == "positive" ? 1 : -1;      // 第一条边的极性
                for (int i = 0; i < all.Count; i++)
                {
                    Edge a = all[i];
                    if (Math.Sign(a.Amplitude) != Math.Sign(want)) continue;
                    // 找紧随其后的反极性边
                    for (int j = i + 1; j < all.Count; j++)
                    {
                        if (Math.Sign(all[j].Amplitude) == Math.Sign(want)) continue;
                        Edge b = all[j];
                        first.Add(a); second.Add(b);
                        i = j;                                     // 从该边之后继续
                        break;
                    }
                }
            }
            else
            {
                for (int i = 0; i + 1 < all.Count; i += 2) { first.Add(all[i]); second.Add(all[i + 1]); }
            }

            // select: all / first / last（作用于边对）
            if (string.Equals(select, "first", StringComparison.OrdinalIgnoreCase) && first.Count > 1)
            {
                Edge a = first[0], b = second[0];
                first.Clear(); second.Clear(); first.Add(a); second.Add(b);
            }
            else if (string.Equals(select, "last", StringComparison.OrdinalIgnoreCase) && first.Count > 1)
            {
                Edge a = first[first.Count - 1], b = second[second.Count - 1];
                first.Clear(); second.Clear(); first.Add(a); second.Add(b);
            }

            var rf = new List<double>(); var cf = new List<double>(); var af = new List<double>();
            var rs = new List<double>(); var cs = new List<double>(); var @as = new List<double>();
            var intra = new List<double>(); var inter = new List<double>();
            for (int i = 0; i < first.Count; i++)
            {
                Edge a = first[i], b = second[i];
                rf.Add(a.Row); cf.Add(a.Col); af.Add(a.Amplitude);
                rs.Add(b.Row); cs.Add(b.Col); @as.Add(b.Amplitude);
                intra.Add(Math.Abs(b.Position - a.Position));
                if (i + 1 < first.Count)
                    inter.Add(Math.Abs(first[i + 1].Position - b.Position));
            }
            rowEdgeFirst = CvCompatUtil.ToTuple(rf);
            columnEdgeFirst = CvCompatUtil.ToTuple(cf);
            amplitudeFirst = CvCompatUtil.ToTuple(af);
            rowEdgeSecond = CvCompatUtil.ToTuple(rs);
            columnEdgeSecond = CvCompatUtil.ToTuple(cs);
            amplitudeSecond = CvCompatUtil.ToTuple(@as);
            intraDistance = CvCompatUtil.ToTuple(intra);
            interDistance = CvCompatUtil.ToTuple(inter);
        }

        public void MeasurePos(CvImage image, double sigma, double threshold, string transition,
            string select,
            out CvTuple rowEdge, out CvTuple columnEdge, out CvTuple amplitude, out CvTuple distance)
        {
            List<Edge> edges = Select(DetectEdges(image, sigma, threshold, transition), select);
            List<double> r = new List<double>(), c = new List<double>(), a = new List<double>(), d = new List<double>();
            for (int i = 0; i < edges.Count; i++)
            {
                r.Add(edges[i].Row);
                c.Add(edges[i].Col);
                a.Add(edges[i].Amplitude);
                if (i > 0) d.Add(Math.Abs(edges[i].Position - edges[i - 1].Position));
            }
            rowEdge = CvCompatUtil.ToTuple(r);
            columnEdge = CvCompatUtil.ToTuple(c);
            amplitude = CvCompatUtil.ToTuple(a);
            distance = CvCompatUtil.ToTuple(d);
        }

        #endregion

        public CvMeasure Clone()
        {
            CvMeasure copy = new CvMeasure();
            copy._row = _row; copy._column = _column; copy._phi = _phi;
            copy._length1 = _length1; copy._length2 = _length2;
            copy._arc = _arc; copy._centerRow = _centerRow; copy._centerCol = _centerCol;
            copy._radius = _radius; copy._angleStart = _angleStart;
            copy._angleExtent = _angleExtent; copy._annulusRadius = _annulusRadius;
            copy._width = _width; copy._height = _height; copy._interpolation = _interpolation;
            return copy;
        }

        public static CvMeasure Deserialize(Stream stream)
        {
            CvMeasure m = new CvMeasure();
            if (stream == null) return m;
            try
            {
                using (BinaryReader br = new BinaryReader(stream, Encoding.UTF8, true))
                {
                    m._row = br.ReadDouble(); m._column = br.ReadDouble(); m._phi = br.ReadDouble();
                    m._length1 = br.ReadDouble(); m._length2 = br.ReadDouble();
                    m._width = br.ReadInt32(); m._height = br.ReadInt32();
                }
            }
            catch { }
            return m;
        }

        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
            CvSer.AddFromSerialize(info, Serialize);
        }

        public void Serialize(Stream stream)
        {
            if (stream == null) return;
            using (BinaryWriter bw = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                bw.Write(_row); bw.Write(_column); bw.Write(_phi);
                bw.Write(_length1); bw.Write(_length2);
                bw.Write(_width); bw.Write(_height);
            }
        }
    }
}
