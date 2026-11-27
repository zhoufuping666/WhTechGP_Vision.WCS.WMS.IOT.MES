// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    [Serializable]
    public class CvXLD : CvObject
    {
        public CvXLD() { _objClass = "xld"; }
        public CvXLD(System.IntPtr key) { _objClass = "xld"; this.Key = key; }
        public CvXLD(System.IntPtr key, System.Boolean copy) { _objClass = "xld"; this.Key = key; }
        public CvXLD(OpenCvDotNet.CvObject obj)
        {
            _objClass = "xld";
            CopyFrom(obj);
            _objClass = "xld";
        }
        public CvXLD(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
        {
            _objClass = "xld";
            byte[] payload = CvSer.Get(info);
            if (payload != null && payload.Length > 0) CvSer.ReadPayload(payload, this);
        }

        public OpenCvDotNet.CvXLD this[OpenCvDotNet.CvTuple index]
        {
            get
            {
                int i = IndexFromTuple(index);
                CvXLD result = new CvXLD();
                if (_items.Count > 0)
                {
                    if (i >= 1 && i <= _items.Count) result.CopyFrom(_items[i - 1]);
                }
                else if (i == 1 && IsInitialized()) result.CopyFrom(this);
                return result;
            }
            set { /* index assignment is not supported (safe no-op) */ }
        }

        public OpenCvDotNet.CvXLD Clone()
        {
            CvXLD result = new CvXLD();
            result.CopyFrom(this);
            return result;
        }

        public OpenCvDotNet.CvXLD ConcatObj(OpenCvDotNet.CvXLD objects2)
        {
            CvXLD result = new CvXLD();
            result.CopyFrom(this);
            if (objects2 != null)
            {
                foreach (SharedMat sm in objects2._mats)
                {
                    if (sm == null) continue;
                    sm.AddRef();
                    result._mats.Add(sm);
                }
                foreach (List<OpenCvSharp.Point2d> contour in objects2._contours)
                    result._contours.Add(new List<OpenCvSharp.Point2d>(contour));
                foreach (CvObject item in objects2._items) result._items.Add(item);
            }
            return result;
        }

        public static OpenCvDotNet.CvXLD Deserialize(System.IO.Stream stream)
        {
            CvXLD xld = new CvXLD();
            if (stream == null) return xld;
            try
            {
                using (var br = new System.IO.BinaryReader(stream, System.Text.Encoding.UTF8, true))
                    CvSer.ReadObject(br, xld);
            }
            catch { }
            return xld;
        }

        public void Serialize(System.IO.Stream stream)
        {
            if (stream == null) return;
            using (var bw = new System.IO.BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                CvSer.WriteObject(bw, this);
        }

        // 与原版 原版 对齐的无参 Serialize()/Deserialize(CvSerializedItem)
        public OpenCvDotNet.CvSerializedItem Serialize()
        {
            using (var ms = new System.IO.MemoryStream())
            {
                Serialize(ms);
                return new CvSerializedItem(ms.ToArray());
            }
        }

        public void Deserialize(OpenCvDotNet.CvSerializedItem serializedItem)
        {
            if (serializedItem == null) return;
            byte[] data = serializedItem.GetData();
            if (data != null && data.Length > 0) CvSer.ReadPayload(data, this);
        }
    }
}
