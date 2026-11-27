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
    [Serializable]
    public class CvXLDCont : CvXLD
    {
        public CvXLDCont() { _objClass = "xld_cont"; }
        public CvXLDCont(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
        {
            _objClass = "xld_cont";
            byte[] payload = CvSer.Get(info);
            if (payload != null && payload.Length > 0) CvSer.ReadPayload(payload, this);
        }
        public CvXLDCont(System.IntPtr key) { _objClass = "xld_cont"; this.Key = key; }
        public CvXLDCont(System.IntPtr key, System.Boolean copy) { _objClass = "xld_cont"; this.Key = key; }
        public CvXLDCont(OpenCvDotNet.CvObject obj)
        {
            _objClass = "xld_cont";
            CopyFrom(obj);
            _objClass = "xld_cont";
        }
        public CvXLDCont(OpenCvDotNet.CvRegion regions, System.String mode)
        {
            _objClass = "xld_cont";
            if (regions == null) return;
            CvXLDCont contour = regions.GenContourRegionXld(mode);
            foreach (List<Point2d> line in contour._contours) AddContour(line);
        }
        public CvXLDCont(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple col)
        {
            _objClass = "xld_cont";
            GenContourPolygonXld(row, col);
        }

        public OpenCvDotNet.CvXLDCont this[OpenCvDotNet.CvTuple index]
        {
            get
            {
                int i = IndexFromTuple(index);
                CvXLDCont result = new CvXLDCont();
                if (_items.Count > 0)
                {
                    if (i < 1 || i > _items.Count) return result;
                    result.CopyFrom(_items[i - 1]);
                    return result;
                }
                if (i >= 1 && i <= _contours.Count)
                {
                    result.AddContour(_contours[i - 1]);
                    return result;
                }
                return result;
            }
            set { /* index assignment is not supported (safe no-op) */ }
        }

        internal void AddContour(IEnumerable<Point2d> points)
        {
            if (points == null) return;
            List<Point2d> copy = new List<Point2d>(points);
            if (copy.Count > 0) _contours.Add(copy);
        }

        internal List<Point2d> AllPoints()
        {
            List<Point2d> result = new List<Point2d>();
            foreach (List<Point2d> contour in _contours) result.AddRange(contour);
            return result;
        }

        public OpenCvDotNet.CvXLDCont AffineTransContourXld(OpenCvDotNet.CvHomMat2D homMat2D)
        {
            CvXLDCont result = new CvXLDCont();
            double[] h = CvRegion.HomMatrix(homMat2D);
            if (h == null || h.Length < 6)
            {
                result.CopyFrom(this);
                return result;
            }
            foreach (List<Point2d> contour in _contours)
            {
                List<Point2d> transformed = new List<Point2d>(contour.Count);
                foreach (Point2d p in contour)
                {
                    transformed.Add(new Point2d(
                        h[0] * p.X + h[1] * p.Y + h[2],
                        h[3] * p.X + h[4] * p.Y + h[5]));
                }
                result.AddContour(transformed);
            }
            return result;
        }

        public OpenCvDotNet.CvXLDCont ConcatObj(OpenCvDotNet.CvXLDCont objects2)
        {
            CvXLDCont result = new CvXLDCont();
            result.CopyFrom(this);
            if (objects2 != null)
                foreach (List<Point2d> contour in objects2._contours)
                    result.AddContour(contour);
            return result;
        }

        public OpenCvDotNet.CvShapeModel CreateScaledShapeModelXld(OpenCvDotNet.CvTuple numLevels, System.Double angleStart, System.Double angleExtent, OpenCvDotNet.CvTuple angleStep, System.Double scaleMin, System.Double scaleMax, OpenCvDotNet.CvTuple scaleStep, OpenCvDotNet.CvTuple optimization, System.String metric, System.Int32 minContrast)
        {
            return new CvShapeModel(this, numLevels, angleStart, angleExtent, angleStep,
                                   scaleMin, scaleMax, scaleStep, optimization, metric, minContrast);
        }

        public OpenCvDotNet.CvShapeModel CreateScaledShapeModelXld(System.Int32 numLevels, System.Double angleStart, System.Double angleExtent, System.Double angleStep, System.Double scaleMin, System.Double scaleMax, System.Double scaleStep, System.String optimization, System.String metric, System.Int32 minContrast)
        {
            return new CvShapeModel(this, numLevels, angleStart, angleExtent, angleStep,
                                   scaleMin, scaleMax, scaleStep, optimization, metric, minContrast);
        }

        public void DistanceCc(OpenCvDotNet.CvXLDCont contour2, System.String mode, out OpenCvDotNet.CvTuple distanceMin, out OpenCvDotNet.CvTuple distanceMax)
        {
            double mn, mx;
            DistanceCc(contour2, mode, out mn, out mx);
            distanceMin = TupleOf(mn);
            distanceMax = TupleOf(mx);
        }

        public void DistanceCc(OpenCvDotNet.CvXLDCont contour2, System.String mode, out System.Double distanceMin, out System.Double distanceMax)
        {
            distanceMin = 0; distanceMax = 0;
            if (contour2 == null) return;
            List<Point2d> a = AllPoints();
            List<Point2d> b = contour2.AllPoints();
            if (a.Count == 0 || b.Count == 0) return;
            double min = double.MaxValue, max = 0;
            foreach (Point2d pa in a)
            {
                double best = double.MaxValue;
                foreach (Point2d pb in b)
                {
                    double dx = pa.X - pb.X, dy = pa.Y - pb.Y;
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < best) best = d;
                }
                if (best < min) min = best;
                if (best > max) max = best;
            }
            distanceMin = min; distanceMax = max;
        }

        public void FitCircleContourXld(System.String algorithm, System.Int32 maxNumPoints, System.Double maxClosureDist, System.Int32 clippingEndPoints, System.Int32 iterations, System.Double clippingFactor, out OpenCvDotNet.CvTuple row, out OpenCvDotNet.CvTuple column, out OpenCvDotNet.CvTuple radius, out OpenCvDotNet.CvTuple startPhi, out OpenCvDotNet.CvTuple endPhi, out OpenCvDotNet.CvTuple pointOrder)
        {
            double r, c, rad, sp, ep; string order;
            FitCircleContourXld(algorithm, maxNumPoints, maxClosureDist, clippingEndPoints, iterations, clippingFactor,
                out r, out c, out rad, out sp, out ep, out order);
            row = TupleOf(r); column = TupleOf(c); radius = TupleOf(rad);
            startPhi = TupleOf(sp); endPhi = TupleOf(ep); pointOrder = TupleOf(order);
        }

        public void FitCircleContourXld(System.String algorithm, System.Int32 maxNumPoints, System.Double maxClosureDist, System.Int32 clippingEndPoints, System.Int32 iterations, System.Double clippingFactor, out System.Double row, out System.Double column, out System.Double radius, out System.Double startPhi, out System.Double endPhi, out System.String pointOrder)
        {
            // 委托静态实现（逐轮廓拟合 + tukey/huber 鲁棒核），保证与 CvOperatorSet 版本同一套语义。
            row = 0; column = 0; radius = 0; startPhi = 0; endPhi = 0; pointOrder = "positive";
            CvOperatorSet.FitCircleContourXld(this, algorithm, maxNumPoints, maxClosureDist, clippingEndPoints, iterations, clippingFactor,
                out OpenCvDotNet.CvTuple r, out OpenCvDotNet.CvTuple c, out OpenCvDotNet.CvTuple rad,
                out OpenCvDotNet.CvTuple sp, out OpenCvDotNet.CvTuple ep, out OpenCvDotNet.CvTuple order);
            double[] vr = CvObject.Values(r), vc = CvObject.Values(c), vd = CvObject.Values(rad);
            if (vd == null || vd.Length == 0) return;
            row = vr[0]; column = vc[0]; radius = vd[0];
            startPhi = CvObject.Values(sp)[0]; endPhi = CvObject.Values(ep)[0];
            string[] os = order != null ? order.SArr : null;
            if (os != null && os.Length > 0) pointOrder = os[0];
        }

        private static double[] Solve3(double[,] a, double[] b)
        {
            double[,] m = (double[,])a.Clone();
            double[] rhs = (double[])b.Clone();
            for (int col = 0; col < 3; col++)
            {
                int pivot = col;
                for (int r = col + 1; r < 3; r++)
                    if (Math.Abs(m[r, col]) > Math.Abs(m[pivot, col])) pivot = r;
                if (Math.Abs(m[pivot, col]) < 1e-9) return null;
                if (pivot != col)
                {
                    for (int c = 0; c < 3; c++)
                    {
                        double tmp = m[col, c]; m[col, c] = m[pivot, c]; m[pivot, c] = tmp;
                    }
                    double tr = rhs[col]; rhs[col] = rhs[pivot]; rhs[pivot] = tr;
                }
                for (int r = col + 1; r < 3; r++)
                {
                    double factor = m[r, col] / m[col, col];
                    for (int c = col; c < 3; c++) m[r, c] -= factor * m[col, c];
                    rhs[r] -= factor * rhs[col];
                }
            }
            double[] x = new double[3];
            for (int r = 2; r >= 0; r--)
            {
                double sum = 0;
                for (int c = r + 1; c < 3; c++) sum += m[r, c] * x[c];
                x[r] = (rhs[r] - sum) / m[r, r];
            }
            return x;
        }

        public void FitLineContourXld(System.String algorithm, System.Int32 maxNumPoints, System.Int32 clippingEndPoints, System.Int32 iterations, System.Double clippingFactor, out OpenCvDotNet.CvTuple rowBegin, out OpenCvDotNet.CvTuple colBegin, out OpenCvDotNet.CvTuple rowEnd, out OpenCvDotNet.CvTuple colEnd, out OpenCvDotNet.CvTuple nr, out OpenCvDotNet.CvTuple nc, out OpenCvDotNet.CvTuple dist)
        {
            double rb, cb, re, ce, nrValue, ncValue, d;
            FitLineContourXld(algorithm, maxNumPoints, clippingEndPoints, iterations, clippingFactor,
                out rb, out cb, out re, out ce, out nrValue, out ncValue, out d);
            rowBegin = TupleOf(rb); colBegin = TupleOf(cb);
            rowEnd = TupleOf(re); colEnd = TupleOf(ce);
            nr = TupleOf(nrValue); nc = TupleOf(ncValue); dist = TupleOf(d);
        }

        public void FitLineContourXld(System.String algorithm, System.Int32 maxNumPoints, System.Int32 clippingEndPoints, System.Int32 iterations, System.Double clippingFactor, out System.Double rowBegin, out System.Double colBegin, out System.Double rowEnd, out System.Double colEnd, out System.Double nr, out System.Double nc, out System.Double dist)
        {
            // 委托静态实现（逐轮廓拟合 + tukey/huber 鲁棒核），生产里 lineXLD.FitLineContourXld("tukey",...) 从此真正生效。
            rowBegin = 0; colBegin = 0; rowEnd = 0; colEnd = 0; nr = 0; nc = 0; dist = 0;
            CvOperatorSet.FitLineContourXld(this, algorithm, maxNumPoints, clippingEndPoints, iterations, clippingFactor,
                out OpenCvDotNet.CvTuple rb, out OpenCvDotNet.CvTuple cb, out OpenCvDotNet.CvTuple re,
                out OpenCvDotNet.CvTuple ce, out OpenCvDotNet.CvTuple nrv, out OpenCvDotNet.CvTuple ncv, out OpenCvDotNet.CvTuple dv);
            double[] v1 = CvObject.Values(rb), v2 = CvObject.Values(cb), v3 = CvObject.Values(re);
            double[] v4 = CvObject.Values(ce), v5 = CvObject.Values(nrv), v6 = CvObject.Values(ncv), v7 = CvObject.Values(dv);
            if (v7 == null || v7.Length == 0) return;
            rowBegin = v1[0]; colBegin = v2[0]; rowEnd = v3[0]; colEnd = v4[0];
            nr = v5[0]; nc = v6[0]; dist = v7[0];
        }

        public void GenCircleContourXld(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple radius, OpenCvDotNet.CvTuple startPhi, OpenCvDotNet.CvTuple endPhi, OpenCvDotNet.CvTuple pointOrder, System.Double resolution)
        {
            GenCircleContourXld(FirstValue(row), FirstValue(column), FirstValue(radius), FirstValue(startPhi), FirstValue(endPhi),
                ToStringOfTuple(pointOrder, "positive"), resolution);
        }

        public void GenCircleContourXld(System.Double row, System.Double column, System.Double radius, System.Double startPhi, System.Double endPhi, System.String pointOrder, System.Double resolution)
        {
            if (radius <= 0) return;
            bool positive = (pointOrder ?? "positive").ToLowerInvariant().Contains("positive");
            double sweep = endPhi - startPhi;
            if (positive && sweep <= 0) sweep += 2 * Math.PI;
            if (!positive && sweep >= 0) sweep -= 2 * Math.PI;
            double steps = Math.Max(8, Math.Abs(sweep) * radius / Math.Max(0.1, resolution));
            int count = (int)steps;
            List<Point2d> points = new List<Point2d>(count + 1);
            for (int i = 0; i <= count; i++)
            {
                double phi = startPhi + sweep * i / count;
                points.Add(new Point2d(column + Math.Cos(phi) * radius, row + Math.Sin(phi) * radius));
            }
            AddContour(points);
        }

        public void GenContourPolygonXld(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple col)
        {
            double[] rows = Values(row);
            double[] cols = Values(col);
            int n = Math.Min(rows.Length, cols.Length);
            List<Point2d> points = new List<Point2d>(n);
            for (int i = 0; i < n; i++) points.Add(new Point2d(cols[i], rows[i]));
            AddContour(points);
        }

        public void GenCrossContourXld(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple col, OpenCvDotNet.CvTuple size, System.Double angle)
        {
            GenCrossContourXld(FirstValue(row), FirstValue(col), FirstValue(size), angle);
        }

        public void GenCrossContourXld(System.Double row, System.Double col, System.Double size, System.Double angle)
        {
            double half = Math.Max(0.01, size) / 2.0;
            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            List<Point2d> first = new List<Point2d>();
            first.Add(new Point2d(col - cos * half, row - sin * half));
            first.Add(new Point2d(col + cos * half, row + sin * half));
            List<Point2d> second = new List<Point2d>();
            second.Add(new Point2d(col + sin * half, row - cos * half));
            second.Add(new Point2d(col - sin * half, row + cos * half));
            AddContour(first);
            AddContour(second);
        }

        public void GenEllipseContourXld(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple radius1, OpenCvDotNet.CvTuple radius2, OpenCvDotNet.CvTuple startPhi, OpenCvDotNet.CvTuple endPhi, OpenCvDotNet.CvTuple pointOrder, System.Double resolution)
        {
            GenEllipseContourXld(FirstValue(row), FirstValue(column), FirstValue(phi), FirstValue(radius1), FirstValue(radius2),
                FirstValue(startPhi), FirstValue(endPhi), ToStringOfTuple(pointOrder, "positive"), resolution);
        }

        public void GenEllipseContourXld(System.Double row, System.Double column, System.Double phi, System.Double radius1, System.Double radius2, System.Double startPhi, System.Double endPhi, System.String pointOrder, System.Double resolution)
        {
            if (radius1 <= 0 || radius2 <= 0) return;
            bool positive = (pointOrder ?? "positive").ToLowerInvariant().Contains("positive");
            double sweep = endPhi - startPhi;
            if (positive && sweep <= 0) sweep += 2 * Math.PI;
            if (!positive && sweep >= 0) sweep -= 2 * Math.PI;
            int count = Math.Max(16, (int)(Math.Abs(sweep) * Math.Max(radius1, radius2) / Math.Max(0.1, resolution)));
            double cosPhi = Math.Cos(phi), sinPhi = Math.Sin(phi);
            List<Point2d> points = new List<Point2d>(count + 1);
            for (int i = 0; i <= count; i++)
            {
                double t = startPhi + sweep * i / count;
                double u = Math.Cos(t) * radius1, v = Math.Sin(t) * radius2;
                double x = u * cosPhi - v * sinPhi;
                double y = u * sinPhi + v * cosPhi;
                points.Add(new Point2d(column + x, row + y));
            }
            AddContour(points);
        }

        public void GenRectangle2ContourXld(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple length1, OpenCvDotNet.CvTuple length2)
        {
            GenRectangle2ContourXld(FirstValue(row), FirstValue(column), FirstValue(phi), FirstValue(length1), FirstValue(length2));
        }

        public void GenRectangle2ContourXld(System.Double row, System.Double column, System.Double phi, System.Double length1, System.Double length2)
        {
            double cos = Math.Cos(phi), sin = Math.Sin(phi);
            double[][] corners = new double[][]
            {
                new double[] { length1, length2 }, new double[] { length1, -length2 },
                new double[] { -length1, -length2 }, new double[] { -length1, length2 },
                new double[] { length1, length2 }
            };
            List<Point2d> points = new List<Point2d>();
            foreach (double[] corner in corners)
            {
                double x = corner[0] * cos - corner[1] * sin;
                double y = corner[0] * sin + corner[1] * cos;
                points.Add(new Point2d(column + x, row + y));
            }
            AddContour(points);
        }

        public OpenCvDotNet.CvRegion GenRegionContourXld(System.String mode)
        {
            CvRegion region = new CvRegion();
            List<Point2d> all = AllPoints();
            if (all.Count == 0) return region;
            // 原版 语义：'margin' 只取轮廓线本身（细带），'fill'/'center' 填充轮廓内部。
            // 此前 mode 被忽略、一律 FillPoly，生产传 "margin" 时区域比预期大出一圈内部。
            string gm = (mode ?? "fill").ToLowerInvariant().Trim('\'');
            bool fill = gm.Contains("fill") || gm.Contains("center");
            double minX = double.MaxValue, maxX = double.MinValue;
            double minY = double.MaxValue, maxY = double.MinValue;
            foreach (Point2d p in all)
            {
                if (p.X < minX) minX = p.X; if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y; if (p.Y > maxY) maxY = p.Y;
            }
            int w = (int)Math.Ceiling(maxX) - (int)Math.Floor(minX) + 2;
            int h = (int)Math.Ceiling(maxY) - (int)Math.Floor(minY) + 2;
            if (w <= 0 || h <= 0) return region;
            Mat mask = new Mat(h, w, MatType.CV_8UC1);
            mask.SetTo(new Scalar(0));
            foreach (List<Point2d> contour in _contours)
            {
                if (contour.Count < (fill ? 3 : 2)) continue;
                Point[] poly = new Point[contour.Count];
                for (int i = 0; i < contour.Count; i++)
                    poly[i] = new Point((int)Math.Round(contour[i].X - minX), (int)Math.Round(contour[i].Y - minY));
                if (fill)
                    Cv2.FillPoly(mask, new Point[][] { poly }, new Scalar(255));
                else
                    Cv2.Polylines(mask, new Point[][] { poly }, true, new Scalar(255), 1);
            }
            region.SetSingleMat(mask);
            region._pixelSize = 1;
            return region;
        }

        private static string ToStringOfTuple(CvTuple tuple, string fallback)
        {
            if (tuple == null) return fallback;
            string text = tuple.ToString();
            if (text.Length >= 2 && text[0] == '\'' && text[text.Length - 1] == '\'')
                text = text.Substring(1, text.Length - 2);
            return string.IsNullOrEmpty(text) ? fallback : text;
        }
    }
}
