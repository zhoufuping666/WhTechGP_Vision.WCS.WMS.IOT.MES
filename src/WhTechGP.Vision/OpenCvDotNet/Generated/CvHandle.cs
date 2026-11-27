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
    public class CvHandle : CvHandleBase
    {
        public CvHandle() { }
        public CvHandle(System.IntPtr handle) { this.Handle = handle; }
        public CvHandle(OpenCvDotNet.CvHandle handle)
        {
            if (handle != null) this.Handle = handle.Handle;
        }
        public CvHandle(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context) { }

        public OpenCvDotNet.CvHandle Clone()
        {
            CvHandle result = new CvHandle();
            result.Handle = this.Handle;
            return result;
        }

        public static OpenCvDotNet.CvHandle Deserialize(System.IO.Stream stream)
        {
            // TODO: legacy handle serialization is not reproduced.
            return new CvHandle();
        }

        public void Serialize(System.IO.Stream stream)
        {
            // TODO: legacy handle serialization is not reproduced.
        }
    }
}
