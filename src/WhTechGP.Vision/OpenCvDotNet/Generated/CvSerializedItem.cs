// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    [Serializable]
    public class CvSerializedItem : CvHandle, ISerializable
    {
        internal byte[] Data;

        public CvSerializedItem() { }
        public CvSerializedItem(System.IntPtr handle) : base(handle) { }
        public CvSerializedItem(OpenCvDotNet.CvHandle handle) : base(handle) { }
        public CvSerializedItem(System.IntPtr pointer, System.Int32 size, System.String copy)
        {
            if (pointer != IntPtr.Zero && size > 0)
            {
                Data = new byte[size];
                Marshal.Copy(pointer, Data, 0, size);
            }
        }
        public CvSerializedItem(System.Byte[] data)
        {
            Data = data;
        }

        public CvSerializedItem(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
        {
            Data = CvSer.Get(info);
        }

        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
            CvSer.Add(info, Data);
        }

        public static implicit operator byte[] (CvSerializedItem item)
        {
            return item == null ? null : item.Data;
        }

        public byte[] GetData() { return Data; }
    }
}
