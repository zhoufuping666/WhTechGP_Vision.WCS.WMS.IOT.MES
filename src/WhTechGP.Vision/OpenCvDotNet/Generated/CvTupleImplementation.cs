// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: storage engine for OpenCvDotNet.CvTuple
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;

namespace OpenCvDotNet
{
    /// <summary>
    /// Base class holding the element storage of an <see cref="CvTuple"/>.
    /// Field layout mirrors the original OpenCvDotNet assembly so that
    /// serialized data from older versions stays recognizable.
    /// </summary>
    [Serializable]
    abstract public class CvTupleImplementation
    {
        // ---- Field layout kept identical to the original OpenCvDotNet ----
        private System.Array data;
        private System.Int32 iLength;
        private System.Runtime.InteropServices.GCHandle pinHandle;
        private System.Int32 pinCount;
        private System.Type typeI;
        private System.Type typeL;
        private System.Type typeD;
        private System.Type typeS;
        private System.Type typeH;
        private System.Type typeO;
        private System.Type typeF;
        private System.Type typeIP;

        public CvTupleImplementation()
        {
            typeI = typeof(int);
            typeL = typeof(long);
            typeD = typeof(double);
            typeS = typeof(string);
            typeH = typeof(CvHandle);
            typeO = typeof(object);
            typeF = typeof(float);
            typeIP = typeof(IntPtr);
        }

        /// <summary>Concrete storage holder instantiated by CvTuple.</summary>
        internal sealed class Storage : CvTupleImplementation
        {
            internal Storage() { }
            internal Storage(System.Array values)
            {
                SetArray(values, values == null ? 0 : values.Length);
            }
        }

        // ---- Internal accessors (do not change serialized field layout) ----
        internal System.Array GetArray() { return data; }
        internal System.Int32 GetLengthInternal() { return iLength; }

        internal void SetArray(System.Array values, int length)
        {
            data = values;
            iLength = length;
        }

        internal void Unpin()
        {
            if (pinCount > 0)
            {
                pinCount = 0;
                try { if (pinHandle.IsAllocated) pinHandle.Free(); }
                catch { }
            }
        }

        // ---- Public members required by the compatibility layer ----
        public System.Int32 Length
        {
            get { return iLength; }
            set { iLength = value; }
        }

        public OpenCvDotNet.CvTupleType Type
        {
            get { return CvTupleImplHelper.GetTupleType(ToOArrInternal()); }
            set { /* type is derived from element values; setter kept for API compatibility */ }
        }

        public System.Int32[] IArr
        {
            get { return CvTupleImplHelper.ToIArr(ToOArrInternal()); }
            set { SetArray(value, value == null ? 0 : value.Length); }
        }

        public System.Int64[] LArr
        {
            get { return CvTupleImplHelper.ToLArr(ToOArrInternal()); }
            set { SetArray(value, value == null ? 0 : value.Length); }
        }

        public System.Double[] DArr
        {
            get { return ToDArr(); }
            set { SetArray(value, value == null ? 0 : value.Length); }
        }

        public System.String[] SArr
        {
            get { return CvTupleImplHelper.ToSArr(ToOArrInternal()); }
            set { SetArray(value, value == null ? 0 : value.Length); }
        }

        public OpenCvDotNet.CvHandle[] CvArr
        {
            get
            {
                object[] src = ToOArrInternal();
                var r = new CvHandle[src.Length];
                for (int i = 0; i < src.Length; i++) r[i] = src[i] as CvHandle;
                return r;
            }
            set { SetArray(value, value == null ? 0 : value.Length); }
        }

        public System.Object[] OArr
        {
            get { return ToOArrInternal(); }
            set { SetArray(value, value == null ? 0 : value.Length); }
        }

        public void Dispose()
        {
            Unpin();
            data = null;
            iLength = 0;
        }

        public static System.Int32 Load(System.IntPtr proc, System.Int32 parIndex, OpenCvDotNet.CvTupleType type, out OpenCvDotNet.CvTupleImplementation data)
        {
            // Native 原版 is not available in the OpenCV-backed layer.
            data = null;
            return 0;
        }

        public System.Double[] ToDArr()
        {
            return CvTupleImplHelper.ToDArr(ToOArrInternal());
        }

