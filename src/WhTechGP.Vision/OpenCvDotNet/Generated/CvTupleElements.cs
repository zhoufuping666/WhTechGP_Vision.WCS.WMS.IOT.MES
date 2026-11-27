// Compatibility layer: CvTuple element accessor (原版-compatible semantics).
using System;
using System.Collections.Generic;

namespace OpenCvDotNet
{
    /// <summary>
    /// Represents a (possibly multi-index) slice of an <see cref="CvTuple"/>.
    /// Mirrors 原版's CvTupleElements, including implicit conversions so that
    /// expressions like <c>tuple[0] = "text"</c> compile unchanged.
    /// </summary>
    public class CvTupleElements
    {
        private CvTuple parent;
        private int[] indices;
        private CvTuple value;

        /// <summary>元素切片值（只读快照），供 CvTuple 的隐式转换直接取用，避免反射。</summary>
        internal CvTuple Slice { get { return value ?? new CvTuple(); } }

        public CvTupleElements()
        {
            indices = new int[0];
            value = new CvTuple();
        }

        public CvTupleElements(CvTuple parent, int[] indices)
        {
            this.parent = parent;
            this.indices = indices ?? new int[0];
            this.value = ReadSlice();
        }

        public CvTupleElements(CvTuple parent, int index)
            : this(parent, new[] { index })
        {
        }

        public CvTupleElements(CvTuple value)
        {
            this.indices = new int[0];
            this.value = value ?? new CvTuple();
        }

        private CvTuple ReadSlice()
        {
            if (parent == null) return new CvTuple();
            object[] all = parent.OArr;
            var picked = new object[indices.Length];
            for (int i = 0; i < indices.Length; i++)
            {
                int idx = indices[i];
                picked[i] = (idx >= 0 && idx < all.Length) ? all[idx] : null;
            }
            return new CvTuple(picked);
        }

        private void Commit()
        {
            if (parent == null) return;
            // Writing through the tuple indexer keeps a single source of truth.
            if (indices.Length == 1) parent[indices[0]] = value;
            else if (indices.Length > 1) parent[indices] = value;
        }

        public static implicit operator CvTupleElements(string v) { return new CvTupleElements(new CvTuple(v)); }
        public static implicit operator CvTupleElements(int v) { return new CvTupleElements(new CvTuple(v)); }
        public static implicit operator CvTupleElements(long v) { return new CvTupleElements(new CvTuple(v)); }
        public static implicit operator CvTupleElements(double v) { return new CvTupleElements(new CvTuple(v)); }
        public static implicit operator CvTupleElements(float v) { return new CvTupleElements(new CvTuple((double)v)); }
        public static implicit operator CvTupleElements(bool v) { return new CvTupleElements(new CvTuple(v ? 1 : 0)); }
        public static implicit operator CvTupleElements(CvTuple v) { return new CvTupleElements(v); }
        public static implicit operator CvTupleElements(string[] v) { return new CvTupleElements(new CvTuple(v)); }
        public static implicit operator CvTupleElements(int[] v) { return new CvTupleElements(new CvTuple(v)); }
        public static implicit operator CvTupleElements(double[] v) { return new CvTupleElements(new CvTuple(v)); }

        public static implicit operator string(CvTupleElements e) { return e == null ? null : ((CvTuple)e).S; }
        public static implicit operator int(CvTupleElements e) { return e == null ? 0 : ((CvTuple)e).I; }
        public static implicit operator double(CvTupleElements e) { return e == null ? 0 : ((CvTuple)e).D; }

        public int I { get { return ((CvTuple)this).I; } set { this.value = new CvTuple(value); Commit(); } }
        public int[] IArr { get { return ((CvTuple)this).IArr; } set { this.value = new CvTuple(value); Commit(); } }
        public long L { get { return ((CvTuple)this).L; } set { this.value = new CvTuple(value); Commit(); } }
        public long[] LArr { get { return ((CvTuple)this).LArr; } set { this.value = new CvTuple(value); Commit(); } }
        public double D { get { return ((CvTuple)this).D; } set { this.value = new CvTuple(value); Commit(); } }
        public double[] DArr { get { return ((CvTuple)this).DArr; } set { this.value = new CvTuple(value); Commit(); } }
        public string S { get { return ((CvTuple)this).S; } set { this.value = new CvTuple(value); Commit(); } }
        public string[] SArr { get { return ((CvTuple)this).SArr; } set { this.value = new CvTuple(value); Commit(); } }
        public CvHandle H { get { return ((CvTuple)this).H; } set { this.value = new CvTuple(value); Commit(); } }
        public CvHandle[] CvArr { get { return ((CvTuple)this).CvArr; } set { this.value = new CvTuple(value); Commit(); } }
        public object O { get { return ((CvTuple)this).O; } set { this.value = new CvTuple(value); Commit(); } }
        public object[] OArr { get { return ((CvTuple)this).OArr; } set { this.value = new CvTuple(value); Commit(); } }
        public float F { get { return (float)((CvTuple)this).D; } set { this.value = new CvTuple((double)value); Commit(); } }
        public float[] FArr
        {
            get { double[] d = ((CvTuple)this).DArr; var r = new float[d.Length]; for (int i = 0; i < d.Length; i++) r[i] = (float)d[i]; return r; }
            set { double[] d = new double[value.Length]; for (int i = 0; i < value.Length; i++) d[i] = value[i]; this.value = new CvTuple(d); Commit(); }
        }
        public IntPtr IP { get { return new IntPtr(((CvTuple)this).L); } set { this.value = new CvTuple(value); Commit(); } }
        public IntPtr[] IPArr
        {
            get { long[] l = ((CvTuple)this).LArr; var r = new IntPtr[l.Length]; for (int i = 0; i < l.Length; i++) r[i] = new IntPtr(l[i]); return r; }
            set { long[] l = new long[value.Length]; for (int i = 0; i < value.Length; i++) l[i] = value[i].ToInt64(); this.value = new CvTuple(l); Commit(); }
        }
        public CvTupleType Type { get { return ((CvTuple)this).Type; } }

        public static double ObjectToDouble(object o) { return CvTupleImplHelper.ToD(o); }
        public static float ObjectToFloat(object o) { return (float)CvTupleImplHelper.ToD(o); }
        public static CvHandle ObjectToHandle(object o) { return o as CvHandle; }
        public static int ObjectToInt(object o) { return CvTupleImplHelper.ToI(o); }
        public static IntPtr ObjectToIntPtr(object o) { return new IntPtr(CvTupleImplHelper.ToL(o)); }
        public static long ObjectToLong(object o) { return CvTupleImplHelper.ToL(o); }
        public static string ObjectToString(object o) { return CvTupleImplHelper.ToS(o); }

        public override string ToString() { return ((CvTuple)this).ToString(); }
    }
}
