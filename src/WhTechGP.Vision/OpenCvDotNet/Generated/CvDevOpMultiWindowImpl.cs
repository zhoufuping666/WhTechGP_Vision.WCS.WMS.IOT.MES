// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: CvDev display callback supporting multiple windows.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class CvDevOpMultiWindowImpl : CvDevOpFixedWindowImpl
    {
        private OpenCvDotNet.CvTuple windowIDs;
        private OpenCvDotNet.CvTuple fixedIDs;
        private OpenCvDotNet.CvTuple fixedUsed;
        private bool disposed;

        public CvDevOpMultiWindowImpl(OpenCvDotNet.CvTuple[] windowIDs)
            : base(windowIDs != null && windowIDs.Length > 0 ? windowIDs[0] : new CvTuple())
        {
            List<IntPtr> ids = new List<IntPtr>();
            if (windowIDs != null)
                foreach (CvTuple t in windowIDs)
                    if (t != null) ids.Add(t.IP);
            this.windowIDs = new CvTuple(ids.ToArray());
            fixedIDs = new CvTuple();
            fixedUsed = new CvTuple(new double[ids.Count]);
        }

        public CvDevOpMultiWindowImpl(OpenCvDotNet.CvWindow[] windows)
            : base(windows != null && windows.Length > 0 ? new CvTuple(windows[0].Handle) : new CvTuple())
        {
            List<IntPtr> ids = new List<IntPtr>();
            if (windows != null)
                foreach (CvWindow w in windows)
                    if (w != null) ids.Add(w.Handle);
            windowIDs = new CvTuple(ids.ToArray());
            fixedIDs = new CvTuple();
            fixedUsed = new CvTuple(new double[ids.Count]);
        }

        public CvDevOpMultiWindowImpl()
            : base(new CvTuple())
        {
            windowIDs = new CvTuple();
            fixedIDs = new CvTuple();
            fixedUsed = new CvTuple();
        }

        public void Dispose()
        {
            disposed = true;
            windowIDs = new CvTuple();
            fixedIDs = new CvTuple();
            fixedUsed = new CvTuple();
        }

        internal CvTuple WindowIds { get { return windowIDs; } }
        internal bool IsDisposed { get { return disposed; } }
    }
}
