// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: process-wide system settings backed by a static dictionary.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class CvSystem
    {
        private static readonly Dictionary<string, string> s_settings =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static CvSystem()
        {
            // Sensible defaults matching 原版's typical values.
            s_settings["flush_graphic"] = "true";
            s_settings["width"] = "512";
            s_settings["height"] = "512";
        }

        public CvSystem() { }

        public static CvTuple GetSystem(CvTuple query)
        {
            return GetSystem(CvCompatUtil.ToStr(query));
        }

        public static CvTuple GetSystem(string query)
        {
            string key = CvCompatUtil.SafeName(query);
            string value;
            if (key.Length == 0)
            {
                // 'get_system' without a query returns all names and values.
                List<string> values = new List<string>();
                foreach (KeyValuePair<string, string> kv in s_settings)
                {
                    values.Add(kv.Key);
                    values.Add(kv.Value);
                }
                return new CvTuple(values.ToArray());
            }
            if (!s_settings.TryGetValue(key, out value)) value = "";
            return new CvTuple(value);
        }

        public static void SetSystem(CvTuple systemParameter, CvTuple value)
        {
            SetSystem(CvCompatUtil.ToStr(systemParameter), CvCompatUtil.ToStr(value));
        }

        public static void SetSystem(string systemParameter, string value)
        {
            string key = CvCompatUtil.SafeName(systemParameter);
            if (key.Length == 0) return;
            s_settings[key] = value ?? "";
        }
    }
}
