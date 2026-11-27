// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: exception thrown by 原版 operators.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class CvOperatorException : OpenCvException
    {
        public CvOperatorException(int err, string sInfo, Exception inner)
            : base(err, sInfo, inner) { }

        public CvOperatorException(int err, string sInfo)
            : base(err, sInfo) { }

        public CvOperatorException(int err)
            : base(err, GetErrorText(err)) { }

        /// <summary>
        /// Human readable description for common 原版 error codes.
        /// Unknown codes get a generic description instead of a null message.
        /// </summary>
        internal static string GetErrorText(int error)
        {
            switch (error)
            {
                case 1: return "Wrong object type";
                case 2: return "Wrong control type";
                case 3: return "Wrong number of values";
                case 4: return "Wrong range of values";
                case 5: return "File not found";
                case 6: return "File error";
                case 7: return "Not enough memory";
                case 8: return "User defined error";
                case 9: return "Wrong parameter name";
                case 10: return "Object is not initialized";
                case 11: return "Window error";
                case 12: return "Conversion error";
                case 13: return "Invalid handle";
                default: return "原版 operator error " + error;
            }
        }
    }
}