        internal System.Int32[] ToIArrInternal() { return CvTupleImplHelper.ToIArr(ToOArrInternal()); }
        internal System.Int64[] ToLArrInternal() { return CvTupleImplHelper.ToLArr(ToOArrInternal()); }
        internal System.String[] ToSArrInternal() { return CvTupleImplHelper.ToSArr(ToOArrInternal()); }
        internal System.Object[] ToOArrInternal() { return CvTupleImplHelper.ToOArr(data, iLength); }

        internal System.Type GetTypeI() { return typeI; }
        internal System.Type GetTypeL() { return typeL; }
        internal System.Type GetTypeD() { return typeD; }
        internal System.Type GetTypeS() { return typeS; }
        internal System.Type GetTypeH() { return typeH; }
        internal System.Type GetTypeO() { return typeO; }
        internal System.Type GetTypeF() { return typeF; }
        internal System.Type GetTypeIP() { return typeIP; }
    }

    /// <summary>Shared conversion helpers (internal to the assembly).</summary>
    internal static class CvTupleImplHelper
    {
        internal static object[] ToOArr(Array data, int length)
        {
            if (data == null) return new object[0];
            int n = Math.Min(length, data.Length);
            var r = new object[n];
            for (int i = 0; i < n; i++) r[i] = data.GetValue(i);
            return r;
        }

        internal static double ToD(object o)
        {
            if (o == null) return 0.0;
            if (o is double) return (double)o;
            if (o is int) return (int)o;
            if (o is long) return (long)o;
            if (o is float) return (float)o;
            if (o is bool) return (bool)o ? 1.0 : 0.0;
            if (o is string)
            {
                double v;
                return double.TryParse((string)o, NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? v : 0.0;
            }
            try { return Convert.ToDouble(o, CultureInfo.InvariantCulture); }
            catch { return 0.0; }
        }

        internal static int ToI(object o) { return unchecked((int)Math.Truncate(ToD(o))); }
        internal static long ToL(object o) { return unchecked((long)Math.Truncate(ToD(o))); }

        internal static string ToS(object o)
        {
            if (o == null) return string.Empty;
            if (o is string) return (string)o;
            if (o is double) return ((double)o).ToString("R", CultureInfo.InvariantCulture);
            if (o is int) return ((int)o).ToString(CultureInfo.InvariantCulture);
            if (o is long) return ((long)o).ToString(CultureInfo.InvariantCulture);
            return Convert.ToString(o, CultureInfo.InvariantCulture);
        }

        internal static double[] ToDArr(object[] src)
        {
            var r = new double[src.Length];
            for (int i = 0; i < src.Length; i++) r[i] = ToD(src[i]);
            return r;
        }

        internal static int[] ToIArr(object[] src)
        {
            var r = new int[src.Length];
            for (int i = 0; i < src.Length; i++) r[i] = ToI(src[i]);
            return r;
        }

        internal static long[] ToLArr(object[] src)
        {
            var r = new long[src.Length];
            for (int i = 0; i < src.Length; i++) r[i] = ToL(src[i]);
            return r;
        }

        internal static string[] ToSArr(object[] src)
        {
            var r = new string[src.Length];
            for (int i = 0; i < src.Length; i++) r[i] = ToS(src[i]);
            return r;
        }

        internal static CvTupleType GetTupleType(object[] src)
        {
            if (src == null || src.Length == 0) return CvTupleType.EMPTY;
            bool allInt = true, allLong = true, allDouble = true, allString = true, allHandle = true;
            for (int i = 0; i < src.Length; i++)
            {
                object o = src[i];
                if (!(o is int)) allInt = false;
                if (!(o is long)) allLong = false;
                if (!(o is double)) allDouble = false;
                if (!(o is string)) allString = false;
                if (!(o is CvHandle)) allHandle = false;
            }
            if (allInt) return CvTupleType.INTEGER;
            if (allLong) return CvTupleType.LONG;
            if (allDouble) return CvTupleType.DOUBLE;
            if (allString) return CvTupleType.STRING;
            if (allHandle) return CvTupleType.HANDLE;
            return CvTupleType.MIXED;
        }
    }
}
