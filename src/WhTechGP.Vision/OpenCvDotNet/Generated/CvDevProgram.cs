// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: parses CvDev .hdev XML programs into procedure definitions.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using System.Xml;

namespace OpenCvDotNet
{
    /// <summary>Internal representation of one CvDev procedure.</summary>
    internal sealed class CvDevProcedureDef
    {
        internal string Name = "";
        internal string ShortDescription = "";
        internal readonly List<string> IconicInputs = new List<string>();
        internal readonly List<string> IconicOutputs = new List<string>();
        internal readonly List<string> CtrlInputs = new List<string>();
        internal readonly List<string> CtrlOutputs = new List<string>();
        internal readonly List<string> Body = new List<string>();

        internal string FindIndex(string name, bool iconic, bool input)
        {
            List<string> list = iconic ? (input ? IconicInputs : IconicOutputs)
                                       : (input ? CtrlInputs : CtrlOutputs);
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], name, StringComparison.OrdinalIgnoreCase)) return i.ToString();
            return "";
        }
    }

    public class CvDevProgram
    {
        private System.IntPtr program;
        private System.String name;
        private System.Boolean loaded;
        private OpenCvDotNet.CvTuple varNamesIconic;
        private OpenCvDotNet.CvTuple varNamesCtrl;
        private OpenCvDotNet.CvTuple varDimsIconic;
        private OpenCvDotNet.CvTuple varDimsCtrl;

        internal readonly List<CvDevProcedureDef> Procedures = new List<CvDevProcedureDef>();

        public System.String Name
        {
            get { return name; }
            set { name = value; }
        }

        public CvDevProgram()
        {
            name = "";
        }

        public CvDevProgram(System.String fileName)
        {
            name = fileName ?? "";
            if (!string.IsNullOrEmpty(fileName) && File.Exists(fileName))
            {
                try { Load(fileName); }
                catch (Exception ex)
                {
                    throw new CvDevEngineException("Failed to load CvDev program '" + fileName + "': " + ex.Message,
                        0, "CvDevProgram", "", 0, "");
                }
            }
            else
            {
                throw new CvDevEngineException("CvDev program file not found: " + fileName);
            }
        }

        private void Load(string fileName)
        {
            string text = File.ReadAllText(fileName);
            Procedures.Clear();
            if (text.IndexOf("<hdevelop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("<procedure", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                XmlDocument doc = new XmlDocument();
                doc.LoadXml(text);
                foreach (XmlNode node in doc.GetElementsByTagName("procedure"))
                {
                    XmlElement element = node as XmlElement;
                    if (element == null) continue;
                    CvDevProcedureDef def = new CvDevProcedureDef();
                    def.Name = element.GetAttribute("name");
                    XmlNode iface = element.SelectSingleNode("interface");
                    if (iface != null)
                    {
                        ReadParList(iface, "io", def.IconicInputs);
                        ReadParList(iface, "oo", def.IconicOutputs);
                        ReadParList(iface, "ic", def.CtrlInputs);
                        ReadParList(iface, "oc", def.CtrlOutputs);
                    }
                    XmlNode body = element.SelectSingleNode("body");
                    if (body != null)
                        foreach (XmlNode line in body.ChildNodes)
                            def.Body.Add((line.InnerText ?? "").Replace("\t", "    "));
                    Procedures.Add(def);
                }
            }
            else
            {
                // Plain .hdev text: treat it as a single procedure named after the file.
                CvDevProcedureDef def = new CvDevProcedureDef();
                def.Name = Path.GetFileNameWithoutExtension(fileName);
                using (StringReader reader = new StringReader(text))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null) def.Body.Add(line);
                }
                Procedures.Add(def);
            }

            List<string> iconicNames = new List<string>();
            List<string> ctrlNames = new List<string>();
            foreach (CvDevProcedureDef d in Procedures)
            {
                iconicNames.AddRange(d.IconicInputs);
                iconicNames.AddRange(d.IconicOutputs);
                ctrlNames.AddRange(d.CtrlInputs);
                ctrlNames.AddRange(d.CtrlOutputs);
            }
            varNamesIconic = new CvTuple(iconicNames.ToArray());
            varNamesCtrl = new CvTuple(ctrlNames.ToArray());
            varDimsIconic = new CvTuple(new double[iconicNames.Count]);
            varDimsCtrl = new CvTuple(new double[ctrlNames.Count]);
            program = CvCompatUtil.NewHandle();
            loaded = true;
        }

        private static void ReadParList(XmlNode iface, string tag, List<string> target)
        {
            XmlNode node = iface.SelectSingleNode(tag);
            if (node == null) return;
            foreach (XmlNode par in node.SelectNodes("par"))
            {
                XmlElement e = par as XmlElement;
                if (e != null) target.Add(e.GetAttribute("name"));
            }
        }

        public void Dispose()
        {
            loaded = false;
            program = IntPtr.Zero;
            Procedures.Clear();
        }

        public System.Boolean IsInitialized()
        {
            return loaded && program != IntPtr.Zero;
        }

        internal CvDevProcedureDef FindProcedure(string procedureName)
        {
            foreach (CvDevProcedureDef d in Procedures)
                if (string.Equals(d.Name, procedureName, StringComparison.OrdinalIgnoreCase))
                    return d;
            return null;
        }
    }
}
