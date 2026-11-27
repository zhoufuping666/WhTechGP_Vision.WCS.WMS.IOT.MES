// 兼容层序列化基础设施
// 原版 OpenCvDotNet 的所有 原版 图标对象/句柄类型都是 [Serializable] + ISerializable，
// .vm 方案文件用 BinaryFormatter 直接序列化这些对象；兼容层必须提供同样的契约，
// 否则打开方案文件时会抛 SerializationException（"is not marked as serializable"）。
//
// 注意：原版把图像/模型的二进制负载写成 原版 原生 blob，兼容层无法解析；
// 因此这里只保证「自己的格式能往返」以及「读到外来格式时不抛异常」。
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using OpenCvSharp;

namespace OpenCvDotNet
{
    internal static class CvSer
    {
        /// <summary>通用负载键名（兼容层自有格式）。</summary>
        internal const string Key = "hshim1";

        internal static void Add(SerializationInfo info, byte[] data)
        {
            if (info == null) return;
            info.AddValue(Key, data ?? new byte[0], typeof(byte[]));
        }

        internal static byte[] Get(SerializationInfo info)
        {
            if (info == null) return null;
            try
            {
                foreach (SerializationEntry e in info)
                    if (e.Name == Key && e.Value is byte[]) return (byte[])e.Value;
            }
            catch { }
            return null;
        }

        /// <summary>先取兼容层自有负载；取不到时回退到原版 原版 使用的键名（读不到就返回 null，不抛）。</summary>
        internal static byte[] GetAny(SerializationInfo info, string legacyKey)
        {
            byte[] payload = Get(info);
            if (payload != null && payload.Length > 0) return payload;
            if (info == null || string.IsNullOrEmpty(legacyKey)) return null;
            try
            {
                object v = info.GetValue(legacyKey, typeof(byte[]));
                return v as byte[];
            }
            catch { }
            return null;
        }

        internal static void AddDoubles(SerializationInfo info, double[] values)
        {
            if (info == null) return;
            info.AddValue(Key, values ?? new double[0], typeof(double[]));
        }

        internal static double[] GetDoubles(SerializationInfo info, string legacyKey)
        {
            if (info == null) return null;
            try
            {
                foreach (SerializationEntry e in info)
                    if (e.Name == Key && e.Value is double[]) return (double[])e.Value;
            }
            catch { }
            if (string.IsNullOrEmpty(legacyKey)) return null;
            try
            {
                object v = info.GetValue(legacyKey, typeof(double[]));
                return v as double[];
            }
            catch { }
            return null;
        }

        #region CvObject 家族（CvImage / CvRegion / CvXLD / CvObject）

        // 格式：
        //   int32 version=1, string objClass, int32 pixelSize
        //   int32 matCount, 每个: int32 rows, int32 cols, int32 type, byte[rows*cols*elemSize]
        //   int32 contourCount, 每个: int32 n, n*(double X, double Y)
        //   int32 itemCount, 每个: 递归同格式
        internal static void WriteObject(BinaryWriter bw, CvObject o)
        {
            if (o == null) { bw.Write(0); return; }
            bw.Write(1);
            bw.Write(o._objClass ?? "image");
            bw.Write(o._pixelSize);

            bw.Write(o._mats.Count);
            foreach (SharedMat sm in o._mats) WriteMat(bw, sm == null ? null : sm.Mat);

            bw.Write(o._contours.Count);
            foreach (List<Point2d> c in o._contours)
            {
                bw.Write(c == null ? 0 : c.Count);
                if (c != null)
                    foreach (Point2d p in c) { bw.Write(p.X); bw.Write(p.Y); }
            }

            bw.Write(o._items.Count);
            foreach (CvObject it in o._items) WriteObject(bw, it);
        }

        internal static void ReadObject(BinaryReader br, CvObject o)
        {            if (o == null || br == null) return;
            int version = br.ReadInt32();
            if (version <= 0) return;
            o._objClass = br.ReadString();
            o._pixelSize = br.ReadInt32();

            int mc = br.ReadInt32();
            for (int i = 0; i < mc; i++)
            {
                Mat m = ReadMat(br);
                if (m != null) o._mats.Add(new SharedMat(m));
            }

            int cc = br.ReadInt32();
            for (int i = 0; i < cc; i++)
            {
                int n = br.ReadInt32();
                var list = new List<Point2d>(n);
                for (int k = 0; k < n; k++)
                {
                    double x = br.ReadDouble(), y = br.ReadDouble();
                    list.Add(new Point2d(x, y));
                }
                o._contours.Add(list);
            }

            int ic = br.ReadInt32();
            for (int i = 0; i < ic; i++)
            {
                var item = new CvObject();
                ReadObject(br, item);
                o._items.Add(item);
            }
        }

        private static void WriteMat(BinaryWriter bw, Mat m)
        {
            if (m == null || m.Empty()) { bw.Write(0); bw.Write(0); bw.Write(0); return; }
            Mat src = m;
            bool temp = false;
            if (!src.IsContinuous()) { src = src.Clone(); temp = true; }
            try
            {
                bw.Write(src.Rows);
                bw.Write(src.Cols);
                bw.Write((int)src.Type());
                long bytes = (long)src.Rows * src.Cols * src.ElemSize();
                if (bytes <= 0 || bytes > int.MaxValue) return;
                byte[] buf = new byte[bytes];
                Marshal.Copy(src.Data, buf, 0, (int)bytes);
                bw.Write(buf);
            }
            finally
            {
                if (temp) src.Dispose();
            }
        }

        private static Mat ReadMat(BinaryReader br)
        {
            int rows = br.ReadInt32(), cols = br.ReadInt32(), type = br.ReadInt32();
            if (rows <= 0 || cols <= 0) return null;
            long bytes = (long)rows * cols;
            MatType mt = (MatType)type;
            int elem = ((int)mt & 4095) >> 3;
            if (elem <= 0) elem = 1;
            bytes *= elem;
            if (bytes <= 0 || bytes > int.MaxValue) return null;
            byte[] buf = br.ReadBytes((int)bytes);
            if (buf.Length != bytes) return null;
            Mat m = new Mat(rows, cols, mt);
            try
            {
                Marshal.Copy(buf, 0, m.Data, buf.Length);
            }
            catch
            {
                m.Dispose();
                return null;
            }
            return m;
        }

        #endregion

        #region 句柄/标量家族

        internal static void ReadPayload(byte[] payload, CvObject o)
        {
            if (payload == null || payload.Length == 0 || o == null) return;
            try
            {
                using (var ms = new MemoryStream(payload))
                using (var br = new BinaryReader(ms))
                    ReadObject(br, o);
            }
            catch { }
        }

        /// <summary>把类型自带的 Serialize(Stream) 输出打包成 byte[] 负载。</summary>
        internal static void AddFromSerialize(SerializationInfo info, Action<Stream> serialize)
        {
            if (info == null || serialize == null) return;
            using (var ms = new MemoryStream())
            {
                try { serialize(ms); }
                catch { }
                Add(info, ms.ToArray());
            }
        }

        #endregion
    }
}
