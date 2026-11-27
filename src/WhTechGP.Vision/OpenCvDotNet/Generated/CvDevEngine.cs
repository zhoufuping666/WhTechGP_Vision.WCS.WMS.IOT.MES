// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: lightweight CvDev engine host.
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
    /// <summary>Shared engine state (the real CvDevEngine keeps this process-wide).</summary>
    internal static class CvDevEngineState
    {
        private static readonly Dictionary<string, string> s_attributes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        internal static string ProcedurePath = "";

        internal static void SetAttribute(string name, string value)
        {
            if (!string.IsNullOrEmpty(name)) s_attributes[name] = value ?? "";
        }

        internal static string GetAttribute(string name)
        {
            string v;
            return name != null && s_attributes.TryGetValue(name, out v) ? v : "";
        }

        internal static string ResolveProcedureFile(string procedureName)
        {
            if (string.IsNullOrEmpty(procedureName)) return "";
            string direct = procedureName;
            if (File.Exists(direct)) return direct;
            string baseDir = ProcedurePath;
            if (string.IsNullOrEmpty(baseDir)) baseDir = Environment.CurrentDirectory;
            string[] candidates =
            {
                Path.Combine(baseDir, procedureName),
                Path.Combine(baseDir, procedureName + ".hdev"),
                Path.Combine(baseDir, procedureName + ".hdvp")
            };
            foreach (string c in candidates) if (File.Exists(c)) return c;
            if (Directory.Exists(baseDir))
                foreach (string file in Directory.GetFiles(baseDir, "*.hdev"))
                    if (string.Equals(Path.GetFileNameWithoutExtension(file), procedureName, StringComparison.OrdinalIgnoreCase))
                        return file;
            return "";
        }
    }

    public class CvDevEngine
    {
        private System.IntPtr engine;
        private bool initialized;
        private bool debugServer;

        public CvDevEngine()
        {
            engine = CvCompatUtil.NewHandle();
            initialized = true;
        }

        public void Dispose()
        {
            initialized = false;
            debugServer = false;
            engine = IntPtr.Zero;
        }

        public System.Boolean IsInitialized()
        {
            return initialized && engine != IntPtr.Zero;
        }

        public void SetEngineAttribute(System.String name, CvTuple attributeValue)
        {
            if (!initialized) throw new CvDevEngineException("CvDevEngine is not initialized.");
            CvDevEngineState.SetAttribute(name, CvCompatUtil.ToStr(attributeValue));
        }

        public void SetProcedurePath(System.String path)
        {
            if (!initialized) throw new CvDevEngineException("CvDevEngine is not initialized.");
            CvDevEngineState.ProcedurePath = path ?? "";
        }

        public void StartDebugServer()
        {
            debugServer = true;
        }

        public void StopDebugServer()
        {
            debugServer = false;
        }
    }
}
