// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: geometric helper operators (distances, angles, intersections).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class CvMisc
    {
        public CvMisc() { }

        private static double Norm(double ar, double ac, double br, double bc)
        {
            return Math.Sqrt((ar - br) * (ar - br) + (ac - bc) * (ac - bc));
        }

        public static CvTuple AngleLl(CvTuple rowA1, CvTuple columnA1, CvTuple rowA2, CvTuple columnA2,
            CvTuple rowB1, CvTuple columnB1, CvTuple rowB2, CvTuple columnB2)
        {
            double[] a1 = CvCompatUtil.ToDoubles(rowA1), a2 = CvCompatUtil.ToDoubles(columnA1);
            double[] a3 = CvCompatUtil.ToDoubles(rowA2), a4 = CvCompatUtil.ToDoubles(columnA2);
            double[] b1 = CvCompatUtil.ToDoubles(rowB1), b2 = CvCompatUtil.ToDoubles(columnB1);
            double[] b3 = CvCompatUtil.ToDoubles(rowB2), b4 = CvCompatUtil.ToDoubles(columnB2);
            int n = Math.Min(Math.Min(Math.Min(Math.Min(Math.Min(Math.Min(a1.Length, a2.Length), a3.Length), a4.Length), b1.Length), b2.Length), Math.Min(b3.Length, b4.Length));
            double[] r = new double[n];
            for (int i = 0; i < n; i++)
                r[i] = AngleLl(a1[i], a2[i], a3[i], a4[i], b1[i], b2[i], b3[i], b4[i]);
            return CvCompatUtil.ToTuple(r);
        }

        public static double AngleLl(double rowA1, double columnA1, double rowA2, double columnA2,
            double rowB1, double columnB1, double rowB2, double columnB2)
        {
            double ax = columnA2 - columnA1, ay = rowA2 - rowA1;
            double bx = columnB2 - columnB1, by = rowB2 - rowB1;
            double na = Math.Sqrt(ax * ax + ay * ay), nb = Math.Sqrt(bx * bx + by * by);
            if (na < 1e-12 || nb < 1e-12) return 0;
            double cos = (ax * bx + ay * by) / (na * nb);
            cos = Math.Max(-1.0, Math.Min(1.0, cos));
            double angle = Math.Acos(cos);
            // 原版 returns the angle from line A to line B in [0, PI].
            double cross = ax * by - ay * bx;
            if (cross < 0) angle = 2 * Math.PI - angle;
            if (angle > Math.PI) angle = 2 * Math.PI - angle;
            return angle;
        }

        public static CvTuple AngleLx(CvTuple row1, CvTuple column1, CvTuple row2, CvTuple column2)
        {
            double[] r1 = CvCompatUtil.ToDoubles(row1), c1 = CvCompatUtil.ToDoubles(column1);
            double[] r2 = CvCompatUtil.ToDoubles(row2), c2 = CvCompatUtil.ToDoubles(column2);
            int n = Math.Min(Math.Min(r1.Length, c1.Length), Math.Min(r2.Length, c2.Length));
            double[] r = new double[n];
            for (int i = 0; i < n; i++) r[i] = AngleLx(r1[i], c1[i], r2[i], c2[i]);
            return CvCompatUtil.ToTuple(r);
        }

        public static double AngleLx(double row1, double column1, double row2, double column2)
        {
            // Angle of the line relative to the positive column (x) axis, in radians.
            return Math.Atan2(row2 - row1, column2 - column1);
        }

        public static CvTuple DistancePl(CvTuple row, CvTuple column, CvTuple row1, CvTuple column1,
            CvTuple row2, CvTuple column2)
        {
            double[] rr = CvCompatUtil.ToDoubles(row), cc = CvCompatUtil.ToDoubles(column);
            double[] r1 = CvCompatUtil.ToDoubles(row1), c1 = CvCompatUtil.ToDoubles(column1);
            double[] r2 = CvCompatUtil.ToDoubles(row2), c2 = CvCompatUtil.ToDoubles(column2);
            int n = Math.Min(Math.Min(Math.Min(Math.Min(rr.Length, cc.Length), r1.Length), c1.Length), Math.Min(r2.Length, c2.Length));
            double[] res = new double[n];
            for (int i = 0; i < n; i++) res[i] = DistancePl(rr[i], cc[i], r1[i], c1[i], r2[i], c2[i]);
            return CvCompatUtil.ToTuple(res);
        }

        public static double DistancePl(double row, double column, double row1, double column1,
            double row2, double column2)
        {
            double dr = row2 - row1, dc = column2 - column1;
            double den = Math.Sqrt(dr * dr + dc * dc);
            if (den < 1e-12) return Norm(row, column, row1, column1);
            return Math.Abs(dc * (row - row1) - dr * (column - column1)) / den;
        }

        public static CvTuple DistancePp(CvTuple row1, CvTuple column1, CvTuple row2, CvTuple column2)
        {
            double[] r1 = CvCompatUtil.ToDoubles(row1), c1 = CvCompatUtil.ToDoubles(column1);
            double[] r2 = CvCompatUtil.ToDoubles(row2), c2 = CvCompatUtil.ToDoubles(column2);
            int n = Math.Min(Math.Min(r1.Length, c1.Length), Math.Min(r2.Length, c2.Length));
            double[] res = new double[n];
            for (int i = 0; i < n; i++) res[i] = DistancePp(r1[i], c1[i], r2[i], c2[i]);
            return CvCompatUtil.ToTuple(res);
        }

        public static double DistancePp(double row1, double column1, double row2, double column2)
        {
            return Norm(row1, column1, row2, column2);
        }

        public static void DistanceSl(CvTuple rowA1, CvTuple columnA1, CvTuple rowA2, CvTuple columnA2,
            CvTuple rowB1, CvTuple columnB1, CvTuple rowB2, CvTuple columnB2,
            out CvTuple distanceMin, out CvTuple distanceMax)
        {
            double min, max;
            DistanceSl(CvCompatUtil.ToDouble(rowA1), CvCompatUtil.ToDouble(columnA1),
                CvCompatUtil.ToDouble(rowA2), CvCompatUtil.ToDouble(columnA2),
                CvCompatUtil.ToDouble(rowB1), CvCompatUtil.ToDouble(columnB1),
                CvCompatUtil.ToDouble(rowB2), CvCompatUtil.ToDouble(columnB2), out min, out max);
            distanceMin = new CvTuple(min);
            distanceMax = new CvTuple(max);
        }

        public static void DistanceSl(double rowA1, double columnA1, double rowA2, double columnA2,
            double rowB1, double columnB1, double rowB2, double columnB2,
            out double distanceMin, out double distanceMax)
        {
            double[] d =
            {
                DistancePl(rowA1, columnA1, rowB1, columnB1, rowB2, columnB2),
                DistancePl(rowA2, columnA2, rowB1, columnB1, rowB2, columnB2),
                DistancePl(rowB1, columnB1, rowA1, columnA1, rowA2, columnA2),
                DistancePl(rowB2, columnB2, rowA1, columnA1, rowA2, columnA2)
            };
            distanceMin = double.MaxValue;
            distanceMax = double.MinValue;
            foreach (double v in d)
            {
                if (v < distanceMin) distanceMin = v;
                if (v > distanceMax) distanceMax = v;
            }
        }

        public static void IntersectionLl(CvTuple rowA1, CvTuple columnA1, CvTuple rowA2, CvTuple columnA2,
            CvTuple rowB1, CvTuple columnB1, CvTuple rowB2, CvTuple columnB2,
            out CvTuple row, out CvTuple column, out CvTuple isParallel)
        {
            double r, c; int parallel;
            IntersectionLl(CvCompatUtil.ToDouble(rowA1), CvCompatUtil.ToDouble(columnA1),
                CvCompatUtil.ToDouble(rowA2), CvCompatUtil.ToDouble(columnA2),
                CvCompatUtil.ToDouble(rowB1), CvCompatUtil.ToDouble(columnB1),
                CvCompatUtil.ToDouble(rowB2), CvCompatUtil.ToDouble(columnB2), out r, out c, out parallel);
            row = new CvTuple(r);
            column = new CvTuple(c);
            isParallel = new CvTuple(parallel);
        }

        public static void IntersectionLl(double rowA1, double columnA1, double rowA2, double columnA2,
            double rowB1, double columnB1, double rowB2, double columnB2,
            out double row, out double column, out int isParallel)
        {
            double a1r = rowA2 - rowA1, a1c = columnA2 - columnA1;
            double a2r = rowB2 - rowB1, a2c = columnB2 - columnB1;
            double det = a1r * a2c - a1c * a2r;
            if (Math.Abs(det) < 1e-12)
            {
                isParallel = 1;
                row = (rowA1 + rowA2 + rowB1 + rowB2) / 4.0;
                column = (columnA1 + columnA2 + columnB1 + columnB2) / 4.0;
                return;
            }
            isParallel = 0;
            // 在 (row, column) 坐标系解 A1 + s*a1 = B1 + u*a2：
            //   s*a1r - u*a2r = dRow ;  s*a1c - u*a2c = dCol
            double dRow = rowB1 - rowA1, dCol = columnB1 - columnA1;
            double s = (dRow * a2c - dCol * a2r) / det;
            row = rowA1 + s * a1r;
            column = columnA1 + s * a1c;
        }

        public static void ProjectionPl(CvTuple row, CvTuple column, CvTuple row1, CvTuple column1,
            CvTuple row2, CvTuple column2, out CvTuple rowProj, out CvTuple colProj)
        {
            double[] rr = CvCompatUtil.ToDoubles(row), cc = CvCompatUtil.ToDoubles(column);
            double[] r1 = CvCompatUtil.ToDoubles(row1), c1 = CvCompatUtil.ToDoubles(column1);
            double[] r2 = CvCompatUtil.ToDoubles(row2), c2 = CvCompatUtil.ToDoubles(column2);
            int n = Math.Min(Math.Min(Math.Min(Math.Min(rr.Length, cc.Length), r1.Length), c1.Length), Math.Min(r2.Length, c2.Length));
            double[] rowOut = new double[n], colOut = new double[n];
            for (int i = 0; i < n; i++)
            {
                double rp, cp;
                ProjectionPl(rr[i], cc[i], r1[i], c1[i], r2[i], c2[i], out rp, out cp);
                rowOut[i] = rp; colOut[i] = cp;
            }
            rowProj = CvCompatUtil.ToTuple(rowOut);
            colProj = CvCompatUtil.ToTuple(colOut);
        }

        public static void ProjectionPl(double row, double column, double row1, double column1,
            double row2, double column2, out double rowProj, out double colProj)
        {
            double dr = row2 - row1, dc = column2 - column1;
            double len2 = dr * dr + dc * dc;
            if (len2 < 1e-12)
            {
                rowProj = row1;
                colProj = column1;
                return;
            }
            double t = ((row - row1) * dr + (column - column1) * dc) / len2;
            rowProj = row1 + t * dr;
            colProj = column1 + t * dc;
        }

        public static CvTuple ReadTuple(string fileName)
        {
            List<double> values = new List<double>();
            try
            {
                foreach (string line in File.ReadAllLines(fileName))
                {
                    string[] parts = line.Split(new[] { ' ', '\t', ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string part in parts)
                    {
                        double v;
                        if (double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                            values.Add(v);
                    }
                }
            }
            catch { }
            return CvCompatUtil.ToTuple(values);
        }

        public static void WriteTuple(CvTuple tuple, string fileName)
        {
            double[] values = CvCompatUtil.ToDoubles(tuple);
            StringBuilder sb = new StringBuilder();
            foreach (double v in values)
                sb.Append(v.ToString("R", CultureInfo.InvariantCulture)).Append(" ");
            File.WriteAllText(fileName, sb.ToString().TrimEnd());
        }
    }
}
