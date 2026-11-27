// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: 3D pose (translation + rotation) stored as a 7 element tuple.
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
    public class CvPose : CvData, ISerializable
    {
        // 原版 pose format: [TransX, TransY, TransZ, RotX, RotY, RotZ, Representation]
        private readonly double[] p = new double[7];

        /// <summary>
        /// 位姿的元组视图。原版 原版 的 CvPose 即 CvTuple 的 7 元素视图，
        /// 这里以 p 为唯一真源，并同步基类 CvData.RawData 以兼容两种访问方式。
        /// </summary>
        public new CvTuple RawData
        {
            get
            {
                CvTuple t = new CvTuple(p);
                base.RawData = t;
                return t;
            }
            set
            {
                double[] v = CvCompatUtil.ToDoubles(value);
                for (int i = 0; i < 7; i++) p[i] = i < v.Length ? v[i] : 0;
                base.RawData = new CvTuple(p);
            }
        }

        public CvPose()
        {
            p[6] = 0; // default 'gba' representation id
        }

        public CvPose(CvPose other) : this(other == null ? new CvTuple() : other.RawData) { }

        public static implicit operator CvTuple(CvPose pose)
        {
            return pose == null ? new CvTuple() : pose.RawData;
        }
        public CvPose(CvTuple tuple)
        {
            double[] v = CvCompatUtil.ToDoubles(tuple);
            for (int i = 0; i < 7; i++) p[i] = i < v.Length ? v[i] : 0;
        }

        public CvPose(double transX, double transY, double transZ,
            double rotX, double rotY, double rotZ,
            string orderOfTransform, string orderOfRotation, string viewOfTransform)
        {
            p[0] = transX; p[1] = transY; p[2] = transZ;
            p[3] = rotX; p[4] = rotY; p[5] = rotZ;
            // Representation code compatible with common 原版 conventions ('gba' = 0).
            p[6] = 0;
        }

        public CvPose(SerializationInfo info, StreamingContext context)
        {
            try
            {
                double[] v = CvSer.GetDoubles(info, "pose");
                if (v != null) for (int i = 0; i < 7 && i < v.Length; i++) p[i] = v[i];
            }
            catch { }
        }

        public CvPose Clone()
        {
            CvPose pose = new CvPose();
            Array.Copy(p, pose.p, 7);
            return pose;
        }

        public static CvPose Deserialize(Stream stream)
        {
            CvPose pose = new CvPose();
            if (stream == null) return pose;
            try
            {
                using (BinaryReader br = new BinaryReader(stream, Encoding.UTF8, true))
                    for (int i = 0; i < 7; i++) pose.p[i] = br.ReadDouble();
            }
            catch { }
            return pose;
        }

        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
            CvSer.AddDoubles(info, (double[])p.Clone());
        }

        public void Serialize(Stream stream)
        {
            if (stream == null) return;
            using (BinaryWriter bw = new BinaryWriter(stream, Encoding.UTF8, true))
                for (int i = 0; i < 7; i++) bw.Write(p[i]);
        }

        internal CvTuple ToTuple() { return CvCompatUtil.ToTuple(p); }
    }
}
