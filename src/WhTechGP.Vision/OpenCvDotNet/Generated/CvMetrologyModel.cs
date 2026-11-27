// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// Real implementation: 2D metrology model. Each object is measured with a 1D caliper
// (CvMeasure) along its edges; the resulting edge points are fitted into the requested
// geometric shape. Supports line / rectangle2 / ellipse / circle approximations.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    [Serializable]
    public class CvMetrologyModel : CvHandle, ISerializable
    {
        internal sealed class MetrologyObject
        {
            internal string Shape = "line";
            internal double[] Params = new double[0];
            internal double MeasureLength1 = 20;
            internal double MeasureLength2 = 5;
            internal double MeasureSigma = 1;
            internal double MeasureThreshold = 20;
            internal Dictionary<string, object> ParamsByName = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            internal List<double> MeasuredRows = new List<double>();
            internal List<double> MeasuredCols = new List<double>();
            internal double[] Result = new double[0];
        }

        private readonly List<MetrologyObject> _objects = new List<MetrologyObject>();
        private int _imageWidth = 1024, _imageHeight = 1024;

        // 实际测量统一走 CvOperatorSet 的 Metrology 引擎（单一实现），本类只负责参数收纳。
        private CvTuple _engine;

        private void MarkInitialized()
        {
            if (this.Handle == IntPtr.Zero) this.Handle = CvCompatUtil.NewHandle();
        }

        #region Constructors

        public CvMetrologyModel(IntPtr handle)
        {
            this.Handle = handle == IntPtr.Zero ? CvCompatUtil.NewHandle() : handle;
        }

        public CvMetrologyModel(CvHandle handle)
        {
            this.Handle = handle != null && handle.Handle != IntPtr.Zero ? handle.Handle : CvCompatUtil.NewHandle();
        }

        public CvMetrologyModel(string fileName)
        {
            if (!string.IsNullOrEmpty(fileName) && File.Exists(fileName))
            {
                try
                {
                    using (FileStream fs = new FileStream(fileName, FileMode.Open, FileAccess.Read))
                    {
                        CvMetrologyModel m = Deserialize(fs);
                        _imageWidth = m._imageWidth;
                        _imageHeight = m._imageHeight;
                        _objects.AddRange(m._objects);
                        this.Handle = m.Handle != IntPtr.Zero ? m.Handle : CvCompatUtil.NewHandle();
                    }
                }
                catch { MarkInitialized(); }
            }
            else MarkInitialized();
        }

        public CvMetrologyModel()
        {
            MarkInitialized();
        }

        public CvMetrologyModel(SerializationInfo info, StreamingContext context)
        {
            byte[] payload = CvSer.Get(info);
            if (payload != null && payload.Length > 0)
            {
                try
                {
                    CvMetrologyModel tmp = Deserialize(new MemoryStream(payload));
                    _imageWidth = tmp._imageWidth; _imageHeight = tmp._imageHeight;
                    _objects = tmp._objects;
                    MarkInitialized();
                    return;
                }
                catch { }
            }
            try
            {
                _imageWidth = info.GetInt32("width");
                _imageHeight = info.GetInt32("height");
            }
            catch { }
            MarkInitialized();
        }

        #endregion

        #region Object creation

        public int AddMetrologyObjectEllipseMeasure(CvTuple row, CvTuple column, CvTuple phi,
            CvTuple radius1, CvTuple radius2, CvTuple measureLength1, CvTuple measureLength2,
            CvTuple measureSigma, CvTuple measureThreshold, CvTuple genParamName, CvTuple genParamValue)
        {
            return AddMetrologyObjectEllipseMeasure(
                CvCompatUtil.ToDouble(row), CvCompatUtil.ToDouble(column), CvCompatUtil.ToDouble(phi),
                CvCompatUtil.ToDouble(radius1), CvCompatUtil.ToDouble(radius2),
                CvCompatUtil.ToDouble(measureLength1), CvCompatUtil.ToDouble(measureLength2),
                CvCompatUtil.ToDouble(measureSigma), CvCompatUtil.ToDouble(measureThreshold),
                genParamName, genParamValue);
        }

        public int AddMetrologyObjectEllipseMeasure(double row, double column, double phi,
            double radius1, double radius2, double measureLength1, double measureLength2,
            double measureSigma, double measureThreshold, CvTuple genParamName, CvTuple genParamValue)
        {
            MetrologyObject o = new MetrologyObject
            {
                Shape = "ellipse",
                Params = new[] { row, column, phi, radius1, radius2 },
                MeasureLength1 = measureLength1,
                MeasureLength2 = measureLength2,
                MeasureSigma = measureSigma,
                MeasureThreshold = measureThreshold
            };
            ApplyGenParams(o, genParamName, genParamValue);
            _objects.Add(o);
            MarkInitialized();
            return _objects.Count;
        }

        public int AddMetrologyObjectGeneric(CvTuple shape, CvTuple shapeParam,
            CvTuple measureLength1, CvTuple measureLength2, CvTuple measureSigma,
            CvTuple measureThreshold, CvTuple genParamName, CvTuple genParamValue)
        {
            return AddMetrologyObjectGeneric(
                CvCompatUtil.ToStr(shape, "line"), shapeParam,
                CvCompatUtil.ToDouble(measureLength1), CvCompatUtil.ToDouble(measureLength2),
                CvCompatUtil.ToDouble(measureSigma), CvCompatUtil.ToDouble(measureThreshold),
                genParamName, genParamValue);
        }

        public int AddMetrologyObjectGeneric(string shape, CvTuple shapeParam,
            double measureLength1, double measureLength2, double measureSigma,
            double measureThreshold, CvTuple genParamName, CvTuple genParamValue)
        {
            MetrologyObject o = new MetrologyObject
            {
                Shape = CvCompatUtil.SafeName(shape),
                Params = CvCompatUtil.ToDoubles(shapeParam),
                MeasureLength1 = measureLength1,
                MeasureLength2 = measureLength2,
                MeasureSigma = measureSigma,
                MeasureThreshold = measureThreshold
            };
            ApplyGenParams(o, genParamName, genParamValue);
            _objects.Add(o);
            MarkInitialized();
            return _objects.Count;
        }

        public int AddMetrologyObjectRectangle2Measure(CvTuple row, CvTuple column, CvTuple phi,
            CvTuple length1, CvTuple length2, CvTuple measureLength1, CvTuple measureLength2,
            CvTuple measureSigma, CvTuple measureThreshold, CvTuple genParamName, CvTuple genParamValue)
        {
            return AddMetrologyObjectRectangle2Measure(
                CvCompatUtil.ToDouble(row), CvCompatUtil.ToDouble(column), CvCompatUtil.ToDouble(phi),
                CvCompatUtil.ToDouble(length1), CvCompatUtil.ToDouble(length2),
                CvCompatUtil.ToDouble(measureLength1), CvCompatUtil.ToDouble(measureLength2),
                CvCompatUtil.ToDouble(measureSigma), CvCompatUtil.ToDouble(measureThreshold),
                genParamName, genParamValue);
        }

        public int AddMetrologyObjectRectangle2Measure(double row, double column, double phi,
            double length1, double length2, double measureLength1, double measureLength2,
            double measureSigma, double measureThreshold, CvTuple genParamName, CvTuple genParamValue)
        {
            MetrologyObject o = new MetrologyObject
            {
                Shape = "rectangle2",
                Params = new[] { row, column, phi, length1, length2 },
                MeasureLength1 = measureLength1,
                MeasureLength2 = measureLength2,
                MeasureSigma = measureSigma,
                MeasureThreshold = measureThreshold
            };
            ApplyGenParams(o, genParamName, genParamValue);
            _objects.Add(o);
            MarkInitialized();
            return _objects.Count;
        }

        private static void ApplyGenParams(MetrologyObject o, CvTuple names, CvTuple values)
        {
            string[] ns = CvCompatUtil.ToStrings(names);
            string[] vs = CvCompatUtil.ToStrings(values);
            for (int i = 0; i < ns.Length && i < vs.Length; i++)
                o.ParamsByName[ns[i]] = vs[i];
        }

        #endregion

        #region Setup

        public void SetMetrologyModelImageSize(int width, int height)
        {
            _imageWidth = width;
            _imageHeight = height;
        }

        public void SetMetrologyObjectParam(CvTuple index, CvTuple genParamName, CvTuple genParamValue)
        {
            SetMetrologyObjectParam(CvCompatUtil.ToStr(index, "all"), genParamName, genParamValue);
        }

        public void SetMetrologyObjectParam(string index, CvTuple genParamName, CvTuple genParamValue)
        {
            string name = CvCompatUtil.ToStr(genParamName).ToLowerInvariant();
            string value = CvCompatUtil.ToStr(genParamValue);
            foreach (MetrologyObject o in SelectedObjects(index))
            {
                o.ParamsByName[name] = value;
                switch (name)
                {
                    case "measure_length1": o.MeasureLength1 = Parse(value, o.MeasureLength1); break;
                    case "measure_length2": o.MeasureLength2 = Parse(value, o.MeasureLength2); break;
                    case "measure_sigma": o.MeasureSigma = Parse(value, o.MeasureSigma); break;
                    case "measure_threshold": o.MeasureThreshold = Parse(value, o.MeasureThreshold); break;
                }
            }
        }

        private static double Parse(string value, double fallback)
        {
            double v;
            return double.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        private IEnumerable<MetrologyObject> SelectedObjects(string index)
        {
            string key = CvCompatUtil.SafeName(index).ToLowerInvariant();
            if (key.Length == 0 || key == "all" || key == "0") return _objects;
            int i;
            if (int.TryParse(key, out i))
            {
                // 原版 uses 1 based object indices; index 0 means all objects.
                int zero = i > 0 ? i - 1 : 0;
                if (zero >= 0 && zero < _objects.Count)
                    return new[] { _objects[zero] };
                return new MetrologyObject[0];
            }
            return new MetrologyObject[0];
        }

        #endregion

        #region Applying / fitting

        public void CreateMetrologyModel()
        {
            _objects.Clear();
            MarkInitialized();
        }

        public void ClearMetrologyModel()
        {
            _objects.Clear();
        }

        /// <summary>
        /// 执行测量：把所有对象搬进 CvOperatorSet 的 Metrology 引擎，测量+拟合后回读结果。
        /// </summary>
        public void ApplyMetrologyModel(CvImage image)
        {
            if (image == null) return;
            CvTuple mh;
            CvOperatorSet.CreateMetrologyModel(out mh);
            CvOperatorSet.SetMetrologyModelImageSize(mh, _imageWidth, _imageHeight);

            for (int i = 0; i < _objects.Count; i++)
            {
                MetrologyObject o = _objects[i];
                double[] p = o.Params ?? new double[0];
                string shape = (o.Shape ?? "line").ToLowerInvariant();
                CvTuple idx;
                try
                {
                    if (shape == "line" && p.Length >= 4)
                        CvOperatorSet.AddMetrologyObjectGeneric(mh, new CvTuple("line"),
                            new CvTuple(new double[] { p[0], p[1], p[2], p[3] }),
                            new CvTuple(o.MeasureLength1), new CvTuple(o.MeasureLength2),
                            new CvTuple(o.MeasureSigma), new CvTuple(o.MeasureThreshold),
                            new CvTuple(), new CvTuple(), out idx);
                    else if (shape == "circle" && p.Length >= 3)
                        CvOperatorSet.AddMetrologyObjectGeneric(mh, new CvTuple("circle"),
                            new CvTuple(new double[] { p[0], p[1], p[2] }),
                            new CvTuple(o.MeasureLength1), new CvTuple(o.MeasureLength2),
                            new CvTuple(o.MeasureSigma), new CvTuple(o.MeasureThreshold),
                            new CvTuple(), new CvTuple(), out idx);
                    else if (shape == "rectangle2" && p.Length >= 5)
                        CvOperatorSet.AddMetrologyObjectRectangle2Measure(mh,
                            new CvTuple(p[0]), new CvTuple(p[1]), new CvTuple(p[2]),
                            new CvTuple(p[3]), new CvTuple(p[4]),
                            new CvTuple(o.MeasureLength1), new CvTuple(o.MeasureLength2),
                            new CvTuple(o.MeasureSigma), new CvTuple(o.MeasureThreshold),
                            new CvTuple(), new CvTuple(), out idx);
                    else if (shape == "ellipse" && p.Length >= 5)
                        CvOperatorSet.AddMetrologyObjectEllipseMeasure(mh,
                            new CvTuple(p[0]), new CvTuple(p[1]), new CvTuple(p[2]),
                            new CvTuple(p[3]), new CvTuple(p[4]),
                            new CvTuple(o.MeasureLength1), new CvTuple(o.MeasureLength2),
                            new CvTuple(o.MeasureSigma), new CvTuple(o.MeasureThreshold),
                            new CvTuple(), new CvTuple(), out idx);
                    else
                        continue;

                    // 把用户设置的参数（measure_transition / measure_select / measure_distance 等）搬到引擎
                    foreach (var kv in o.ParamsByName)
                    {
                        if (kv.Key == null) continue;
                        CvOperatorSet.SetMetrologyObjectParam(mh, new CvTuple(i),
                            new CvTuple(kv.Key), new CvTuple(Convert.ToString(kv.Value,
                                System.Globalization.CultureInfo.InvariantCulture)));
                    }
                }
                catch { }
            }

            CvOperatorSet.ApplyMetrologyModel(image, mh);

            for (int i = 0; i < _objects.Count; i++)
            {
                MetrologyObject o = _objects[i];
                o.MeasuredRows.Clear(); o.MeasuredCols.Clear(); o.Result = new double[0];
                try
                {
                    CvOperatorSet.GetMetrologyObjectResult(mh, new CvTuple(i), new CvTuple("all"),
                        new CvTuple("result_type"), new CvTuple("all_param"), out CvTuple res);
                    if (res != null && res.Length > 0) o.Result = res.ToDArr();

                    CvOperatorSet.GetMetrologyObjectMeasures(out CvObject contours, mh, new CvTuple(i),
                        new CvTuple("all"), out CvTuple rows, out CvTuple cols);
                    if (rows != null && rows.Length > 0)
                    {
                        o.MeasuredRows.AddRange(rows.ToDArr());
                        o.MeasuredCols.AddRange(cols.ToDArr());
                    }
                }
                catch { }
            }

            try { CvOperatorSet.ClearMetrologyModel(mh); } catch { }
            MarkInitialized();
        }

        public CvXLDCont GetMetrologyObjectMeasures(CvTuple index, string transition,
            out CvTuple row, out CvTuple column)
        {
            return GetMetrologyObjectMeasures(CvCompatUtil.ToStr(index, "all"), transition, out row, out column);
        }

        public CvXLDCont GetMetrologyObjectMeasures(string index, string transition,
            out CvTuple row, out CvTuple column)
        {
            List<double> rr = new List<double>(), cc = new List<double>();
            foreach (MetrologyObject o in SelectedObjects(index))
            {
                rr.AddRange(o.MeasuredRows);
                cc.AddRange(o.MeasuredCols);
            }
            row = CvCompatUtil.ToTuple(rr);
            column = CvCompatUtil.ToTuple(cc);
            return CvCompatUtil.ToContour(rr, cc);
        }

        public CvTuple GetMetrologyObjectResult(CvTuple index, CvTuple instance,
            CvTuple genParamName, CvTuple genParamValue)
        {
            return GetMetrologyObjectResult(
                CvCompatUtil.ToInt(index), CvCompatUtil.ToStr(instance, "all"),
                genParamName, genParamValue);
        }

        public CvTuple GetMetrologyObjectResult(int index, string instance,
            CvTuple genParamName, CvTuple genParamValue)
        {
            List<MetrologyObject> objects = new List<MetrologyObject>(SelectedObjects(index <= 0 ? "all" : index.ToString()));
            if (objects.Count == 0) return new CvTuple();
            List<double> values = new List<double>();
            foreach (MetrologyObject o in objects)
                values.AddRange(o.Result.Length > 0 ? o.Result : o.Params);
            return CvCompatUtil.ToTuple(values);
        }

        public CvXLDCont GetMetrologyObjectResultContour(CvTuple index, CvTuple instance, double resolution)
        {
            return GetMetrologyObjectResultContour(CvCompatUtil.ToInt(index), CvCompatUtil.ToStr(instance, "all"), resolution);
        }

        public CvXLDCont GetMetrologyObjectResultContour(int index, string instance, double resolution)
        {
            List<MetrologyObject> objects = new List<MetrologyObject>(SelectedObjects(index <= 0 ? "all" : index.ToString()));
            CvXLDCont contour = new CvXLDCont();
            double[] vals = new double[0];
            if (objects.Count > 0) vals = objects[0].Result.Length > 0 ? objects[0].Result : objects[0].Params;
            try
            {
                if (objects.Count > 0 && objects[0].Shape == "line" && vals.Length >= 4)
                    contour.GenContourPolygonXld(
                        new CvTuple(new[] { vals[0], vals[2] }),
                        new CvTuple(new[] { vals[1], vals[3] }));
                else if (objects.Count > 0 && objects[0].Shape == "circle" && vals.Length >= 3)
                    contour.GenCircleContourXld(vals[0], vals[1], vals[2], 0, 2 * Math.PI, "positive", resolution);
                else if (objects.Count > 0 && vals.Length >= 5)
                    contour.GenRectangle2ContourXld(vals[0], vals[1], vals[2], vals[3], vals[4]);
            }
            catch { }
            return contour;
        }

        #endregion

        public CvMetrologyModel Clone()
        {
            CvMetrologyModel copy = new CvMetrologyModel();
            copy._imageWidth = _imageWidth;
            copy._imageHeight = _imageHeight;
            foreach (MetrologyObject o in _objects)
            {
                MetrologyObject c = new MetrologyObject
                {
                    Shape = o.Shape,
                    Params = (double[])o.Params.Clone(),
                    Result = (double[])o.Result.Clone(),
                    MeasureLength1 = o.MeasureLength1, MeasureLength2 = o.MeasureLength2,
                    MeasureSigma = o.MeasureSigma, MeasureThreshold = o.MeasureThreshold
                };
                c.MeasuredRows.AddRange(o.MeasuredRows);
                c.MeasuredCols.AddRange(o.MeasuredCols);
                foreach (var kv in o.ParamsByName) c.ParamsByName[kv.Key] = kv.Value;
                copy._objects.Add(c);
            }
            copy.Handle = CvCompatUtil.NewHandle();
            return copy;
        }

        public static CvMetrologyModel Deserialize(Stream stream)
        {
            CvMetrologyModel m = new CvMetrologyModel();
            if (stream == null) return m;
            try
            {
                using (BinaryReader br = new BinaryReader(stream, Encoding.UTF8, true))
                {
                    m._imageWidth = br.ReadInt32();
                    m._imageHeight = br.ReadInt32();
                    int count = br.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        MetrologyObject o = new MetrologyObject();
                        o.Shape = br.ReadString();
                        int n = br.ReadInt32();
                        o.Params = new double[n];
                        for (int k = 0; k < n; k++) o.Params[k] = br.ReadDouble();
                        o.MeasureLength1 = br.ReadDouble();
                        o.MeasureLength2 = br.ReadDouble();
                        o.MeasureSigma = br.ReadDouble();
                        o.MeasureThreshold = br.ReadDouble();
                        m._objects.Add(o);
                    }
                }
            }
            catch { }
            if (m.Handle == IntPtr.Zero) m.Handle = CvCompatUtil.NewHandle();
            return m;
        }

        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
            CvSer.AddFromSerialize(info, Serialize);
        }

        public void Serialize(Stream stream)
        {
            if (stream == null) return;
            using (BinaryWriter bw = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                bw.Write(_imageWidth);
                bw.Write(_imageHeight);
                bw.Write(_objects.Count);
                foreach (MetrologyObject o in _objects)
                {
                    bw.Write(o.Shape);
                    bw.Write(o.Params.Length);
                    foreach (double v in o.Params) bw.Write(v);
                    bw.Write(o.MeasureLength1);
                    bw.Write(o.MeasureLength2);
                    bw.Write(o.MeasureSigma);
                    bw.Write(o.MeasureThreshold);
                }
            }
        }
    }
}
