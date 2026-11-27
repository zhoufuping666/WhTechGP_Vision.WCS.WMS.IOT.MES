// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation (OpenCV-backed 原版 compatibility layer).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;
using OpenCvSharp;

namespace OpenCvDotNet
{
    /// <summary>
    /// Reference-counted holder for an unmanaged OpenCV Mat. Prevents double-dispose
    /// when the same image data is shared between several CvObject instances.
    /// </summary>
    internal sealed class SharedMat
    {
        internal Mat Mat;
        private int _refs;

        internal SharedMat(Mat mat)
        {
            Mat = mat;
            _refs = 1;
        }

        internal void AddRef() { _refs++; }

        internal void Release()
        {
            if (--_refs > 0) return;
            if (Mat != null)
            {
                Mat.Dispose();
                Mat = null;
            }
        }
    }

    [Serializable]
    public class CvObject : CvObjectBase, ISerializable
    {
        // Shared data storage. Derived classes interpret it as follows:
        //   CvImage   -> one Mat per channel (single-channel Mats)
        //   CvRegion  -> _mats[0] is an 8-bit binary mask (non-zero == inside)
        //   CvXLDCont -> _contours holds polylines (image coordinates: X=column, Y=row)
        internal readonly List<SharedMat> _mats = new List<SharedMat>();
        internal readonly List<List<Point2d>> _contours = new List<List<Point2d>>();
        internal readonly List<CvObject> _items = new List<CvObject>();
        internal string _objClass = "image";
        internal int _pixelSize = 1;

