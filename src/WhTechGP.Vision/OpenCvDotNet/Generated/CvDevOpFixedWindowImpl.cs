// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: CvDev display callback keeping track of the active window.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class CvDevOpFixedWindowImpl
    {
        private OpenCvDotNet.CvTuple activeID;
        private bool disposed;

        public CvDevOpFixedWindowImpl(OpenCvDotNet.CvTuple windowID)
        {
            activeID = windowID;
        }

        public CvDevOpFixedWindowImpl(OpenCvDotNet.CvWindow window)
        {
            activeID = window == null ? new CvTuple() : new CvTuple(window.Handle);
        }

        /// <summary>The currently selected CvDev window handle.</summary>
        internal CvTuple ActiveWindow { get { return activeID; } }

        public void Dispose()
        {
            disposed = true;
            activeID = new CvTuple();
        }

        internal bool IsDisposed { get { return disposed; } }
    }
}
