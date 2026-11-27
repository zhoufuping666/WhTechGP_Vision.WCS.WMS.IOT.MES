// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: normalized cross correlation (NCC) template matching.
// Rotated template variants are generated with Cv2.WarpAffine and searched with
// Cv2.MatchTemplate(CCoeffNormed) followed by overlap suppression.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using Point = OpenCvSharp.Point;
using Size = OpenCvSharp.Size;

using OpenCvSharp;

namespace OpenCvDotNet
{
    [Serializable]
    public class CvNCCModel : CvHandle, ISerializable
    {
        internal sealed class NccData
        {
            internal Mat Template;           // 8 bit gray template
            internal double AngleStart;
            internal double AngleExtent;
            internal double[] Angles;
            internal Mat[] Rotated;
            internal int Width, Height;
            internal bool RebuildOnDemand;

            internal NccData Clone()
            {
                NccData d = new NccData();
                if (Template != null) d.Template = Template.Clone();
                d.AngleStart = AngleStart; d.AngleExtent = AngleExtent;
                d.Width = Width; d.Height = Height;
                if (Angles != null) d.Angles = (double[])Angles.Clone();
                if (Rotated != null)
                {
                    d.Rotated = new Mat[Rotated.Length];
                    for (int i = 0; i < Rotated.Length; i++) d.Rotated[i] = Rotated[i].Clone();
                }
                return d;
            }
        }

        private NccData data;

        private void MarkInitialized()
        {
            if (this.Handle == IntPtr.Zero) this.Handle = CvCompatUtil.NewHandle();
        }

        private NccData Data
        {
            get
            {
                if (data != null)
                {
                    if (data.RebuildOnDemand)
                    {
                        data.RebuildOnDemand = false;
                        RebuildRotated();
                    }
                    return data;
                }
                data = new NccData();
                return data;
            }
        }

        #region Constructors

        public CvNCCModel() { }

        public CvNCCModel(IntPtr handle)
        {
            this.Handle = handle == IntPtr.Zero ? CvCompatUtil.NewHandle() : handle;
        }

        public CvNCCModel(CvHandle handle)
        {
            this.Handle = handle != null && handle.Handle != IntPtr.Zero ? handle.Handle : CvCompatUtil.NewHandle();
        }

        public CvNCCModel(string fileName)
        {
            if (!string.IsNullOrEmpty(fileName) && File.Exists(fileName))
            {
                try
                {
                    using (FileStream fs = new FileStream(fileName, FileMode.Open, FileAccess.Read))
                    {
                        CvNCCModel loaded = Deserialize(fs);
                        data = loaded.data;
                        this.Handle = loaded.Handle != IntPtr.Zero ? loaded.Handle : CvCompatUtil.NewHandle();
                        MarkInitialized();
                    }
                }
                catch { MarkInitialized(); }
            }
            else MarkInitialized();
        }

        public CvNCCModel(CvImage template, CvTuple numLevels, double angleStart, double angleExtent,
            CvTuple angleStep, string metric)
        {
            CreateNccModelInternal(template, angleStart, angleExtent);
        }

        public CvNCCModel(CvImage template, int numLevels, double angleStart, double angleExtent,
            double angleStep, string metric)
        {
            CreateNccModelInternal(template, angleStart, angleExtent);
        }

        public CvNCCModel(SerializationInfo info, StreamingContext context)
        {
            if (info != null)
            {
                try
                {
                    byte[] bytes = CvSer.GetAny(info, "ncc");
                    if (bytes != null)
                        using (MemoryStream ms = new MemoryStream(bytes)) data = ReadData(ms);
                }
                catch { }
            }
            MarkInitialized();
        }

        #endregion

        #region Creation

        public void CreateNccModel(CvImage template, CvTuple numLevels, double angleStart,
            double angleExtent, CvTuple angleStep, string metric)
        {
            CreateNccModelInternal(template, angleStart, angleExtent);
        }

        public void CreateNccModel(CvImage template, int numLevels, double angleStart,
            double angleExtent, double angleStep, string metric)
        {
            CreateNccModelInternal(template, angleStart, angleExtent);
        }

