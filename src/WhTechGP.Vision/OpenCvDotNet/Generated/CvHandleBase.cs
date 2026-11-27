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
    public class CvHandleBase : IDisposable
    {
        private System.IntPtr UNDEF;
        private OpenCvDotNet.CvHandle CvNULL;
        private System.IntPtr mHandle;
        private System.Boolean suppressedFinalization;

        internal bool IsDisposedFlag;

        public CvHandleBase() { }

        ~CvHandleBase()
        {
            Dispose(false);
        }

        public System.IntPtr Handle
        {
            get { return mHandle; }
            set { mHandle = value; }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            IsDisposedFlag = true;
            mHandle = IntPtr.Zero;
        }

        public System.Boolean IsInitialized()
        {
            return !IsDisposedFlag && mHandle != IntPtr.Zero;
        }

        public override System.String ToString()
        {
            return mHandle == IntPtr.Zero ? string.Empty : mHandle.ToString();
        }
    }
}