        public CvObject() { }
        public CvObject(System.IntPtr key) { this.Key = key; }
        public CvObject(System.IntPtr key, System.Boolean copy) { this.Key = key; }
        public CvObject(OpenCvDotNet.CvObject obj) { CopyFrom(obj); }
        public CvObject(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
        {
            byte[] payload = CvSer.Get(info);
            if (payload != null && payload.Length > 0) CvSer.ReadPayload(payload, this);
        }

        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
            CvSer.AddFromSerialize(info, stream =>
            {
                using (var bw = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                    CvSer.WriteObject(bw, this);
            });
        }

        public OpenCvDotNet.CvObject this[OpenCvDotNet.CvTuple index]
        {
            get { return SelectObj(IndexFromTuple(index)); }
            set { /* index assignment is not supported by the OpenCV-backed layer (safe no-op) */ }
        }

        internal static int IndexFromTuple(CvTuple tuple)
        {
            double[] values = tuple != null ? tuple.ToDArr() : null;
            return values != null && values.Length > 0 ? (int)values[0] : 1;
        }

        internal static double FirstValue(CvTuple tuple)
        {
            double[] values = tuple != null ? tuple.ToDArr() : null;
            return values != null && values.Length > 0 ? values[0] : 0.0;
        }

        internal static double[] Values(CvTuple tuple)
        {
            return tuple != null ? tuple.ToDArr() : new double[0];
        }

        internal static CvTuple TupleOf(double value) { return new CvTuple(value); }
        internal static CvTuple TupleOf(double[] values) { return new CvTuple(values); }
        internal static CvTuple TupleOf(string value) { return new CvTuple(value); }

        internal void CopyFrom(CvObject other)
        {
            if (other == null) return;
            ClearData();
            foreach (SharedMat sm in other._mats)
            {
                if (sm == null) continue;
                sm.AddRef();
                _mats.Add(sm);
            }
            foreach (List<Point2d> contour in other._contours)
                _contours.Add(new List<Point2d>(contour));
            foreach (CvObject item in other._items)
                _items.Add(item);
            _objClass = other._objClass;
            _pixelSize = other._pixelSize;
        }

        internal void ClearData()
        {
            foreach (SharedMat sm in _mats)
            {
                if (sm != null) sm.Release();
            }
            _mats.Clear();
            _contours.Clear();
            _items.Clear();
        }

        internal Mat GetMat(int index = 0)
        {
            if (index < 0 || index >= _mats.Count) return null;
            SharedMat sm = _mats[index];
            return sm != null ? sm.Mat : null;
        }

        internal Mat FirstMat() { return GetMat(0); }

        internal void SetSingleMat(Mat mat)
        {
            ClearData();
            if (mat != null) _mats.Add(new SharedMat(mat));
        }

        internal void AddMat(Mat mat)
        {
            if (mat != null) _mats.Add(new SharedMat(mat));
        }

        public OpenCvDotNet.CvObject Clone()
        {
            CvObject result = new CvObject();
            result.CopyFrom(this);
            return result;
        }

        public OpenCvDotNet.CvObject ConcatObj(OpenCvDotNet.CvObject objects2)
        {
            CvObject result = new CvObject();
            result.CopyFrom(this);
            if (objects2 != null)
            {
                foreach (SharedMat sm in objects2._mats)
                {
                    if (sm == null) continue;
                    sm.AddRef();
                    result._mats.Add(sm);
                }
                foreach (List<Point2d> contour in objects2._contours)
                    result._contours.Add(new List<Point2d>(contour));
                foreach (CvObject item in objects2._items)
                    result._items.Add(item);
            }
            return result;
        }

        public System.Int32 CountObj()
        {
            if (_items.Count > 0) return _items.Count;
            if (_mats.Count > 0 || _contours.Count > 0) return 1;
            return 0;
        }

        public static OpenCvDotNet.CvObject Deserialize(System.IO.Stream stream)
        {
            CvObject result = new CvObject();
            if (stream == null) return result;
            try
            {
                using (var br = new BinaryReader(stream, System.Text.Encoding.UTF8, true))
                    CvSer.ReadObject(br, result);
            }
            catch { }
            return result;
        }

        public void DispObj(OpenCvDotNet.CvWindow windowHandle)
        {
            // 实例形式只是操作符形式的便捷包装：disp_obj(Obj, WindowHandle)
            CvOperatorSet.DispObj(this, new CvTuple((CvHandle)windowHandle));
        }

        public void GenEmptyObj()
        {
            ClearData();
        }

        public OpenCvDotNet.CvTuple GetObjClass()
        {
            return TupleOf(_objClass);
        }

        public void ReadObject(System.String fileName)
        {
            if (string.IsNullOrEmpty(fileName) || !File.Exists(fileName)) return;
            try
            {
                using (FileStream fs = new FileStream(fileName, FileMode.Open, FileAccess.Read))
                using (var br = new BinaryReader(fs, System.Text.Encoding.UTF8))
                    CvSer.ReadObject(br, this);
            }
            catch { }
        }

        public void Serialize(System.IO.Stream stream)
        {
            if (stream == null) return;
            using (var bw = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                CvSer.WriteObject(bw, this);
        }

        public OpenCvDotNet.CvSerializedItem SerializeObject()
        {
            using (var ms = new MemoryStream())
            {
                Serialize(ms);
                return new CvSerializedItem(ms.ToArray());
            }
        }

        public void WriteObject(System.String fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return;
            try
            {
                using (FileStream fs = new FileStream(fileName, FileMode.Create, FileAccess.Write))
                    Serialize(fs);
            }
            catch { }
        }

        internal CvObject SelectObj(int index)
        {
            if (_items.Count > 0)
            {
                if (index < 1 || index > _items.Count) return new CvObject();
                return _items[index - 1];
            }
            if (index == 1 && (_mats.Count > 0 || _contours.Count > 0))
            {
                CvObject result = new CvObject();
                result.CopyFrom(this);
                return result;
            }
            return new CvObject();
        }

        internal override bool IsInitializedCore()
        {
            return _mats.Count > 0 || _contours.Count > 0 || _items.Count > 0;
        }

        protected override void Dispose(bool disposing)
        {
            if (IsDisposedFlag) return;
            base.Dispose(disposing);
            ClearData();
        }
    }
}
