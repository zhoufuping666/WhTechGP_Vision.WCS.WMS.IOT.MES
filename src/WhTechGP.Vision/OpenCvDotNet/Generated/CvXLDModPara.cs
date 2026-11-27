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
    public class CvXLDModPara : CvXLD
    {
        public CvXLDModPara() { _objClass = "xld_mod_para"; }
        public CvXLDModPara(System.IntPtr key) : base(key) { _objClass = "xld_mod_para"; }
        public CvXLDModPara(System.IntPtr key, System.Boolean copy) : base(key, copy) { _objClass = "xld_mod_para"; }
        public CvXLDModPara(OpenCvDotNet.CvObject obj) : base(obj) { _objClass = "xld_mod_para"; }

        public OpenCvDotNet.CvXLDModPara this[OpenCvDotNet.CvTuple index]
        {
            get
            {
                int i = IndexFromTuple(index);
                CvXLDModPara result = new CvXLDModPara();
                if (_items.Count > 0)
                {
                    if (i >= 1 && i <= _items.Count) result.CopyFrom(_items[i - 1]);
                }
                else if (i == 1 && IsInitialized()) result.CopyFrom(this);
                return result;
            }
            set { /* index assignment is not supported (safe no-op) */ }
        }

        public OpenCvDotNet.CvXLDModPara ConcatObj(OpenCvDotNet.CvXLDModPara objects2)
        {
            CvXLDModPara result = new CvXLDModPara();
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
    }
}
