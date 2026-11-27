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
    public class CvData
    {
        private OpenCvDotNet.CvTuple tuple;

        public OpenCvDotNet.CvTuple RawData
        {
            get { return tuple; }
            set { tuple = value; }
        }

        public OpenCvDotNet.CvTupleElements this[System.Int32 index]
        {
            get
            {
                CvTuple parent = tuple ?? new CvTuple();
                return new CvTupleElements(parent, new[] { index });
            }
            set
            {
                if (value == null) return;
                if (tuple == null) tuple = new CvTuple();
                tuple[index] = value;
            }
        }
    }
}
