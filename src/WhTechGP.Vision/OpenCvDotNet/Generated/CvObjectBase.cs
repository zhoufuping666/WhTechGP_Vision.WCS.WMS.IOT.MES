// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation (OpenCV-backed 原版 compatibility layer).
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
    public class CvObjectBase : IDisposable
    {
        private System.IntPtr UNDEF;
        private System.IntPtr UNDEF2;
        private System.IntPtr key;
        private System.Boolean suppressedFinalization;

        internal bool IsDisposedFlag;

        public CvObjectBase() { }

        ~CvObjectBase()
        {
            Dispose(false);
        }

        public System.IntPtr Key
        {
            get { return key; }
            set { key = value; }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            IsDisposedFlag = true;
        }

        public virtual System.Boolean IsInitialized()
        {
            return !IsDisposedFlag && IsInitializedCore();
        }

        internal virtual bool IsInitializedCore()
        {
            return false;
        }

        internal void EnsureNotDisposed()
        {
            if (IsDisposedFlag)
                throw new ObjectDisposedException(GetType().FullName);
        }
    }
}
