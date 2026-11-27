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
    public class CvDevDisposeHelper : IDisposable
    {
        private System.Collections.Generic.List<System.IDisposable> mDisposables;

        public CvDevDisposeHelper()
        {
            mDisposables = new List<IDisposable>();
        }

        public System.IDisposable Add(System.IDisposable disposable)
        {
            if (disposable != null) mDisposables.Add(disposable);
            return disposable;
        }

        public OpenCvDotNet.CvObject Add(OpenCvDotNet.CvObject disposable)
        {
            if (disposable != null) mDisposables.Add(disposable);
            return disposable;
        }

        public OpenCvDotNet.CvTuple Add(OpenCvDotNet.CvTuple disposable)
        {
            if (disposable != null) mDisposables.Add(disposable);
            return disposable;
        }

        public System.IDisposable Take(System.IDisposable disposable)
        {
            if (disposable != null) mDisposables.Remove(disposable);
            return disposable;
        }

        public OpenCvDotNet.CvObject Take(OpenCvDotNet.CvObject disposable)
        {
            if (disposable != null) mDisposables.Remove(disposable);
            return disposable;
        }

        public OpenCvDotNet.CvTuple Take(OpenCvDotNet.CvTuple disposable)
        {
            if (disposable != null) mDisposables.Remove(disposable);
            return disposable;
        }

        internal void DisposeAll()
        {
            if (mDisposables == null) return;
            for (int k = mDisposables.Count - 1; k >= 0; k--)
            {
                try { if (mDisposables[k] != null) mDisposables[k].Dispose(); } catch { }
            }
            mDisposables.Clear();
        }

        public void Dispose()
        {
            DisposeAll();
        }
    }
}
