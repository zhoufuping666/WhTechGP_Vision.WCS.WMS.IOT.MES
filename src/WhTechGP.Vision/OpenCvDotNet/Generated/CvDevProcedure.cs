// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: a procedure loaded from an CvDev program.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class CvDevProcedure
    {
        private System.IntPtr procedure;
        private System.String name;
        private System.String shortDescription;
        private System.Boolean loaded;
        private OpenCvDotNet.CvTuple parNamesIconicInput;
        private OpenCvDotNet.CvTuple parNamesIconicOutput;
        private OpenCvDotNet.CvTuple parNamesCtrlInput;
        private OpenCvDotNet.CvTuple parNamesCtrlOutput;
        private OpenCvDotNet.CvTuple parDimensionsIconicInput;
        private OpenCvDotNet.CvTuple parDimensionsIconicOutput;
        private OpenCvDotNet.CvTuple parDimensionsCtrlInput;
        private OpenCvDotNet.CvTuple parDimensionsCtrlOutput;

        internal CvDevProcedureDef Definition;
        internal CvDevProgram SourceProgram;

        public System.String Name
        {
            get { return name; }
            set { name = value; }
        }

        public System.String ShortDescription
        {
            get { return shortDescription; }
            set { shortDescription = value; }
        }

        public CvDevProcedure()
        {
            name = "";
            shortDescription = "";
        }

        public CvDevProcedure(System.String procedureName)
        {
            string file = CvDevEngineState.ResolveProcedureFile(procedureName);
            if (file.Length == 0)
                throw new CvDevEngineException("Procedure '" + procedureName + "' was not found in the procedure path.");
            CvDevProgram program = new CvDevProgram(file);
            Initialize(program, procedureName);
        }

        public CvDevProcedure(System.String programName, System.String procedureName)
        {
            string file = CvDevEngineState.ResolveProcedureFile(programName);
            if (file.Length == 0) file = programName;
            CvDevProgram program = new CvDevProgram(file);
            Initialize(program, procedureName);
        }

        public CvDevProcedure(CvDevProgram program, System.String procedureName)
        {
            if (program == null) throw new CvDevEngineException("CvDevProgram is null.");
            Initialize(program, procedureName);
        }

        private void Initialize(CvDevProgram program, string procedureName)
        {
            SourceProgram = program;
            Definition = program.FindProcedure(procedureName);
            if (Definition == null)
                throw new CvDevEngineException("Procedure '" + procedureName + "' was not found in program '" + program.Name + "'.");
            name = Definition.Name;
            shortDescription = Definition.ShortDescription;
            parNamesIconicInput = new CvTuple(Definition.IconicInputs.ToArray());
            parNamesIconicOutput = new CvTuple(Definition.IconicOutputs.ToArray());
            parNamesCtrlInput = new CvTuple(Definition.CtrlInputs.ToArray());
            parNamesCtrlOutput = new CvTuple(Definition.CtrlOutputs.ToArray());
            parDimensionsIconicInput = new CvTuple(new double[Definition.IconicInputs.Count]);
            parDimensionsIconicOutput = new CvTuple(new double[Definition.IconicOutputs.Count]);
            parDimensionsCtrlInput = new CvTuple(new double[Definition.CtrlInputs.Count]);
            parDimensionsCtrlOutput = new CvTuple(new double[Definition.CtrlOutputs.Count]);
            procedure = CvCompatUtil.NewHandle();
            loaded = true;
        }

        public void Dispose()
        {
            loaded = false;
            procedure = IntPtr.Zero;
        }

        public CvDevProcedureCall Execute()
        {
            return new CvDevProcedureCall(this);
        }

        public System.Boolean IsInitialized()
        {
            return loaded && procedure != IntPtr.Zero && Definition != null;
        }
    }
}