        private void CreateNccModelInternal(CvImage template, double angleStart, double angleExtent)
        {
            NccData d = new NccData();
            d.AngleStart = angleStart;
            d.AngleExtent = angleExtent;
            d.Template = CvCompatUtil.ToGray8(template);
            if (d.Template != null)
            {
                d.Width = d.Template.Cols;
                d.Height = d.Template.Rows;
            }
            data = d;
            RebuildRotated();
            MarkInitialized();
        }

        private void RebuildRotated()
        {
            NccData d = Data;
            if (d.Template == null || d.Width <= 0 || d.Height <= 0)
            {
                d.Angles = new double[] { 0 };
                d.Rotated = new Mat[0];
                return;
            }

            double extent = Math.Abs(d.AngleExtent);
            int count = extent > 1e-6 ? Math.Min(36, Math.Max(2, (int)Math.Ceiling(extent / (Math.PI / 18.0)))) : 1;
            d.Angles = new double[count];
            d.Rotated = new Mat[count];
            Point2f center = new Point2f((d.Width - 1) / 2.0f, (d.Height - 1) / 2.0f);
            for (int i = 0; i < count; i++)
            {
                double a = d.AngleStart + (count == 1 ? 0 : extent * i / (count - 1));
                d.Angles[i] = a;
                Mat rotated = new Mat();
                if (Math.Abs(a) < 1e-9)
                    d.Template.CopyTo(rotated);
                else
                {
                    // 模板按 -a 旋转，回填的角度才是 a。
                    // 原因：GetRotationMatrix2D 的 +a 是"图像内容"的旋转方向，而下游把角度喂给
                    // vector_angle_to_rigid / hom_mat2d_rotate（矩阵 [[cos,sin],[-sin,cos]]）时，
                    // 需要的是它的逆。之前直接用 +a 旋转模板并回报 +a，等于把两套约定混用：
                    // 实测同一张 +10° 素材，find_ncc_model 报 +11.6°，find_shape_model 报 -10°，
                    // 拿 NCC 的角去跟随 ROI 会转到反方向（20° 偏差）。
                    using (Mat M = Cv2.GetRotationMatrix2D(center, CvCompatUtil.Rad2Deg(-a), 1.0))
                        Cv2.WarpAffine(d.Template, rotated, M, new Size(d.Width, d.Height));
                }
                d.Rotated[i] = rotated;
            }
        }

        #endregion

        #region Finding

        private sealed class Match
        {
            internal double Row, Col, Angle, Score;
            internal double X, Y;
        }

        public void FindNccModel(CvImage image, double angleStart, double angleExtent,
            double minScore, int numMatches, double maxOverlap, string subPixel,
            CvTuple numLevels, out CvTuple row, out CvTuple column, out CvTuple angle, out CvTuple score)
        {
            FindNccModel(image, angleStart, angleExtent, minScore, numMatches, maxOverlap,
                subPixel, CvCompatUtil.ToInt(numLevels), out row, out column, out angle, out score);
        }

