// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: 原版 error exception.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class OpenCvException : System.ApplicationException
    {
        private System.Int32 err;
        private OpenCvDotNet.CvTuple user_data;

        public OpenCvException(int err, string sInfo, Exception inner)
            : base(BuildMessage(err, sInfo), inner)
        {
            this.err = err;
            this.user_data = new CvTuple(sInfo ?? "");
        }

        public OpenCvException(int err, string sInfo)
            : base(BuildMessage(err, sInfo))
        {
            this.err = err;
            this.user_data = new CvTuple(sInfo ?? "");
        }

        public OpenCvException(string sInfo, Exception inner)
            : base(sInfo, inner)
        {
            this.err = 0;
            this.user_data = new CvTuple(sInfo ?? "");
        }

        public OpenCvException(string sInfo)
            : base(sInfo)
        {
            this.err = 0;
            this.user_data = new CvTuple(sInfo ?? "");
        }

        public OpenCvException()
            : base("原版 exception")
        {
            this.err = 0;
            this.user_data = new CvTuple("");
        }

        public OpenCvException(CvTuple tuple)
            : base(tuple != null ? tuple.ToString() : "原版 exception")
        {
            this.err = 0;
            this.user_data = tuple;
        }

        private static string BuildMessage(int err, string sInfo)
        {
            if (string.IsNullOrEmpty(sInfo)) return "原版 error " + err;
            return sInfo;
        }

        /// <summary>Error code associated with the exception (0 for non-operator errors).</summary>
        internal int ErrorCode { get { return err; } }

        /// <summary>User data tuple attached to the exception.</summary>
        internal CvTuple UserData { get { return user_data; } }

        public void ToCvTuple(out CvTuple exception)
        {
            exception = new CvTuple(new double[] { err, 0, 0, 0, 0, 0, 0 });
            exception.Append(new CvTuple(Message ?? ""));
        }
    }
}
