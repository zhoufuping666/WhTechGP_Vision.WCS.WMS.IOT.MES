// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: 2D affine (homogeneous) transformation matrix.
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
    public class CvHomMat2D : CvData, ISerializable
    {
        // 原版 的 hom_mat2d 就是 6 元组 [h0,h1,h2,h3,h4,h5]，对应齐次矩阵
        //   | h0 h1 h2 |      qx = h0*px + h1*py + h2
        //   | h3 h4 h5 |      qy = h3*px + h4*py + h5
        //   | 0  0  1  |
        // 平移在 h2 / h5。此前实现按 [a11,a12,a21,a22,tx,ty] 存放，
        // 与 原版 元组存取、与 CvRegion.AffineTransRegion 的消费方式都不一致，会整体错位。
        private readonly double[] m = new double[6];

        public CvHomMat2D(CvTuple tuple)
        {
            SetIdentity();
            double[] v = CvCompatUtil.ToDoubles(tuple);
            if (v.Length >= 9)
            {
                // 完整 3x3（行主序），最后一行固定为 [0,0,1]
                m[0] = v[0]; m[1] = v[1]; m[2] = v[2];
                m[3] = v[3]; m[4] = v[4]; m[5] = v[5];
            }
            else if (v.Length >= 6)
            {
                for (int i = 0; i < 6; i++) m[i] = v[i];
            }
        }

        public CvHomMat2D()
        {
            SetIdentity();
        }

        public CvHomMat2D(SerializationInfo info, StreamingContext context)
        {
            SetIdentity();
            if (info == null) return;
            try
            {
                double[] v = CvSer.GetDoubles(info, "mat");
                if (v != null && v.Length >= 6)
                    for (int i = 0; i < 6; i++) m[i] = v[i];
            }
            catch { }
        }

        private CvHomMat2D(double[] values)
        {
            for (int i = 0; i < 6; i++) m[i] = values[i];
        }

        private void SetIdentity()
        {
            m[0] = 1; m[1] = 0; m[2] = 0; m[3] = 0; m[4] = 1; m[5] = 0;
        }

        private double[] Values { get { return m; } }

        private static double[] Multiply(double[] a, double[] b)
        {
            // 返回 a * b（b 先作用），原版 布局
            double[] r = new double[6];
            r[0] = a[0] * b[0] + a[1] * b[3];
            r[1] = a[0] * b[1] + a[1] * b[4];
            r[2] = a[0] * b[2] + a[1] * b[5] + a[2];
            r[3] = a[3] * b[0] + a[4] * b[3];
            r[4] = a[3] * b[1] + a[4] * b[4];
            r[5] = a[3] * b[2] + a[4] * b[5] + a[5];
            return r;
        }

        private static double[] Rotation(double phi)
        {
            double c = Math.Cos(phi), s = Math.Sin(phi);
            return new double[] { c, -s, 0, s, c, 0 };
        }

        private static double[] RotationAround(double phi, double px, double py)
        {
            double[] t1 = { 1, 0, px, 0, 1, py };
            double[] rot = Rotation(phi);
            double[] t2 = { 1, 0, -px, 0, 1, -py };
            return Multiply(Multiply(t1, rot), t2);
        }

        private static double[] Translation(double tx, double ty)
        {
            return new double[] { 1, 0, tx, 0, 1, ty };
        }

        private static double[] Scale(double sx, double sy)
        {
            return new double[] { sx, 0, 0, 0, sy, 0 };
        }

        private void Apply(double[] transform, bool local)
        {
            double[] result = local ? Multiply(m, transform) : Multiply(transform, m);
            for (int i = 0; i < 6; i++) m[i] = result[i];
        }

        private void TransformPoints(double[] px, double[] py, out double[] qx, out double[] qy)
        {
            int n = Math.Min(px.Length, py.Length);
            qx = new double[n];
            qy = new double[n];
            for (int i = 0; i < n; i++)
            {
                qx[i] = m[0] * px[i] + m[1] * py[i] + m[2];
                qy[i] = m[3] * px[i] + m[4] * py[i] + m[5];
            }
        }

        public CvXLDCont AffineTransContourXld(CvXLDCont contours)
        {
            double[] rows, cols;
            if (contours == null || !CvCompatUtil.TryGetContourPoints(contours, out rows, out cols))
                return new CvXLDCont();

            // 原版 contour coordinates are (row, col); the affine matrix works on (col, row).
            double[] qr, qc;
            TransformPoints(cols, rows, out qc, out qr);
            return CvCompatUtil.ToContour(qr, qc);
        }

        public CvTuple AffineTransPoint2d(CvTuple px, CvTuple py, out CvTuple qy)
        {
            double[] x = CvCompatUtil.ToDoubles(px);
            double[] y = CvCompatUtil.ToDoubles(py);
            double[] qx, qyy;
            TransformPoints(x, y, out qx, out qyy);
            qy = CvCompatUtil.ToTuple(qyy);
            return CvCompatUtil.ToTuple(qx);
        }

        public double AffineTransPoint2d(double px, double py, out double qy)
        {
            qy = m[3] * px + m[4] * py + m[5];
            return m[0] * px + m[1] * py + m[2];
        }

        public CvRegion AffineTransRegion(CvRegion region, string interpolate)
        {
            CvRegion result = new CvRegion();
            if (region == null) return result;
            try
            {
                CvTuple rows, cols;
                region.GetRegionPoints(out rows, out cols);
                double[] r = CvCompatUtil.ToDoubles(rows);
                double[] c = CvCompatUtil.ToDoubles(cols);
                double[] qr, qc;
                TransformPoints(c, r, out qc, out qr);
                result.GenRegionPolygonFilled(CvCompatUtil.ToTuple(qr), CvCompatUtil.ToTuple(qc));
            }
            catch { }
            return result;
        }

        public CvHomMat2D Clone()
        {
            return new CvHomMat2D((double[])m.Clone());
        }

        public static CvHomMat2D Deserialize(Stream stream)
        {
            CvHomMat2D hom = new CvHomMat2D();
            if (stream == null) return hom;
            try
            {
                using (BinaryReader br = new BinaryReader(stream, Encoding.UTF8, true))
                {
                    for (int i = 0; i < 6; i++) hom.m[i] = br.ReadDouble();
                }
            }
            catch { }
            return hom;
        }

        public void HomMat2dIdentity()
        {
            SetIdentity();
        }

        public CvHomMat2D HomMat2dInvert()
        {
            // det 与逆矩阵均按 原版 布局推导
            double det = m[0] * m[4] - m[1] * m[3];
            double[] r = new double[6];
            if (Math.Abs(det) < 1e-12)
            {
                // 奇异矩阵：返回单位阵，避免调用方直接崩
                r[0] = 1; r[4] = 1;
            }
            else
            {
                r[0] = m[4] / det;
                r[1] = -m[1] / det;
                r[3] = -m[3] / det;
                r[4] = m[0] / det;
                r[2] = (m[1] * m[5] - m[4] * m[2]) / det;
                r[5] = (m[3] * m[2] - m[0] * m[5]) / det;
            }
            return new CvHomMat2D(r);
        }

        public CvHomMat2D HomMat2dRotate(CvTuple phi, CvTuple px, CvTuple py)
        {
            return HomMat2dRotate(CvCompatUtil.ToDouble(phi), CvCompatUtil.ToDouble(px), CvCompatUtil.ToDouble(py));
        }

        public CvHomMat2D HomMat2dRotate(double phi, double px, double py)
        {
            CvHomMat2D r = Clone();
            r.Apply(RotationAround(phi, px, py), false);
            return r;
        }

        public CvHomMat2D HomMat2dRotateLocal(CvTuple phi)
        {
            return HomMat2dRotateLocal(CvCompatUtil.ToDouble(phi));
        }

        public CvHomMat2D HomMat2dRotateLocal(double phi)
        {
            CvHomMat2D r = Clone();
            r.Apply(Rotation(phi), true);
            return r;
        }

        public CvHomMat2D HomMat2dScaleLocal(CvTuple sx, CvTuple sy)
        {
            return HomMat2dScaleLocal(CvCompatUtil.ToDouble(sx), CvCompatUtil.ToDouble(sy));
        }

        public CvHomMat2D HomMat2dScaleLocal(double sx, double sy)
        {
            CvHomMat2D r = Clone();
            r.Apply(Scale(sx, sy), true);
            return r;
        }

        public CvHomMat2D HomMat2dSlantLocal(CvTuple theta, string axis)
        {
            return HomMat2dSlantLocal(CvCompatUtil.ToDouble(theta), axis);
        }

        public CvHomMat2D HomMat2dSlantLocal(double theta, string axis)
        {
            double t = Math.Tan(theta);
            // 原版 hom_mat2d_slant：axis='x' 使 x 方向随 y 倾斜（h1=tan），'y' 使 y 随 x 倾斜（h3=tan）
            double[] slant = (axis != null && axis.ToLowerInvariant().StartsWith("y"))
                ? new double[] { 1, 0, 0, t, 1, 0 }
                : new double[] { 1, t, 0, 0, 1, 0 };
            CvHomMat2D r = Clone();
            r.Apply(slant, true);
            return r;
        }

        public double HomMat2dToAffinePar(out double sy, out double phi, out double theta, out double tx, out double ty)
        {
            // 原版 文档分解：
            //   | sx*cos(phi)  -sy*sin(phi+theta)  tx |
            //   | sx*sin(phi)   sy*cos(phi+theta)  ty |
            double sx = Math.Sqrt(m[0] * m[0] + m[3] * m[3]);
            phi = Math.Atan2(m[3], m[0]);
            sy = Math.Sqrt(m[1] * m[1] + m[4] * m[4]);
            theta = Math.Atan2(-m[1], m[4]) - phi;
            tx = m[2];
            ty = m[5];
            return sx;
        }

        public CvHomMat2D HomMat2dTranslate(CvTuple tx, CvTuple ty)
        {
            return HomMat2dTranslate(CvCompatUtil.ToDouble(tx), CvCompatUtil.ToDouble(ty));
        }

        public CvHomMat2D HomMat2dTranslate(double tx, double ty)
        {
            CvHomMat2D r = Clone();
            r.Apply(Translation(tx, ty), false);
            return r;
        }

        public CvHomMat2D HomMat2dTranslateLocal(CvTuple tx, CvTuple ty)
        {
            return HomMat2dTranslateLocal(CvCompatUtil.ToDouble(tx), CvCompatUtil.ToDouble(ty));
        }

        public CvHomMat2D HomMat2dTranslateLocal(double tx, double ty)
        {
            CvHomMat2D r = Clone();
            r.Apply(Translation(tx, ty), true);
            return r;
        }

        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
            CvSer.AddDoubles(info, (double[])m.Clone());
        }

        public void Serialize(Stream stream)
        {
            if (stream == null) return;
            using (BinaryWriter bw = new BinaryWriter(stream, Encoding.UTF8, true))
                for (int i = 0; i < 6; i++) bw.Write(m[i]);
        }

        public void VectorAngleToRigid(CvTuple row1, CvTuple column1, CvTuple angle1,
            CvTuple row2, CvTuple column2, CvTuple angle2)
        {
            VectorAngleToRigid(CvCompatUtil.ToDouble(row1), CvCompatUtil.ToDouble(column1), CvCompatUtil.ToDouble(angle1),
                CvCompatUtil.ToDouble(row2), CvCompatUtil.ToDouble(column2), CvCompatUtil.ToDouble(angle2));
        }

        public void VectorAngleToRigid(double row1, double column1, double angle1,
            double row2, double column2, double angle2)
        {
            // 原版 hom_mat2d 布局 [h0,h1,h2,h3,h4,h5]：
            //   row' = h0*row + h1*col + h2
            //   col' = h3*row + h4*col + h5
            // 先绕原点旋转 (angle2-angle1)，再把点 1 平移到点 2。
            double dphi = angle2 - angle1;
            double cos = Math.Cos(dphi), sin = Math.Sin(dphi);
            double[] direct = new double[]
            {
                cos, -sin, row2 - (cos * row1 - sin * column1),
                sin,  cos, column2 - (sin * row1 + cos * column1)
            };
            for (int i = 0; i < 6; i++) m[i] = direct[i];
        }

        public void VectorToHomMat2d(CvTuple px, CvTuple py, CvTuple qx, CvTuple qy)
        {
            double[] x = CvCompatUtil.ToDoubles(px);
            double[] y = CvCompatUtil.ToDoubles(py);
            double[] u = CvCompatUtil.ToDoubles(qx);
            double[] v = CvCompatUtil.ToDoubles(qy);
            int n = Math.Min(Math.Min(x.Length, y.Length), Math.Min(u.Length, v.Length));
            if (n == 0) { SetIdentity(); return; }

            // Least squares solution of the full affine model
            //   qx = a*x + b*y + e ,  qy = c*x + d*y + f
            // This is a superset of EstimateAffinePartial2D (which only allows similarity).
            double[,] ata = new double[6, 6];
            double[] atb1 = new double[6], atb2 = new double[6];
            for (int i = 0; i < n; i++)
            {
                double[] row1 = { x[i], y[i], 0, 0, 1, 0 };
                double[] row2 = { 0, 0, x[i], y[i], 0, 1 };
                for (int p = 0; p < 6; p++)
                {
                    atb1[p] += row1[p] * u[i];
                    atb2[p] += row2[p] * v[i];
                    for (int q = 0; q < 6; q++)
                    {
                        ata[p, q] += row1[p] * row1[q];
                        ata[p, q] += row2[p] * row2[q];
                    }
                }
            }
            for (int i = 0; i < 6; i++) ata[i, i] += 1e-9; // small ridge for stability

            double[] sol1 = Solve(ata, atb1);
            double[] sol2 = Solve(ata, atb2);
            if (sol1 != null && sol2 != null)
            {
                m[0] = sol1[0]; m[1] = sol1[1]; m[2] = sol1[2];
                m[3] = sol2[0]; m[4] = sol2[1]; m[5] = sol2[2];
            }
        }

        /// <summary>Gaussian elimination with partial pivoting for a small dense system.</summary>
        private static double[] Solve(double[,] a, double[] b)
        {
            int n = b.Length;
            double[,] mat = (double[,])a.Clone();
            double[] rhs = (double[])b.Clone();
            for (int col = 0; col < n; col++)
            {
                int pivot = col;
                for (int r = col + 1; r < n; r++)
                    if (Math.Abs(mat[r, col]) > Math.Abs(mat[pivot, col])) pivot = r;
                if (Math.Abs(mat[pivot, col]) < 1e-14) return null;
                if (pivot != col)
                {
                    for (int c = 0; c < n; c++)
                    {
                        double tmp = mat[col, c]; mat[col, c] = mat[pivot, c]; mat[pivot, c] = tmp;
                    }
                    double t = rhs[col]; rhs[col] = rhs[pivot]; rhs[pivot] = t;
                }
                double div = mat[col, col];
                for (int c = col; c < n; c++) mat[col, c] /= div;
                rhs[col] /= div;
                for (int r = 0; r < n; r++)
                {
                    if (r == col) continue;
                    double factor = mat[r, col];
                    if (factor == 0) continue;
                    for (int c = col; c < n; c++) mat[r, c] -= factor * mat[col, c];
                    rhs[r] -= factor * rhs[col];
                }
            }
            return rhs;
        }
    }
}
