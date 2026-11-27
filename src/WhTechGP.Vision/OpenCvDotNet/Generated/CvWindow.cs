// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// 已实现：OpenCvDotNet.CvWindow 兼容层。CvWindow 是 CvWindowControl 的轻量包装，
// 所有图形/窗口操作转发到宿主的 GDI+ 绘制实现；无法实现的算子返回安全默认值并写 TODO。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class CvWindow : CvHandle
    {
        private object _callback;

        // 宿主控件（由 CvWindowControl 创建或 AttachHost 绑定）
        private CvWindowControl host;

        // 无宿主控件（独立窗口 / 无图形环境）时的自有状态：
        // 原版 的 CvWindow 无论是否真的创建了系统窗口，get_window_extents / get_part 都必须能读回设置值。
        private int _wRow, _wCol, _wWidth, _wHeight;
        private double _pRow1, _pCol1, _pRow2 = -1, _pCol2 = -1;
        private string _color = "black", _draw = "margin";
        private int _lineWidth = 1, _colored = 0;

        /// <summary>全局当前窗口。CvOperatorSet/CvSystem 的静态调用可转发到此处。</summary>
        public static CvWindow ActiveWindow { get; set; }

        // ---------- 构造函数：签名保持自动生成版本不变 ----------
        internal CvWindow(CvWindowControl control)
        {
            host = control;
            RegisterActive();
        }

        public CvWindow()
        {
            host = CvWindowControl.Current;
            RegisterActive();
        }

        public CvWindow(System.IntPtr handle)
        {
            host = CvWindowControl.Current;
            if (host != null && handle != IntPtr.Zero) host.CvId = handle;
            RegisterActive();
        }

        public CvWindow(OpenCvDotNet.CvHandle handle)
        {
            host = CvWindowControl.Current;
            RegisterActive();
        }

        public CvWindow(System.Int32 row, System.Int32 column, System.Int32 width, System.Int32 height, OpenCvDotNet.CvTuple fatherWindow, System.String mode, System.String machine)
        {
            OpenWindow(row, column, width, height, fatherWindow, mode, machine);
        }

        public CvWindow(System.Int32 row, System.Int32 column, System.Int32 width, System.Int32 height, System.IntPtr fatherWindow, System.String mode, System.String machine)
        {
            OpenWindow(row, column, width, height, fatherWindow, mode, machine);
        }

        private void RegisterActive()
        {
            if (ActiveWindow == null) ActiveWindow = this;
        }

        internal void AttachHost(CvWindowControl control)
        {
            host = control;
        }

        private CvWindowControl HostOrCurrent
        {
            get { return host ?? CvWindowControl.Current; }
        }

        // ---------- CvTuple 安全转换 ----------
        private static double ToDouble(CvTuple t)
        {
            try { return t == null ? 0.0 : t.D; }
            catch { return 0.0; }
        }

        private static int ToInt(CvTuple t)
        {
            try { return t == null ? 0 : t.I; }
            catch { return 0; }
        }

        private static string ToStringValue(CvTuple t)
        {
            try { return t == null ? "" : (t.S ?? ""); }
            catch { return ""; }
        }

        private static IntPtr ToIntPtr(CvTuple t)
        {
            try { return t == null ? IntPtr.Zero : t.IP; }
            catch { return IntPtr.Zero; }
        }

        private int[] FontExtents(string text)
        {
            CvWindowControl c = HostOrCurrent;
            return c == null ? new[] { 12, 3, 8, 15 } : c.GetStringExtents(text);
        }

        // ---------- 自动生成 public API：全部真实实现 ----------
        public void ClearWindow()
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.ClearDrawings();
        }

        public static void CloseWindow(OpenCvDotNet.CvWindow[] windowHandle)
        {
            if (windowHandle == null) return;
            foreach (CvWindow w in windowHandle)
            {
                if (w != null) w.CloseWindow();
            }
        }

        public void CloseWindow()
        {
            ClearWindow();
            if (ActiveWindow == this)
                ActiveWindow = CvWindowControl.Current == null ? null : CvWindowControl.Current.CvWindow;
        }

        public void DispArrow(OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2, OpenCvDotNet.CvTuple size)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddArrow(ToDouble(row1), ToDouble(column1), ToDouble(row2), ToDouble(column2), ToDouble(size));
        }

        public void DispArrow(System.Double row1, System.Double column1, System.Double row2, System.Double column2, System.Double size)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddArrow(row1, column1, row2, column2, size);
        }

        public void DispCircle(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple radius)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddCircle(ToDouble(row), ToDouble(column), ToDouble(radius));
        }

        public void DispCircle(System.Double row, System.Double column, System.Double radius)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddCircle(row, column, radius);
        }

        public void DispCross(OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, System.Double size, System.Double angle)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddCross(ToDouble(row), ToDouble(column), size, angle);
        }

        public void DispCross(System.Double row, System.Double column, System.Double size, System.Double angle)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddCross(row, column, size, angle);
        }

        public void DispLine(OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddLine(ToDouble(row1), ToDouble(column1), ToDouble(row2), ToDouble(column2));
        }

        public void DispLine(System.Double row1, System.Double column1, System.Double row2, System.Double column2)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddLine(row1, column1, row2, column2);
        }

        public void DispObj(OpenCvDotNet.CvObject objectVal)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddImageObject(objectVal);
        }

        /// <summary>显示图像（DispObj 的语义别名，兼容调用方）。</summary>
        public void DispImage(OpenCvDotNet.CvObject image)
        {
            DispObj(image);
        }

        public void DispRectangle1(OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddRect1(ToDouble(row1), ToDouble(column1), ToDouble(row2), ToDouble(column2));
        }

        public void DispRectangle1(System.Double row1, System.Double column1, System.Double row2, System.Double column2)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddRect1(row1, column1, row2, column2);
        }

        public void DispRectangle2(OpenCvDotNet.CvTuple centerRow, OpenCvDotNet.CvTuple centerCol, OpenCvDotNet.CvTuple phi, OpenCvDotNet.CvTuple length1, OpenCvDotNet.CvTuple length2)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddRect2(ToDouble(centerRow), ToDouble(centerCol), ToDouble(phi), ToDouble(length1), ToDouble(length2));
        }

        public void DispRectangle2(System.Double centerRow, System.Double centerCol, System.Double phi, System.Double length1, System.Double length2)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.AddRect2(centerRow, centerCol, phi, length1, length2);
        }

        public void DispText(OpenCvDotNet.CvTuple stringVal, System.String coordSystem, OpenCvDotNet.CvTuple row, OpenCvDotNet.CvTuple column, OpenCvDotNet.CvTuple color, OpenCvDotNet.CvTuple genParamName, OpenCvDotNet.CvTuple genParamValue)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null)
                c.AddText(ToDouble(row), ToDouble(column), ToStringValue(color), ToStringValue(stringVal), coordSystem == "window");
        }

        public void DispText(System.String stringVal, System.String coordSystem, System.Int32 row, System.Int32 column, System.String color, OpenCvDotNet.CvTuple genParamName, OpenCvDotNet.CvTuple genParamValue)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null)
                c.AddText(row, column, color, stringVal, coordSystem == "window");
        }

        public void DumpWindow(OpenCvDotNet.CvTuple device, System.String fileName)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.DumpToFile(ToStringValue(device), fileName);
        }

        public void DumpWindow(System.String device, System.String fileName)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.DumpToFile(device, fileName);
        }

        public OpenCvDotNet.CvImage DumpWindowImage()
        {
            // dump_window_image：抓取窗口当前完整内容（含叠加的图形），而非仅原始图像
            System.Drawing.Bitmap bmp = Snapshot();
            if (bmp == null) return new CvImage();
            try { return CvOperatorSet.ImageFromBitmap(bmp); }
            finally { bmp.Dispose(); }
        }

        /// <summary>抓取宿主控件的当前渲染结果；无绑定宿主时为 null。
        /// 这里只能用 host，不能退回 CvWindowControl.Current——否则 OpenWindow 建出的独立窗口会抓到别的控件。</summary>
        internal System.Drawing.Bitmap Snapshot()
        {
            return host == null ? null : host.RenderSnapshot();
        }

        public System.String GetDraw()
        {
            CvWindowControl c = HostOrCurrent;
            return c == null ? "margin" : c.GetDrawValue();
        }

        public OpenCvDotNet.CvTuple GetFontExtents(out OpenCvDotNet.CvTuple maxDescent, out OpenCvDotNet.CvTuple maxWidth, out OpenCvDotNet.CvTuple maxHeight)
        {
            int[] e = FontExtents("A");
            maxDescent = new CvTuple(e[1]);
            maxWidth = new CvTuple(e[2]);
            maxHeight = new CvTuple(e[3]);
            return new CvTuple(e[0]);
        }

        public System.Int32 GetFontExtents(out System.Int32 maxDescent, out System.Int32 maxWidth, out System.Int32 maxHeight)
        {
            int[] e = FontExtents("A");
            maxDescent = e[1];
            maxWidth = e[2];
            maxHeight = e[3];
            return e[0];
        }

        public void GetMposition(out System.Int32 row, out System.Int32 column, out System.Int32 button)
        {
            double r, c;
            int b;
            GetMpositionSubPix(out r, out c, out b);
            row = (int)Math.Round(r);
            column = (int)Math.Round(c);
            button = b;
        }

        public void GetMpositionSubPix(out System.Double row, out System.Double column, out System.Int32 button)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null)
                c.GetMousePosition(out row, out column, out button);
            else
            {
                row = 0; column = 0; button = 0;
            }
        }

        public void GetPart(out OpenCvDotNet.CvTuple row1, out OpenCvDotNet.CvTuple column1, out OpenCvDotNet.CvTuple row2, out OpenCvDotNet.CvTuple column2)
        {
            int r1, c1, r2, c2;
            GetPart(out r1, out c1, out r2, out c2);
            row1 = new CvTuple(r1);
            column1 = new CvTuple(c1);
            row2 = new CvTuple(r2);
            column2 = new CvTuple(c2);
        }

        public void GetPart(out System.Int32 row1, out System.Int32 column1, out System.Int32 row2, out System.Int32 column2)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null)
                c.GetPartValues(out row1, out column1, out row2, out column2);
            else
            {
                row1 = (int)Math.Round(_pRow1); column1 = (int)Math.Round(_pCol1);
                row2 = (int)Math.Round(_pRow2); column2 = (int)Math.Round(_pCol2);
            }
        }

        public void GetRgb(out OpenCvDotNet.CvTuple red, out OpenCvDotNet.CvTuple green, out OpenCvDotNet.CvTuple blue)
        {
            int r, g, b, a;
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.GetRgbValues(out r, out g, out b, out a);
            else { r = 255; g = 0; b = 0; }
            red = new CvTuple(r);
            green = new CvTuple(g);
            blue = new CvTuple(b);
        }

        public OpenCvDotNet.CvTuple GetStringExtents(OpenCvDotNet.CvTuple values, out OpenCvDotNet.CvTuple descent, out OpenCvDotNet.CvTuple width, out OpenCvDotNet.CvTuple height)
        {
            int[] e = FontExtents(ToStringValue(values));
            descent = new CvTuple(e[1]);
            width = new CvTuple(e[2]);
            height = new CvTuple(e[3]);
            return new CvTuple(e[0]);
        }

        public System.Int32 GetStringExtents(System.String values, out System.Int32 descent, out System.Int32 width, out System.Int32 height)
        {
            int[] e = FontExtents(values);
            descent = e[1];
            width = e[2];
            height = e[3];
            return e[0];
        }

        public void GetWindowExtents(out System.Int32 row, out System.Int32 column, out System.Int32 width, out System.Int32 height)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null)
                c.GetWindowExtentsValues(out row, out column, out width, out height);
            else
            {
                row = _wRow; column = _wCol; width = _wWidth; height = _wHeight;
            }
        }

        public void OpenWindow(System.Int32 row, System.Int32 column, System.Int32 width, System.Int32 height, OpenCvDotNet.CvTuple fatherWindow, System.String mode, System.String machine)
        {
            OpenWindow(row, column, width, height, ToIntPtr(fatherWindow), mode, machine);
        }

        public void OpenWindow(System.Int32 row, System.Int32 column, System.Int32 width, System.Int32 height, System.IntPtr fatherWindow, System.String mode, System.String machine)
        {
            _wRow = row; _wCol = column; _wWidth = width; _wHeight = height;
            if (_pRow2 < 0) { _pRow1 = 0; _pCol1 = 0; _pRow2 = height; _pCol2 = width; }
            // 只有显式给了父窗口才挂到宿主控件上；father=0 是独立顶层窗口，
            // 不能退回到 CvWindowControl.Current，否则会画到无关控件里。
            if (fatherWindow != IntPtr.Zero)
            {
                CvWindowControl c = HostOrCurrent;
                if (c != null)
                {
                    c.SetWindowExtentsValues(row, column, width, height);
                    c.CvId = fatherWindow;
                    AttachHost(c);
                }
            }
            ActiveWindow = this;
            // TODO: 独立弹窗（buffer/visible 子窗口）尚未实现独立宿主，暂复用当前控件绘制
        }

        public OpenCvDotNet.CvTuple QueryFont()
        {
            return new CvTuple(new string[]
            {
                "Consolas", "Arial", "Courier New", "Times New Roman", "Liberation Mono"
            });
        }

        public void SetColor(OpenCvDotNet.CvTuple color)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetColorValue(ToStringValue(color));
        }

        public void SetColor(System.String color)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetColorValue(color);
        }

        public void SetColored(System.Int32 numberOfColors)
        {
            _colored = numberOfColors;
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetColoredValue(numberOfColors);
        }

        public void SetDraw(System.String mode)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetDrawValue(mode);
        }

        public void SetFont(System.String font)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetFontValue(font);
        }

        public void SetLineStyle(OpenCvDotNet.CvTuple style)
        {
            SetLineStyle(ToStringValue(style));
        }

        public void SetLineStyle(System.String style)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetLineStyleValue(style);
        }

        public void SetLineWidth(System.Double width)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetLineWidthValue(width);
        }

        public void SetLut(OpenCvDotNet.CvTuple lookUpTable)
        {
            SetLut(ToStringValue(lookUpTable));
        }

        public void SetLut(System.String lookUpTable)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetLutValue(lookUpTable);
        }

        public void SetMshape(System.String cursor)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetCursorShape(cursor);
        }

        public void SetPaint(OpenCvDotNet.CvTuple mode)
        {
            SetPaint(ToStringValue(mode));
        }

        /// <summary>string 重载，兼容 GraphicsContext.ApplyContext 的 GC_PAINT 调用。</summary>
        public void SetPaint(System.String mode)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetPaintValue(mode);
        }

        public void SetPart(OpenCvDotNet.CvTuple row1, OpenCvDotNet.CvTuple column1, OpenCvDotNet.CvTuple row2, OpenCvDotNet.CvTuple column2)
        {
            _pRow1 = ToDouble(row1); _pCol1 = ToDouble(column1); _pRow2 = ToDouble(row2); _pCol2 = ToDouble(column2);
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetPartValues(ToDouble(row1), ToDouble(column1), ToDouble(row2), ToDouble(column2));
        }

        public void SetPart(System.Int32 row1, System.Int32 column1, System.Int32 row2, System.Int32 column2)
        {
            _pRow1 = row1; _pCol1 = column1; _pRow2 = row2; _pCol2 = column2;
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetPartValues(row1, column1, row2, column2);
        }

        /// <summary>double 重载，供缩放计算（非整数坐标）使用。</summary>
        public void SetPart(System.Double row1, System.Double column1, System.Double row2, System.Double column2)
        {
            _pRow1 = row1; _pCol1 = column1; _pRow2 = row2; _pCol2 = column2;
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetPartValues(row1, column1, row2, column2);
        }

        public void SetRgb(OpenCvDotNet.CvTuple red, OpenCvDotNet.CvTuple green, OpenCvDotNet.CvTuple blue)
        {
            CvWindowControl c = HostOrCurrent;
            if (c == null) return;
            int r, g, b, a;
            c.GetRgbValues(out r, out g, out b, out a);
            c.SetRgbValues(ToInt(red), ToInt(green), ToInt(blue), a);
        }

        public void SetRgb(System.Int32 red, System.Int32 green, System.Int32 blue)
        {
            CvWindowControl c = HostOrCurrent;
            if (c == null) return;
            int r, g, b, a;
            c.GetRgbValues(out r, out g, out b, out a);
            c.SetRgbValues(red, green, blue, a);
        }

        public void SetRgba(OpenCvDotNet.CvTuple red, OpenCvDotNet.CvTuple green, OpenCvDotNet.CvTuple blue, OpenCvDotNet.CvTuple alpha)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetRgbValues(ToInt(red), ToInt(green), ToInt(blue), ToInt(alpha));
        }

        public void SetRgba(System.Int32 red, System.Int32 green, System.Int32 blue, System.Int32 alpha)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetRgbValues(red, green, blue, alpha);
        }

        public void SetShape(System.String shape)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetShapeValue(shape);
        }

        public void SetShape(OpenCvDotNet.CvTuple shape)
        {
            SetShape(ToStringValue(shape));
        }

        public void SetTposition(System.Int32 row, System.Int32 column)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetTpositionValue(row, column);
        }

        public void SetWindowExtents(System.Int32 row, System.Int32 column, System.Int32 width, System.Int32 height)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.SetWindowExtentsValues(row, column, width, height);
        }

        public void WriteString(OpenCvDotNet.CvTuple stringVal)
        {
            WriteString(ToStringValue(stringVal));
        }

        public void WriteString(System.String stringVal)
        {
            CvWindowControl c = HostOrCurrent;
            if (c != null) c.WriteStringValue(stringVal);
        }

        // ---------- 兼容层扩展入口（供 CvOperatorSet/CvSystem 转发） ----------
        /// <summary>OverpaintRegion：用当前颜色叠加绘制区域。</summary>
        public void OverpaintRegion(OpenCvDotNet.CvRegion region)
        {
            DispObj(region);
        }

        /// <summary>设置系统参数（CvSystem.SetSystem/CvOperatorSet.SetSystem 转发入口）。</summary>
        public static void SetSystem(string name, string value)
        {
            CvWindowControl.SetSystemValue(name, value);
        }

        /// <summary>读取系统参数（CvSystem.GetSystem/CvOperatorSet.GetSystem 转发入口）。</summary>
        public static string GetSystem(string name)
        {
            return CvWindowControl.GetSystemValue(name);
        }

        /// <summary>到 IntPtr 的隐式转换，兼容 CvWindowId 等以句柄为类型的属性。</summary>
        public static implicit operator System.IntPtr(CvWindow window)
        {
            return window == null ? IntPtr.Zero : window.CvId;
        }

        /// <summary>当前窗口句柄。</summary>
        public System.IntPtr CvId
        {
            get { return host == null ? IntPtr.Zero : host.CvId; }
        }

        public new void Dispose()
        {
            if (ActiveWindow == this)
                ActiveWindow = CvWindowControl.Current == null ? null : CvWindowControl.Current.CvWindow;
            host = null;
            // 基类 Dispose 为未实现桩，此处安全清理，不调用
        }

        public new string ToString()
        {
            return "OpenCvDotNet.CvWindow";
        }
    }
}
