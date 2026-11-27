// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: exception raised while loading/executing CvDev procedures.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class CvDevEngineException : OpenCvException
    {
        private System.Int32 原版Error;
        private object category;
        private System.String procedureName;
        private System.String lineText;
        private System.Int32 lineNumber;
        private OpenCvDotNet.CvTuple userData;

        public CvDevEngineException() : base("CvDev engine exception") { }

        internal CvDevEngineException(string message)
            : this(message, 0, null, "", 0, "") { }

        internal CvDevEngineException(string message, int error, object category,
            string procedureName, int lineNumber, string lineText)
            : base(error, message)
        {
            this.原版Error = error;
            this.category = category;
            this.procedureName = procedureName ?? "";
            this.lineNumber = lineNumber;
            this.lineText = lineText ?? "";
            this.userData = new CvTuple(message ?? "");
        }

        public System.Int32 CvError
        {
            get { return 原版Error; }
            set { 原版Error = value; }
        }

        public object Category
        {
            get { return category; }
            set { category = value; }
        }

        public System.String ProcedureName
        {
            get { return procedureName; }
            set { procedureName = value; }
        }

        public System.String LineText
        {
            get { return lineText; }
            set { lineText = value; }
        }

        public System.Int32 LineNumber
        {
            get { return lineNumber; }
            set { lineNumber = value; }
        }

        public OpenCvDotNet.CvTuple UserData
        {
            get { return userData; }
            set { userData = value; }
        }

        public override System.String ToString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("CvDev engine exception");
            if (!string.IsNullOrEmpty(procedureName)) sb.Append(" in procedure '").Append(procedureName).Append("'");
            if (lineNumber > 0) sb.Append(" at line ").Append(lineNumber);
            sb.Append(": ").Append(Message);
            if (!string.IsNullOrEmpty(lineText)) sb.Append(Environment.NewLine).Append("  ").Append(lineText);
            return sb.ToString();
        }
    }
}