        public void FindNccModel(CvImage image, double angleStart, double angleExtent,
            double minScore, int numMatches, double maxOverlap, string subPixel,
            int numLevels, out CvTuple row, out CvTuple column, out CvTuple angle, out CvTuple score)
        {
            List<Match> matches = new List<Match>();
            NccData d = Data;
            if (d.Rotated != null && d.Rotated.Length > 0 && image != null)
            {
                Mat search = CvCompatUtil.ToGray8(image);
                if (search != null)
                {
                    try
                    {
                        for (int i = 0; i < d.Rotated.Length; i++)
                        {
                            Mat templ = d.Rotated[i];
                            if (templ == null || templ.Width > search.Width || templ.Height > search.Height) continue;
                            using (Mat result = new Mat())
                            {
                                double minVal, maxVal;
                                Point minLoc, maxLoc;
                                Cv2.MatchTemplate(search, templ, result, TemplateMatchModes.CCoeffNormed);
                                Cv2.MinMaxLoc(result, out minVal, out maxVal, out minLoc, out maxLoc);
                                if (maxVal < minScore) continue;
                                Match m = new Match
                                {
                                    X = maxLoc.X + templ.Width / 2.0,
                                    Y = maxLoc.Y + templ.Height / 2.0,
                                    Score = maxVal,
                                    Angle = d.Angles != null && i < d.Angles.Length ? d.Angles[i] : 0
                                };
                                m.Row = m.Y; m.Col = m.X;
                                matches.Add(m);
                            }
                        }
                    }
                    finally { search.Dispose(); }
                }
            }

            matches.Sort((x, y) => y.Score.CompareTo(x.Score));
            List<Match> selected = new List<Match>();
            double radius = Math.Max(4.0, Math.Max(d.Width, d.Height) * Math.Max(0.1, maxOverlap) / 2.0);
            foreach (Match m in matches)
            {
                bool overlaps = false;
                foreach (Match s in selected)
                {
                    double dx = s.X - m.X, dy = s.Y - m.Y;
                    if (dx * dx + dy * dy < radius * radius) { overlaps = true; break; }
                }
                if (overlaps) continue;
                selected.Add(m);
                if (numMatches > 0 && selected.Count >= numMatches) break;
            }

            double[] r = new double[selected.Count], c = new double[selected.Count],
                a = new double[selected.Count], v = new double[selected.Count];
            for (int i = 0; i < selected.Count; i++)
            {
                r[i] = selected[i].Row; c[i] = selected[i].Col;
                a[i] = selected[i].Angle; v[i] = selected[i].Score;
            }
            row = CvCompatUtil.ToTuple(r);
            column = CvCompatUtil.ToTuple(c);
            angle = CvCompatUtil.ToTuple(a);
            score = CvCompatUtil.ToTuple(v);
        }

        #endregion

        #region Serialization

        public CvNCCModel Clone()
        {
            CvNCCModel copy = new CvNCCModel();
            if (data != null) copy.data = data.Clone();
            copy.Handle = CvCompatUtil.NewHandle();
            return copy;
        }

        public static CvNCCModel Deserialize(Stream stream)
        {
            CvNCCModel model = new CvNCCModel();
            if (stream == null) return model;
            try { model.data = ReadData(stream); }
            catch { }
            if (model.Handle == IntPtr.Zero) model.Handle = CvCompatUtil.NewHandle();
            return model;
        }

        private static NccData ReadData(Stream stream)
        {
            NccData d = new NccData();
            using (BinaryReader br = new BinaryReader(stream, Encoding.UTF8, true))
            {
                d.AngleStart = br.ReadDouble();
                d.AngleExtent = br.ReadDouble();
                d.Width = br.ReadInt32();
                d.Height = br.ReadInt32();
                int n = br.ReadInt32();
                if (n < 0) n = 0;
                byte[] pixels = br.ReadBytes(n);
                if (pixels.Length == d.Width * d.Height && d.Width > 0 && d.Height > 0)
                {
                    d.Template = new Mat(d.Height, d.Width, MatType.CV_8UC1);
                    Marshal.Copy(pixels, 0, d.Template.Data, pixels.Length);
                }
            }
            d.RebuildOnDemand = true;
            return d;
        }

        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
            CvSer.AddFromSerialize(info, Serialize);
        }

        public void Serialize(Stream stream)
        {
            if (stream == null) return;
            NccData d = Data;
            using (BinaryWriter bw = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                bw.Write(d.AngleStart);
                bw.Write(d.AngleExtent);
                bw.Write(d.Width);
                bw.Write(d.Height);
                byte[] pixels = new byte[0];
                if (d.Template != null && d.Width > 0 && d.Height > 0)
                {
                    pixels = new byte[d.Width * d.Height];
                    Marshal.Copy(d.Template.Data, pixels, 0, pixels.Length);
                }
                bw.Write(pixels.Length);
                bw.Write(pixels);
            }
        }

        #endregion
    }
}
