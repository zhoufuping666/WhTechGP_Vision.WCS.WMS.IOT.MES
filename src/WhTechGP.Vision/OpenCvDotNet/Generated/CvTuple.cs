// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation of OpenCvDotNet.CvTuple (mixed-type tuple container)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenCvDotNet
{
    [Serializable]
    public class CvTuple : ISerializable, ICloneable, IDisposable
    {
        // ---- Fields kept identical to the original OpenCvDotNet layout ----
        private OpenCvDotNet.CvTupleImplementation data;
        private object addInt;
        private object addLong;
        private object addDouble;
        private object subInt;
        private object subLong;
        private object subDouble;
        private object multInt;
        private object multLong;
        private object multDouble;

        // ================================================================
        // Internal helpers
        // ================================================================
        private object[] Values
        {
            get
            {
                if (data == null) return EmptyValues;
                object[] v = data.OArr;
                return v ?? EmptyValues;
            }
        }
        private static readonly object[] EmptyValues = new object[0];

        private void SetValues(object[] values)
        {
            if (values == null) values = EmptyValues;
            data = new CvTupleImplementation.Storage(values);
        }

        private static CvTuple Make(object[] values) { var t = new CvTuple(); t.SetValues(values); return t; }
        private static CvTuple MakeScalar(object v) { return Make(new object[] { v }); }

        private static CvTupleElements MakeElements(CvTuple parent, int[] indices)
        {
            // CvTuple 与 CvTupleElements 同属本程序集，直接构造即可；
            // 之前的反射版本会因构造函数查找/字段名匹配失败而退化，且开销极大。
            return new CvTupleElements(parent, indices ?? new int[0]);
        }

        private static int[] IndicesFromTuple(CvTuple indices)
        {
            if (indices == null) return new int[0];
            object[] v = indices.Values;
            var r = new int[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = CvTupleImplHelper.ToI(v[i]);
            return r;
        }

        private CvTuple MapUnary(Func<object, object> f)
        {
            object[] v = Values;
            var r = new object[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = f(v[i]);
            return Make(r);
        }

        private CvTuple MapBinary(CvTuple other, Func<object, object, object> f)
        {
            if (other == null) other = new CvTuple();
            object[] a = Values, b = other.Values;
            // 原版元组语义：任一操作数为[]时二元运算结果为[]。
            // 原实现会走 a[a.Length-1] / b[b.Length-1] 做尾元素广播，
            // 长度0时索引-1抛 IndexOutOfRangeException（SetFont 中
            // TupleEqual(new CvTuple()) 与空 OS 字符串比较均会触发）。
            if (a.Length == 0 || b.Length == 0) return Make(EmptyValues);
            int n = Math.Max(a.Length, b.Length);
            var r = new object[n];
            for (int i = 0; i < n; i++)
            {
                object av = a.Length == 1 ? a[0] : (i < a.Length ? a[i] : a[a.Length - 1]);
                object bv = b.Length == 1 ? b[0] : (i < b.Length ? b[i] : b[b.Length - 1]);
                r[i] = f(av, bv);
            }
            return Make(r);
        }

        private static bool Compare(object a, object b, int mode)
        {
            // mode: 0 ==, 1 !=, 2 >, 3 >=, 4 <, 5 <=
            bool bothNum = IsNumber(a) && IsNumber(b);
            int c;
            if (bothNum) c = CvTupleImplHelper.ToD(a).CompareTo(CvTupleImplHelper.ToD(b));
            else c = string.Compare(CvTupleImplHelper.ToS(a), CvTupleImplHelper.ToS(b), StringComparison.Ordinal);
            switch (mode)
            {
                case 0: return c == 0;
                case 1: return c != 0;
                case 2: return c > 0;
                case 3: return c >= 0;
                case 4: return c < 0;
                default: return c <= 0;
            }
        }
        private static bool IsNumber(object o)
        {
            return o is int || o is long || o is double || o is float || o is short || o is byte || o is bool;
        }

        private static object AddValues(object a, object b)
        {
            if (a is string || b is string) return CvTupleImplHelper.ToS(a) + CvTupleImplHelper.ToS(b);
            if (a is int && b is int) return unchecked((int)a + (int)b);
            if (a is long && b is long) return unchecked((long)a + (long)b);
            return CvTupleImplHelper.ToD(a) + CvTupleImplHelper.ToD(b);
        }
        private static object SubValues(object a, object b)
        {
            if (a is int && b is int) return unchecked((int)a - (int)b);
            if (a is long && b is long) return unchecked((long)a - (long)b);
            return CvTupleImplHelper.ToD(a) - CvTupleImplHelper.ToD(b);
        }
        private static object MultValues(object a, object b)
        {
            if (a is int && b is int) return unchecked((int)a * (int)b);
            if (a is long && b is long) return unchecked((long)a * (long)b);
            return CvTupleImplHelper.ToD(a) * CvTupleImplHelper.ToD(b);
        }
        private static object DivValues(object a, object b)
        {
            return CvTupleImplHelper.ToD(a) / CvTupleImplHelper.ToD(b);
        }

        // ================================================================
        // Properties
        // ================================================================
        public OpenCvDotNet.CvTupleType Type
        {
            get { return CvTupleImplHelper.GetTupleType(Values); }
            set { /* derived from values */ }
        }

        public System.Int32 Length
        {
            get { return Values.Length; }
            set
            {
                if (value < 0) throw new OpenCvException();
                object[] v = Values;
                if (value == v.Length) return;
                var r = new object[value];
                Array.Copy(v, r, Math.Min(value, v.Length));
                SetValues(r);
            }
        }

        public OpenCvDotNet.CvTupleElements this[System.Int32[] indices]
        {
            get { return MakeElements(this, indices ?? new int[0]); }
            set { ApplyElements(indices, value); }
        }

        public OpenCvDotNet.CvTupleElements this[System.Int32 index]
        {
            get { return MakeElements(this, new int[] { index }); }
            set { ApplyElements(new int[] { index }, value); }
        }

        public OpenCvDotNet.CvTupleElements this[OpenCvDotNet.CvTuple indices]
        {
            get { return MakeElements(this, IndicesFromTuple(indices)); }
            set { ApplyElements(IndicesFromTuple(indices), value); }
        }

        private void ApplyElements(int[] indices, CvTupleElements value)
        {
            CvTuple v = ElementsToTuple(value);
            object[] cur = Values;

            // 原版语义：对超出当前长度的索引赋值会自动扩展元组（空位补 null）。
            // 原实现直接丢弃越界赋值，导致 ShowTool.SetFont 中
            // hv_Fonts[0]="Courier"; hv_Fonts[1]=... 全部无效，字体列表为空。
            int maxIndex = -1;
            foreach (int raw in indices)
            {
                int i = raw >= 0 ? raw : cur.Length + raw;   // 负索引从末尾计
                if (i > maxIndex) maxIndex = i;
            }
            if (maxIndex >= cur.Length)
            {
                var grown = new object[maxIndex + 1];
                Array.Copy(cur, grown, cur.Length);
                cur = grown;
            }

            if (indices.Length == 1)
            {
                int i = indices[0] >= 0 ? indices[0] : cur.Length + indices[0];
                if (i >= 0 && i < cur.Length)
                    cur[i] = v.Values.Length > 0 ? v.Values[0] : null;
            }
            else
                for (int k = 0; k < indices.Length; k++)
                {
                    int i = indices[k] >= 0 ? indices[k] : cur.Length + indices[k];
                    if (i >= 0 && i < cur.Length)
                        cur[i] = v.Values.Length > k ? v.Values[k] : (v.Values.Length > 0 ? v.Values[0] : null);
                }
            SetValues(cur);
        }

        private static CvTuple ElementsToTuple(CvTupleElements e)
        {
            if (e == null) return new CvTuple();
            // 直接取切片值。此前用反射按参数类型找 op_Implicit，而 CvTupleElements 定义了
            // 多个同参数类型(CvTupleElements)的转换运算符（→CvTuple/→string/→int/→double），
            // Type.GetMethod 会抛 AmbiguousMatchException，导致 tuple[i] 的每次读取都失败。
            return e.Slice;
        }

        public System.Int32[] IArr { get { return CvTupleImplHelper.ToIArr(Values); } set { SetValues(ToObjectArray(value)); } }
        public System.Int64[] LArr { get { return CvTupleImplHelper.ToLArr(Values); } set { SetValues(ToObjectArray(value)); } }
        public System.Double[] DArr { get { return CvTupleImplHelper.ToDArr(Values); } set { SetValues(ToObjectArray(value)); } }
        public System.String[] SArr { get { return CvTupleImplHelper.ToSArr(Values); } set { SetValues(ToObjectArray(value)); } }
        public OpenCvDotNet.CvHandle[] CvArr
        {
            get
            {
                object[] v = Values; var r = new CvHandle[v.Length];
                for (int i = 0; i < v.Length; i++) r[i] = v[i] as CvHandle;
                return r;
            }
            set { SetValues(ToObjectArray(value)); }
        }
        public System.Object[] OArr { get { return (object[])Values.Clone(); } set { SetValues(ToObjectArray(value)); } }

        public System.Int32 I { get { return Values.Length > 0 ? CvTupleImplHelper.ToI(Values[0]) : 0; } set { SetFirst(value); } }
        public System.Int64 L { get { return Values.Length > 0 ? CvTupleImplHelper.ToL(Values[0]) : 0L; } set { SetFirst(value); } }
        public System.Double D { get { return Values.Length > 0 ? CvTupleImplHelper.ToD(Values[0]) : 0.0; } set { SetFirst(value); } }
        public System.String S { get { return Values.Length > 0 ? CvTupleImplHelper.ToS(Values[0]) : string.Empty; } set { SetFirst(value); } }
        public OpenCvDotNet.CvHandle H { get { return Values.Length > 0 ? Values[0] as CvHandle : null; } set { SetFirst(value); } }
        public System.Object O { get { return Values.Length > 0 ? Values[0] : null; } set { SetFirst(value); } }
        public System.IntPtr IP { get { return new IntPtr(L); } set { SetFirst(value); } }

        private void SetFirst(object v)
        {
            object[] cur = Values;
            if (cur.Length == 0) cur = new object[1];
            cur[0] = v;
            SetValues(cur);
        }

        // ---- To*Arr conversion methods (real OpenCvDotNet API) ----
        public System.Int32[] ToIArr() { return CvTupleImplHelper.ToIArr(Values); }
        public System.Int64[] ToLArr() { return CvTupleImplHelper.ToLArr(Values); }
        public System.Double[] ToDArr() { return CvTupleImplHelper.ToDArr(Values); }
        public System.String[] ToSArr() { return CvTupleImplHelper.ToSArr(Values); }
        public OpenCvDotNet.CvHandle[] ToCvArr() { return CvArr; }
        public System.Object[] ToOArr() { return (object[])Values.Clone(); }
        public System.Single[] ToFArr()
        {
            object[] v = Values; var r = new float[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = (float)CvTupleImplHelper.ToD(v[i]);
            return r;
        }
        public System.IntPtr[] ToIPArr()
        {
            object[] v = Values; var r = new IntPtr[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = new IntPtr(CvTupleImplHelper.ToL(v[i]));
            return r;
        }

        private static object[] ToObjectArray(Array a)
        {
            if (a == null) return EmptyValues;
            var r = new object[a.Length];
            for (int i = 0; i < a.Length; i++) r[i] = a.GetValue(i);
            return r;
        }

        // ================================================================
        // Constructors
        // ================================================================
        public CvTuple(SerializationInfo info, StreamingContext context)
        {
            byte[] bytes = null;
            try { bytes = (byte[])info.GetValue("data", typeof(byte[])); }
            catch { }
            object[] values = DeserializeBytes(bytes);
            SetValues(values);
        }

        public CvTuple() { SetValues(EmptyValues); }
        public CvTuple(bool b) { SetValues(new object[] { b }); }
        public CvTuple(int i) { SetValues(new object[] { i }); }
        public CvTuple(params int[] i) { SetValues(ToObjectArray(i)); }
        public CvTuple(long l) { SetValues(new object[] { l }); }
        public CvTuple(params long[] l) { SetValues(ToObjectArray(l)); }
        public CvTuple(IntPtr ip) { SetValues(new object[] { ip.ToInt64() }); }
        public CvTuple(params IntPtr[] ip) { SetValues(ToObjectArray(ip)); }
        public CvTuple(double d) { SetValues(new object[] { d }); }
        public CvTuple(params double[] d) { SetValues(ToObjectArray(d)); }
        public CvTuple(float f) { SetValues(new object[] { (double)f }); }
        public CvTuple(params float[] f) { SetValues(ToObjectArray(f)); }
        public CvTuple(string s) { SetValues(new object[] { s }); }
        public CvTuple(params string[] s) { SetValues(ToObjectArray(s)); }
        public CvTuple(CvHandle h) { SetValues(new object[] { h }); }
        public CvTuple(params CvHandle[] h) { SetValues(ToObjectArray(h)); }
        public CvTuple(params object[] o) { SetValues(ToObjectArray(o)); }
        public CvTuple(CvTuple t) { SetValues(t == null ? EmptyValues : (object[])t.Values.Clone()); }
        public CvTuple(params CvTuple[] t)
        {
            if (t == null) { SetValues(EmptyValues); return; }
            var all = new List<object>();
            foreach (var x in t) if (x != null) all.AddRange(x.Values);
            SetValues(all.ToArray());
        }

        // ================================================================
        // ICloneable / IDisposable / ISerializable
        // ================================================================
        public CvTuple Clone() { return new CvTuple(this); }
        object ICloneable.Clone() { return Clone(); }

        public void Dispose()
        {
            if (data != null) data.Dispose();
            data = null;
        }

        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
            info.AddValue("data", SerializeBytes(Values), typeof(byte[]));
        }

        public void Serialize(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            byte[] bytes = SerializeBytes(Values);
            stream.Write(bytes, 0, bytes.Length);
        }

        public static CvTuple Deserialize(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            using (var ms = new MemoryStream())
            {
                var buf = new byte[4096]; int n;
                while ((n = stream.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                return Make(DeserializeBytes(ms.ToArray()));
            }
        }

        public CvSerializedItem SerializeTuple()
        {
            return new CvSerializedItem(SerializeBytes(Values));
        }

        public static CvTuple DeserializeTuple(CvSerializedItem item)
        {
            if (item == null) return new CvTuple();
            try { return Make(DeserializeBytes(item.Data)); }
            catch { return new CvTuple(); }
        }

        public void WriteTuple(CvTuple fileName)
        {
            if (fileName == null || fileName.S == null) throw new OpenCvException();
            File.WriteAllBytes(fileName.S, SerializeBytes(Values));
        }

        public static CvTuple ReadTuple(CvTuple fileName)
        {
            if (fileName == null || fileName.S == null || !File.Exists(fileName.S)) throw new OpenCvException();
            return Make(DeserializeBytes(File.ReadAllBytes(fileName.S)));
        }

        public void TransferOwnership(CvTuple source)
        {
            if (source == null) { SetValues(EmptyValues); return; }
            SetValues((object[])source.Values.Clone());
        }

        private static readonly byte[] SerialMagic = new byte[] { (byte)'H', (byte)'T', (byte)'U', (byte)'P' };

        private static byte[] SerializeBytes(object[] values)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(SerialMagic);
                w.Write(values.Length);
                foreach (object o in values)
                {
                    if (o == null) { w.Write((byte)0); }
                    else if (o is int) { w.Write((byte)1); w.Write((int)o); }
                    else if (o is long) { w.Write((byte)2); w.Write((long)o); }
                    else if (o is double) { w.Write((byte)3); w.Write((double)o); }
                    else if (o is string) { w.Write((byte)4); w.Write((string)o); }
                    else if (o is CvHandle) { w.Write((byte)5); w.Write(CvTupleImplHelper.ToS(o)); }
                    else { w.Write((byte)4); w.Write(CvTupleImplHelper.ToS(o)); }
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        private static object[] DeserializeBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 8) return TryParseCv(bytes);
            try
            {
                using (var ms = new MemoryStream(bytes))
                using (var r = new BinaryReader(ms, Encoding.UTF8))
                {
                    var magic = r.ReadBytes(4);
                    if (magic.Length == 4 && magic[0] == 'H' && magic[1] == 'T' && magic[2] == 'U' && magic[3] == 'P')
                    {
                        int n = r.ReadInt32();
                        if (n < 0 || n > 10000000) return EmptyValues;
                        var result = new object[n];
                        for (int i = 0; i < n; i++)
                        {
                            byte t = r.ReadByte();
                            switch (t)
                            {
                                case 0: result[i] = null; break;
                                case 1: result[i] = r.ReadInt32(); break;
                                case 2: result[i] = r.ReadInt64(); break;
                                case 3: result[i] = r.ReadDouble(); break;
                                case 4: result[i] = r.ReadString(); break;
                                case 5: result[i] = r.ReadString(); break;
                                default: return EmptyValues;
                            }
                        }
                        return result;
                    }
                }
            }
            catch { }
            return TryParseCv(bytes);
        }

        // Best-effort parser for legacy OpenCvDotNet serialized tuple data.
        private static object[] TryParseCv(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 8) return EmptyValues;
            var result = new List<object>();
            try
            {
                // Skip 4-byte 原版 magic, then interpret 0=string(length-prefixed), other values as double.
                int p = 4;
                while (p + 8 <= bytes.Length)
                {
                    byte marker = bytes[p++];
                    if (marker == 0)
                    {
                        int len = bytes[p++];
                        if (len < 0 || p + len > bytes.Length) break;
                        result.Add(Encoding.ASCII.GetString(bytes, p, len));
                        p += len;
                    }
                    else
                    {
                        if (p + 8 > bytes.Length) break;
                        result.Add(BitConverter.ToDouble(bytes, p));
                        p += 8;
                        marker = 0;
                    }
                }
            }
            catch { }
            return result.Count > 0 ? result.ToArray() : EmptyValues;
        }

        public override string ToString()
        {
            object[] v = Values;
            if (v.Length == 0) return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < v.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                object o = v[i];
                if (o is string) sb.Append((string)o);
                else if (o == null) sb.Append(string.Empty);
                else sb.Append(CvTupleImplHelper.ToS(o));
            }
            return sb.ToString();
        }

        // ================================================================
        // Tuple* methods required by the stub
        // ================================================================
        public void Append(CvTuple tuple)
        {
            if (tuple == null || tuple.Values.Length == 0) return;
            object[] cur = Values;
            var r = new object[cur.Length + tuple.Values.Length];
            Array.Copy(cur, r, cur.Length);
            Array.Copy(tuple.Values, 0, r, cur.Length, tuple.Values.Length);
            SetValues(r);
        }

        public CvTuple TupleAbs() { return MapUnary(o => Math.Abs(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleAcos() { return MapUnary(o => Math.Acos(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleAdd(CvTuple s2) { return MapBinary(s2, AddValues); }
        public CvTuple TupleSub(CvTuple d2) { return MapBinary(d2, SubValues); }
        public CvTuple TupleAnd(CvTuple t2) { return MapBinary(t2, (a, b) => (CvTupleImplHelper.ToI(a) != 0 && CvTupleImplHelper.ToI(b) != 0) ? 1 : 0); }
        public CvTuple TupleAsin() { return MapUnary(o => Math.Asin(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleBor(CvTuple t2) { return MapBinary(t2, (a, b) => unchecked(CvTupleImplHelper.ToI(a) | CvTupleImplHelper.ToI(b))); }

        public CvTuple TupleConcat(CvTuple[] tuples)
        {
            var all = new List<object>(Values);
            if (tuples != null) foreach (var t in tuples) if (t != null) all.AddRange(t.Values);
            return Make(all.ToArray());
        }
        public CvTuple TupleConcat(CvTuple t2)
        {
            var all = new List<object>(Values);
            if (t2 != null) all.AddRange(t2.Values);
            return Make(all.ToArray());
        }

        public CvTuple TupleCos() { return MapUnary(o => Math.Cos(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleDeg() { return MapUnary(o => CvTupleImplHelper.ToD(o) * 180.0 / Math.PI); }
        public CvTuple TupleEqual(CvTuple t2) { return MapBinary(t2, (a, b) => Compare(a, b, 0) ? 1 : 0); }
        public CvTuple TupleNotEqual(CvTuple t2) { return MapBinary(t2, (a, b) => Compare(a, b, 1) ? 1 : 0); }
        public CvTuple TupleGreater(CvTuple t2) { return MapBinary(t2, (a, b) => Compare(a, b, 2) ? 1 : 0); }
        public CvTuple TupleGreaterEqual(CvTuple t2) { return MapBinary(t2, (a, b) => Compare(a, b, 3) ? 1 : 0); }
        public CvTuple TupleLess(CvTuple t2) { return MapBinary(t2, (a, b) => Compare(a, b, 4) ? 1 : 0); }
        public CvTuple TupleLessEqual(CvTuple t2) { return MapBinary(t2, (a, b) => Compare(a, b, 5) ? 1 : 0); }

        public CvTuple TupleFind(CvTuple toFind)
        {
            object target = toFind != null && toFind.Values.Length > 0 ? toFind.Values[0] : null;
            var list = new List<object>();
            object[] v = Values;
            for (int i = 0; i < v.Length; i++) if (Compare(v[i], target, 0)) list.Add(i);
            if (list.Count == 0) list.Add(-1);
            return Make(ToObjectArray(list.ToArray()));
        }
        public CvTuple TupleFindFirst(CvTuple toFind)
        {
            object target = toFind != null && toFind.Values.Length > 0 ? toFind.Values[0] : null;
            object[] v = Values;
            for (int i = 0; i < v.Length; i++) if (Compare(v[i], target, 0)) return Make(new object[] { i });
            return Make(new object[] { -1 });
        }
        public CvTuple TupleFindLast(CvTuple toFind)
        {
            object target = toFind != null && toFind.Values.Length > 0 ? toFind.Values[0] : null;
            object[] v = Values;
            for (int i = v.Length - 1; i >= 0; i--) if (Compare(v[i], target, 0)) return Make(new object[] { i });
            return Make(new object[] { -1 });
        }

        public static CvTuple TupleGenConst(CvTuple length, CvTuple constVal)
        {
            int n = length != null ? length.I : 0;
            if (n < 0) n = 0;
            object val = constVal != null && constVal.Values.Length > 0 ? constVal.Values[0] : 0;
            var r = new object[n];
            for (int i = 0; i < n; i++) r[i] = val;
            return Make(r);
        }
        public static CvTuple TupleGenSequence(CvTuple start, CvTuple end, CvTuple step)
        {
            double a = start != null ? start.D : 0, b = end != null ? end.D : 0, s = step != null ? step.D : 1;
            if (s == 0) s = 1;
            var list = new List<object>();
            for (double x = a; s > 0 ? x <= b : x >= b; x += s) list.Add(x);
            return Make(list.ToArray());
        }

        public CvTuple TupleInt() { return MapUnary(o => (int)Math.Truncate(CvTupleImplHelper.ToD(o))); }
        public int TupleLength() { return Values.Length; }

        public CvTuple TupleMax()
        {
            object[] v = Values; if (v.Length == 0) return Make(EmptyValues);
            double m = CvTupleImplHelper.ToD(v[0]);
            for (int i = 1; i < v.Length; i++) m = Math.Max(m, CvTupleImplHelper.ToD(v[i]));
            return Make(new object[] { m });
        }
        public CvTuple TupleMin()
        {
            object[] v = Values; if (v.Length == 0) return Make(EmptyValues);
            double m = CvTupleImplHelper.ToD(v[0]);
            for (int i = 1; i < v.Length; i++) m = Math.Min(m, CvTupleImplHelper.ToD(v[i]));
            return Make(new object[] { m });
        }
        public CvTuple TupleMean()
        {
            object[] v = Values; if (v.Length == 0) return Make(EmptyValues);
            double s = 0; for (int i = 0; i < v.Length; i++) s += CvTupleImplHelper.ToD(v[i]);
            return Make(new object[] { s / v.Length });
        }
        public CvTuple TupleMedian()
        {
            object[] v = Values; if (v.Length == 0) return Make(EmptyValues);
            var a = CvTupleImplHelper.ToDArr(v); Array.Sort(a);
            double m = a.Length % 2 == 1 ? a[a.Length / 2] : (a[a.Length / 2 - 1] + a[a.Length / 2]) / 2.0;
            return Make(new object[] { m });
        }
        public CvTuple TupleSum()
        {
            object[] v = Values; double s = 0;
            for (int i = 0; i < v.Length; i++) s += CvTupleImplHelper.ToD(v[i]);
            return Make(new object[] { s });
        }
        public CvTuple TupleMin2(CvTuple t2) { return MapBinary(t2, (a, b) => Math.Min(CvTupleImplHelper.ToD(a), CvTupleImplHelper.ToD(b))); }
        public CvTuple TupleMax2(CvTuple t2) { return MapBinary(t2, (a, b) => Math.Max(CvTupleImplHelper.ToD(a), CvTupleImplHelper.ToD(b))); }

        public CvTuple TupleMult(CvTuple p2) { return MapBinary(p2, MultValues); }
        public CvTuple TupleOr(CvTuple t2) { return MapBinary(t2, (a, b) => (CvTupleImplHelper.ToI(a) != 0 || CvTupleImplHelper.ToI(b) != 0) ? 1 : 0); }
        public CvTuple TupleRad() { return MapUnary(o => CvTupleImplHelper.ToD(o) * Math.PI / 180.0); }

        public CvTuple TupleRegexpMatch(CvTuple expression)
        {
            string expr = expression != null ? expression.S : string.Empty;
            var re = new Regex(expr);
            object[] v = Values; var r = new List<object>();
            foreach (object o in v)
            {
                Match m = re.Match(CvTupleImplHelper.ToS(o));
                r.Add(m.Success ? m.Value : string.Empty);
            }
            return Make(r.ToArray());
        }
        public CvTuple TupleRegexpSelect(CvTuple expression)
        {
            string expr = expression != null ? expression.S : string.Empty;
            var re = new Regex(expr);
            object[] v = Values; var r = new List<object>();
            foreach (object o in v) if (re.IsMatch(CvTupleImplHelper.ToS(o))) r.Add(o);
            return Make(r.ToArray());
        }
        public CvTuple TupleRegexpTest(CvTuple expression)
        {
            string expr = expression != null ? expression.S : string.Empty;
            var re = new Regex(expr);
            object[] v = Values; var r = new List<object>();
            foreach (object o in v) r.Add(re.IsMatch(CvTupleImplHelper.ToS(o)) ? 1 : 0);
            return Make(r.ToArray());
        }
        public CvTuple TupleRegexpReplace(CvTuple expression, CvTuple replace)
        {
            string expr = expression != null ? expression.S : string.Empty;
            string rep = replace != null ? replace.S : string.Empty;
            var re = new Regex(expr);
            object[] v = Values; var r = new List<object>();
            foreach (object o in v) r.Add(re.Replace(CvTupleImplHelper.ToS(o), rep));
            return Make(r.ToArray());
        }

        public CvTuple TupleSelect(CvTuple index)
        {
            if (index == null) return Make(EmptyValues);
            int[] idx = IndicesFromTuple(index);
            object[] v = Values; var r = new List<object>();
            foreach (int i in idx)
            {
                int k = i < 0 ? v.Length + i : i;
                if (k < 0 || k >= v.Length) throw new OpenCvException();
                r.Add(v[k]);
            }
            return Make(r.ToArray());
        }
        public CvTuple TupleSelectRange(CvTuple leftindex, CvTuple rightindex)
        {
            int a = leftindex != null ? leftindex.I : 0, b = rightindex != null ? rightindex.I : -1;
            object[] v = Values; var r = new List<object>();
            for (int i = Math.Max(0, a); i <= Math.Min(b, v.Length - 1); i++) r.Add(v[i]);
            return Make(r.ToArray());
        }
        public CvTuple TupleFirstN(CvTuple n) { int k = n != null ? n.I : 0; object[] v = Values; var r = new object[Math.Min(k, v.Length)]; Array.Copy(v, r, r.Length); return Make(r); }
        public CvTuple TupleLastN(CvTuple n) { int k = n != null ? n.I : 0; object[] v = Values; k = Math.Min(k, v.Length); var r = new object[k]; Array.Copy(v, v.Length - k, r, 0, k); return Make(r); }
        public CvTuple TupleSelectMask(CvTuple mask)
        {
            object[] v = Values, m = mask != null ? mask.Values : EmptyValues;
            var r = new List<object>();
            for (int i = 0; i < v.Length; i++) { int mi = i < m.Length ? CvTupleImplHelper.ToI(m[i]) : 0; if (mi != 0) r.Add(v[i]); }
            return Make(r.ToArray());
        }
        public CvTuple TupleInsert(CvTuple index, CvTuple insertTuple)
        {
            int k = index != null ? index.I : 0;
            object[] v = Values; var r = new List<object>(v);
            if (insertTuple != null) r.InsertRange(Math.Max(0, Math.Min(k, r.Count)), insertTuple.Values);
            return Make(r.ToArray());
        }
        public CvTuple TupleRemove(CvTuple index)
        {
            int k = index != null ? index.I : 0;
            object[] v = Values; var r = new List<object>(v);
            if (k >= 0 && k < r.Count) r.RemoveAt(k);
            return Make(r.ToArray());
        }
        public CvTuple TupleReplace(CvTuple index, CvTuple replaceTuple)
        {
            int k = index != null ? index.I : 0;
            object[] v = Values; var r = (object[])v.Clone();
            if (replaceTuple != null && k >= 0 && k < r.Length) r[k] = replaceTuple.Values.Length > 0 ? replaceTuple.Values[0] : null;
            return Make(r);
        }

        public CvTuple TupleSin() { return MapUnary(o => Math.Sin(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleSort()
        {
            object[] v = Values; var r = (object[])v.Clone();
            Array.Sort(r, (x, y) => CvTupleImplHelper.ToD(x).CompareTo(CvTupleImplHelper.ToD(y)));
            return Make(r);
        }
        public CvTuple TupleSortIndex()
        {
            object[] v = Values;
            var idx = new int[v.Length]; for (int i = 0; i < v.Length; i++) idx[i] = i;
            Array.Sort(idx, (a, b) => CvTupleImplHelper.ToD(v[a]).CompareTo(CvTupleImplHelper.ToD(v[b])));
            return Make(ToObjectArray(idx));
        }

        public CvTuple TupleSplit(CvTuple separator)
        {
            string sep = separator != null ? separator.S : string.Empty;
            object[] v = Values; var r = new List<object>();
            foreach (object o in v)
                foreach (string part in CvTupleImplHelper.ToS(o).Split(new[] { sep }, StringSplitOptions.None)) r.Add(part);
            return Make(r.ToArray());
        }
        public CvTuple TupleSubstr(CvTuple position1, CvTuple position2)
        {
            // 原版 语义：取 [Position1, Position2] 闭区间子串；Position1 越界时该元素不产生结果。
            int a = position1 != null && position1.Length > 0 ? position1.I : 0;
            int b = position2 != null && position2.Length > 0 ? position2.I : 0;
            object[] v = Values; var r = new List<object>();
            foreach (object o in v)
            {
                string s = CvTupleImplHelper.ToS(o);
                if (a < 0 || a >= s.Length) continue;          // 越界 -> 不返回元素
                int end = Math.Min(b, s.Length - 1);
                if (end < a) continue;
                r.Add(s.Substring(a, end - a + 1));
            }
            return Make(r.ToArray());
        }

        public CvTuple TupleUnion(CvTuple t2) { return TupleConcat(t2).TupleUniq(); }
        public CvTuple TupleUniq()
        {
            object[] v = Values; var r = new List<object>();
            foreach (object o in v)
            {
                bool found = false;
                foreach (object x in r) if (Compare(x, o, 0)) { found = true; break; }
                if (!found) r.Add(o);
            }
            return Make(r.ToArray());
        }
        public CvTuple TupleIntersection(CvTuple t2)
        {
            object[] v = Values, w = t2 != null ? t2.Values : EmptyValues; var r = new List<object>();
            foreach (object o in v) { bool f = false; foreach (object x in w) if (Compare(x, o, 0)) { f = true; break; } if (f) r.Add(o); }
            return Make(r.ToArray());
        }
        public CvTuple TupleDifference(CvTuple t2)
        {
            object[] v = Values, w = t2 != null ? t2.Values : EmptyValues; var r = new List<object>();
            foreach (object o in v) { bool f = false; foreach (object x in w) if (Compare(x, o, 0)) { f = true; break; } if (!f) r.Add(o); }
            return Make(r.ToArray());
        }
        public CvTuple TupleSymmdiff(CvTuple t2)
        {
            if (t2 == null) return Clone();
            return TupleDifference(t2).TupleConcat(t2.TupleDifference(this));
        }

        public CvTuple TupleSqrt() { return MapUnary(o => Math.Sqrt(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleExp() { return MapUnary(o => Math.Exp(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleLog() { return MapUnary(o => Math.Log(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleLog10() { return MapUnary(o => Math.Log10(CvTupleImplHelper.ToD(o))); }
        public CvTuple TuplePow(CvTuple t2) { return MapBinary(t2, (a, b) => Math.Pow(CvTupleImplHelper.ToD(a), CvTupleImplHelper.ToD(b))); }
        public CvTuple TupleCeil() { return MapUnary(o => Math.Ceiling(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleFloor() { return MapUnary(o => Math.Floor(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleRound() { return MapUnary(o => Math.Round(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleReal() { return MapUnary(o => CvTupleImplHelper.ToD(o)); }
        public CvTuple TupleFabs() { return MapUnary(o => Math.Abs(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleTan() { return MapUnary(o => Math.Tan(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleAtan() { return MapUnary(o => Math.Atan(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleAtan2(CvTuple x) { return MapBinary(x, (a, b) => Math.Atan2(CvTupleImplHelper.ToD(a), CvTupleImplHelper.ToD(b))); }
        public CvTuple TupleSinh() { return MapUnary(o => Math.Sinh(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleCosh() { return MapUnary(o => Math.Cosh(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleTanh() { return MapUnary(o => Math.Tanh(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleNeg() { return MapUnary(o => -CvTupleImplHelper.ToD(o)); }
        public CvTuple TupleDiv(CvTuple q2) { return MapBinary(q2, DivValues); }
        public CvTuple TupleMod(CvTuple t2) { return MapBinary(t2, (a, b) => CvTupleImplHelper.ToI(a) % CvTupleImplHelper.ToI(b)); }
        public CvTuple TupleFmod(CvTuple t2) { return MapBinary(t2, (a, b) => CvTupleImplHelper.ToD(a) % CvTupleImplHelper.ToD(b)); }
        public CvTuple TupleLdexp(CvTuple t2) { return MapBinary(t2, (a, b) => CvTupleImplHelper.ToD(a) * Math.Pow(2, CvTupleImplHelper.ToD(b))); }
        public CvTuple TupleCumul()
        {
            object[] v = Values; var r = new object[v.Length]; double s = 0;
            for (int i = 0; i < v.Length; i++) { s += CvTupleImplHelper.ToD(v[i]); r[i] = s; }
            return Make(r);
        }
        public CvTuple TupleDeviation()
        {
            object[] v = Values; if (v.Length == 0) return Make(EmptyValues);
            double mean = CvTupleImplHelper.ToD(Values.Length > 0 ? TupleMean().Values[0] : 0), s = 0;
            foreach (object o in v) { double d = CvTupleImplHelper.ToD(o) - mean; s += d * d; }
            return Make(new object[] { Math.Sqrt(s / v.Length) });
        }
        public CvTuple TupleSgn() { return MapUnary(o => { double d = CvTupleImplHelper.ToD(o); return d > 0 ? 1 : (d < 0 ? -1 : 0); }); }
        public CvTuple TupleInverse() { return MapUnary(o => 1.0 / CvTupleImplHelper.ToD(o)); }
        public CvTuple TupleSelectRank(CvTuple rankIndex)
        {
            object[] sorted = TupleSort().Values;
            int k = rankIndex != null ? rankIndex.I : 0;
            if (k < 0 || k >= sorted.Length) throw new OpenCvException();
            return Make(new object[] { sorted[k] });
        }
        public CvTuple TupleLastNIndex(CvTuple index) { return TupleLastN(index); }

        public CvTuple TupleStrlen() { return MapUnary(o => CvTupleImplHelper.ToS(o).Length); }
        public CvTuple TupleString(CvTuple format)
        {
            string f = format != null ? format.S : string.Empty;
            return MapUnary(o => string.Format(CultureInfo.InvariantCulture, string.IsNullOrEmpty(f) ? "{0}" : f, o));
        }
        public CvTuple TupleNumber() { return MapUnary(o => CvTupleImplHelper.ToD(o)); }
        public CvTuple TupleIsNumber() { return MapUnary(o => IsNumber(o) ? 1 : 0); }
        public CvTuple TupleOrd() { return MapUnary(o => { string s = CvTupleImplHelper.ToS(o); return s.Length > 0 ? (int)s[0] : 0; }); }
        public CvTuple TupleChr() { return MapUnary(o => ((char)CvTupleImplHelper.ToI(o)).ToString()); }
        public CvTuple TupleOrds() { return MapUnary(o => { var sb = new StringBuilder(); foreach (char c in CvTupleImplHelper.ToS(o)) sb.Append((int)c).Append(' '); return sb.ToString().TrimEnd(); }); }
        public CvTuple TupleChrt() { return MapUnary(o => { var sb = new StringBuilder(); foreach (char c in CvTupleImplHelper.ToS(o)) sb.Append(c); return sb.ToString(); }); }
        public CvTuple TupleStrchr(CvTuple toFind) { string c = toFind != null ? toFind.S : string.Empty; return MapUnary(o => { string s = CvTupleImplHelper.ToS(o); int k = c.Length > 0 ? s.IndexOf(c[0]) : -1; return k; }); }
        public CvTuple TupleStrrchr(CvTuple toFind) { string c = toFind != null ? toFind.S : string.Empty; return MapUnary(o => { string s = CvTupleImplHelper.ToS(o); int k = c.Length > 0 ? s.LastIndexOf(c[0]) : -1; return k; }); }
        public CvTuple TupleStrstr(CvTuple toFind) { string c = toFind != null ? toFind.S : string.Empty; return MapUnary(o => CvTupleImplHelper.ToS(o).IndexOf(c)); }
        public CvTuple TupleStrrstr(CvTuple toFind) { string c = toFind != null ? toFind.S : string.Empty; return MapUnary(o => CvTupleImplHelper.ToS(o).LastIndexOf(c)); }
        public CvTuple TupleStrFirstN(CvTuple position) { int k = position != null ? position.I : 0; return MapUnary(o => { string s = CvTupleImplHelper.ToS(o); return s.Length >= k ? s.Substring(0, Math.Max(0, k)) : s; }); }
        public CvTuple TupleStrLastN(CvTuple position) { int k = position != null ? position.I : 0; return MapUnary(o => { string s = CvTupleImplHelper.ToS(o); return s.Length >= k ? s.Substring(Math.Max(0, s.Length - k)) : s; }); }
        public CvTuple TupleStrBitSelect(CvTuple index)
        {
            int[] idx = IndicesFromTuple(index); object[] v = Values; var r = new List<object>();
            foreach (object o in v) { string s = CvTupleImplHelper.ToS(o); foreach (int i in idx) if (i >= 0 && i < s.Length) r.Add(((int)s[i]).ToString(CultureInfo.InvariantCulture)); }
            return Make(r.ToArray());
        }
        public CvTuple TupleEqualElem(CvTuple t2) { return TupleEqual(t2); }
        public CvTuple TupleNotEqualElem(CvTuple t2) { return TupleNotEqual(t2); }
        public CvTuple TupleGreaterElem(CvTuple t2) { return TupleGreater(t2); }
        public CvTuple TupleGreaterEqualElem(CvTuple t2) { return TupleGreaterEqual(t2); }
        public CvTuple TupleLessElem(CvTuple t2) { return TupleLess(t2); }
        public CvTuple TupleLessEqualElem(CvTuple t2) { return TupleLessEqual(t2); }
        public CvTuple TupleNot() { return MapUnary(o => CvTupleImplHelper.ToI(o) == 0 ? 1 : 0); }
        public CvTuple TupleXor(CvTuple t2) { return MapBinary(t2, (a, b) => (CvTupleImplHelper.ToI(a) != 0) ^ (CvTupleImplHelper.ToI(b) != 0) ? 1 : 0); }
        public CvTuple TupleBnot() { return MapUnary(o => unchecked(~CvTupleImplHelper.ToI(o))); }
        public CvTuple TupleBxor(CvTuple t2) { return MapBinary(t2, (a, b) => unchecked(CvTupleImplHelper.ToI(a) ^ CvTupleImplHelper.ToI(b))); }
        public CvTuple TupleBand(CvTuple t2) { return MapBinary(t2, (a, b) => unchecked(CvTupleImplHelper.ToI(a) & CvTupleImplHelper.ToI(b))); }
        public CvTuple TupleLsh(CvTuple shift) { return MapBinary(shift, (a, b) => unchecked(CvTupleImplHelper.ToI(a) << CvTupleImplHelper.ToI(b))); }
        public CvTuple TupleRsh(CvTuple shift) { return MapBinary(shift, (a, b) => unchecked(CvTupleImplHelper.ToI(a) >> CvTupleImplHelper.ToI(b))); }
        public CvTuple TupleTypeElem() { return MapUnary(o => (int)CvTupleImplHelper.GetTupleType(new object[] { o })); }
        public CvTuple TupleIsInt() { return Make(new object[] { Type == CvTupleType.INTEGER || Type == CvTupleType.LONG ? 1 : 0 }); }
        public CvTuple TupleIsReal() { return Make(new object[] { Type == CvTupleType.DOUBLE ? 1 : 0 }); }
        public CvTuple TupleIsString() { return Make(new object[] { Type == CvTupleType.STRING ? 1 : 0 }); }
        public CvTuple TupleIsMixed() { return Make(new object[] { Type == CvTupleType.MIXED ? 1 : 0 }); }
        public CvTuple TupleIsIntElem() { return MapUnary(o => (o is int || o is long) ? 1 : 0); }
        public CvTuple TupleIsRealElem() { return MapUnary(o => (o is double || o is float) ? 1 : 0); }
        public CvTuple TupleIsStringElem() { return MapUnary(o => (o is string) ? 1 : 0); }
        public CvTuple TupleIsHandle() { return Make(new object[] { Type == CvTupleType.HANDLE ? 1 : 0 }); }
        public CvTuple TupleIsHandleElem() { return MapUnary(o => (o is CvHandle) ? 1 : 0); }
        public CvTuple TupleIsSerializable() { return Make(new object[] { 1 }); }
        public CvTuple TupleIsSerializableElem() { return MapUnary(o => 1); }
        public CvTuple TupleIsValidHandle() { return MapUnary(o => (o is CvHandle) ? 1 : 0); }
        public CvTuple TupleSemType() { return MapUnary(o => CvTupleImplHelper.ToS(o).Length); }
        public CvTuple TupleSemTypeElem() { return TupleSemType(); }
        public CvTuple TupleType() { return Make(new object[] { (int)Type }); }
        public CvTuple TupleHistoRange(CvTuple min, CvTuple max, CvTuple numBins, out CvTuple binSize)
        {
            double mn = min != null ? min.D : 0, mx = max != null ? max.D : 1, nb = numBins != null ? numBins.D : 10;
            if (nb <= 0) nb = 10;
            var bins = new int[(int)nb];
            foreach (object o in Values) { double d = CvTupleImplHelper.ToD(o); int k = (int)((d - mn) / (mx - mn) * nb); if (k >= 0 && k < bins.Length) bins[k]++; }
            binSize = Make(new object[] { (mx - mn) / nb });
            return Make(ToObjectArray(bins));
        }
        public static CvTuple TupleRand(CvTuple length)
        {
            int n = length != null ? length.I : 0; var r = new object[n]; var rand = new Random();
            for (int i = 0; i < n; i++) r[i] = rand.NextDouble();
            return Make(r);
        }
        public void ClearHandle() { object[] v = Values; for (int i = 0; i < v.Length; i++) if (v[i] is CvHandle) v[i] = null; SetValues(v); }
        public CvTuple TupleAcosh() { return MapUnary(o => Math.Log(CvTupleImplHelper.ToD(o) + Math.Sqrt(CvTupleImplHelper.ToD(o) * CvTupleImplHelper.ToD(o) - 1))); }
        public CvTuple TupleAsinh() { return MapUnary(o => Math.Log(CvTupleImplHelper.ToD(o) + Math.Sqrt(CvTupleImplHelper.ToD(o) * CvTupleImplHelper.ToD(o) + 1))); }
        public CvTuple TupleAtanh() { return MapUnary(o => 0.5 * Math.Log((1 + CvTupleImplHelper.ToD(o)) / (1 - CvTupleImplHelper.ToD(o)))); }
        public CvTuple TupleCbrt() { return MapUnary(o => Math.Pow(CvTupleImplHelper.ToD(o), 1.0 / 3.0)); }
        public CvTuple TupleErf() { return MapUnary(o => Erf(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleErfc() { return MapUnary(o => 1.0 - Erf(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleExp10() { return MapUnary(o => Math.Pow(10, CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleExp2() { return MapUnary(o => Math.Pow(2, CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleHypot(CvTuple t2) { return MapBinary(t2, (a, b) => Math.Sqrt(CvTupleImplHelper.ToD(a) * CvTupleImplHelper.ToD(a) + CvTupleImplHelper.ToD(b) * CvTupleImplHelper.ToD(b))); }
        public CvTuple TupleLgamma() { return MapUnary(o => Math.Log(Math.Abs(Gamma(CvTupleImplHelper.ToD(o))))); }
        public CvTuple TupleLog2() { return MapUnary(o => Math.Log(CvTupleImplHelper.ToD(o), 2)); }
        public CvTuple TupleTgamma() { return MapUnary(o => Gamma(CvTupleImplHelper.ToD(o))); }
        public CvTuple TupleEnvironment() { return Make(EmptyValues); }

        private static double Erf(double x)
        {
            // Abramowitz & Stegun 7.1.26 approximation
            double t = 1.0 / (1.0 + 0.3275911 * Math.Abs(x));
            double y = 1.0 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-x * x);
            return x >= 0 ? y : -y;
        }
        private static double Gamma(double z)
        {
            if (z < 0.5) return Math.PI / (Math.Sin(Math.PI * z) * Gamma(1 - z));
            z -= 1;
            double x = 0.99999999999980993;
            double[] c = { 676.5203681218851, -1259.1392167224028, 771.32342877765313,
                           -176.61502916214059, 12.507343278686905, -0.13857109526572012,
                           9.9843695780195716e-6, 1.5056327351493116e-7 };
            for (int i = 0; i < c.Length; i++) x += c[i] / (z + i + 1);
            double t = z + c.Length - 0.5;
            return Math.Sqrt(2 * Math.PI) * Math.Pow(t, z + 0.5) * Math.Exp(-t) * x;
        }

        public bool Continue(CvTuple finalValue, CvTuple increment)
        {
            double d = D, f = finalValue != null ? finalValue.D : 0;
            return increment != null && increment.D >= 0 ? d <= f : d >= f;
        }

        // ================================================================
        // Implicit conversions: primitive -> CvTuple
        // ================================================================
        public static implicit operator CvTuple(bool v) { return new CvTuple(v); }
        public static implicit operator CvTuple(int v) { return new CvTuple(v); }
        public static implicit operator CvTuple(long v) { return new CvTuple(v); }
        public static implicit operator CvTuple(float v) { return new CvTuple(v); }
        public static implicit operator CvTuple(double v) { return new CvTuple(v); }
        public static implicit operator CvTuple(string v) { return new CvTuple(v); }
        public static implicit operator CvTuple(IntPtr v) { return new CvTuple(v); }
        public static implicit operator CvTuple(int[] v) { return new CvTuple(v); }
        public static implicit operator CvTuple(long[] v) { return new CvTuple(v); }
        public static implicit operator CvTuple(double[] v) { return new CvTuple(v); }
        public static implicit operator CvTuple(float[] v) { return new CvTuple(v); }
        public static implicit operator CvTuple(string[] v) { return new CvTuple(v); }
        public static implicit operator CvTuple(CvHandle v) { return new CvTuple(v); }
        public static implicit operator CvTuple(CvHandle[] v) { return new CvTuple(v); }
        public static implicit operator CvTuple(object[] v) { return new CvTuple(v); }
        public static implicit operator CvTuple(IntPtr[] v) { return new CvTuple(v); }
        public static implicit operator CvTuple(CvTuple[] v) { return new CvTuple(v); }
        public static implicit operator CvTuple(CvTupleElements e) { return ElementsToTuple(e); }

        // ================================================================
        // Implicit conversions: CvTuple -> primitive
        // ================================================================
        public static implicit operator bool(CvTuple t) { return t != null && t.D != 0; }
        public static implicit operator int(CvTuple t) { return t == null ? 0 : t.I; }
        public static implicit operator long(CvTuple t) { return t == null ? 0 : t.L; }
        public static implicit operator double(CvTuple t) { return t == null ? 0 : t.D; }
        public static implicit operator string(CvTuple t) { return t == null ? null : t.S; }
        public static implicit operator IntPtr(CvTuple t) { return t == null ? IntPtr.Zero : t.IP; }
        public static implicit operator int[](CvTuple t) { return t == null ? new int[0] : t.IArr; }
        public static implicit operator long[](CvTuple t) { return t == null ? new long[0] : t.LArr; }
        public static implicit operator double[](CvTuple t) { return t == null ? new double[0] : t.DArr; }
        public static implicit operator string[](CvTuple t) { return t == null ? new string[0] : t.SArr; }
        public static implicit operator CvHandle[](CvTuple t) { return t == null ? new CvHandle[0] : t.CvArr; }
        public static implicit operator IntPtr[](CvTuple t)
        {
            if (t == null) return new IntPtr[0];
            object[] v = t.Values; var r = new IntPtr[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = new IntPtr(CvTupleImplHelper.ToL(v[i]));
            return r;
        }

        // ================================================================
        // Operators
        // ================================================================
        public static CvTuple operator +(CvTuple a, CvTuple b) { return new CvTuple(a).TupleAdd(b); }
        public static CvTuple operator -(CvTuple a, CvTuple b) { return new CvTuple(a).TupleSub(b); }
        public static CvTuple operator *(CvTuple a, CvTuple b) { return new CvTuple(a).TupleMult(b); }
        public static CvTuple operator /(CvTuple a, CvTuple b) { return new CvTuple(a).TupleDiv(b); }
        public static CvTuple operator %(CvTuple a, CvTuple b) { return new CvTuple(a).TupleMod(b); }
        public static CvTuple operator &(CvTuple a, CvTuple b) { return new CvTuple(a).TupleBand(b); }
        public static CvTuple operator |(CvTuple a, CvTuple b) { return new CvTuple(a).TupleBor(b); }
        public static CvTuple operator ^(CvTuple a, CvTuple b) { return new CvTuple(a).TupleBxor(b); }
        public static CvTuple operator <<(CvTuple a, int shift) { return new CvTuple(a).TupleLsh(shift); }
        public static CvTuple operator >>(CvTuple a, int shift) { return new CvTuple(a).TupleRsh(shift); }
        public static CvTuple operator -(CvTuple a) { return new CvTuple(a).TupleNeg(); }
        public static bool operator !(CvTuple a) { return a == null || a.D == 0; }
        public static bool operator true(CvTuple a) { return a != null && a.D != 0; }
        public static bool operator false(CvTuple a) { return a == null || a.D == 0; }

        public static bool operator ==(CvTuple a, CvTuple b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (ReferenceEquals(a, null) || ReferenceEquals(b, null)) return false;
            if (a.Values.Length == 0 || b.Values.Length == 0) return a.Values.Length == b.Values.Length;
            return Compare(a.Values[0], b.Values[0], 0);
        }
        public static bool operator !=(CvTuple a, CvTuple b) { return !(a == b); }
        public static bool operator >(CvTuple a, CvTuple b) { return a != null && b != null && a.Values.Length > 0 && b.Values.Length > 0 && Compare(a.Values[0], b.Values[0], 2); }
        public static bool operator <(CvTuple a, CvTuple b) { return a != null && b != null && a.Values.Length > 0 && b.Values.Length > 0 && Compare(a.Values[0], b.Values[0], 4); }
        public static bool operator >=(CvTuple a, CvTuple b) { return a != null && b != null && a.Values.Length > 0 && b.Values.Length > 0 && Compare(a.Values[0], b.Values[0], 3); }
        public static bool operator <=(CvTuple a, CvTuple b) { return a != null && b != null && a.Values.Length > 0 && b.Values.Length > 0 && Compare(a.Values[0], b.Values[0], 5); }

        public override bool Equals(object obj)
        {
            var h = obj as CvTuple;
            return h != null && this == h;
        }
        public override int GetHashCode() { return Values.Length > 0 ? CvTupleImplHelper.ToI(Values[0]) : 0; }
    }
}
