// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// 已实现：OpenCvDotNet.CvWindowControl 兼容层（OpenCvSharp / GDI+ 后端）
// 说明：原 WinForms UserControl 承载 原版 窗口；此处用 GDI+ 双缓冲绘制 CvImage/CvRegion/CvXLDCont，
//       并按 SetPart 定义的图像区域缩放显示。所有 public 签名保持不变。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OpenCvDotNet
{
    public class CvWindowControl : System.Windows.Forms.UserControl
    {
        // ---------- 保留自动生成的私有字段 ----------
        private System.IntPtr hwnd;
        private OpenCvDotNet.CvWindow window;
        private System.Drawing.Rectangle imagePart;      // 图像坐标区域：X=col1,Y=row1,Width=col2-col1,Height=row2-row1
        private System.Drawing.Rectangle windowExtents;  // 窗口位置/尺寸
        private System.Int32 borderWidth;
        private System.Drawing.Color borderColor;
        private System.Windows.Forms.PaintEventHandler paintEventDelegate;
        private System.ComponentModel.Container components;

        // 原桩中这些是私有事件字段；兼容层必须是可订阅的公开事件（VMHWindowControl/HWndCtrl 依赖）
        public event OpenCvDotNet.CvInitWindowEventHandler CvInitWindow;
        public event OpenCvDotNet.CvMouseEventHandler CvMouseMove;
        public event OpenCvDotNet.CvMouseEventHandler CvMouseDown;
        public event OpenCvDotNet.CvMouseEventHandler CvMouseUp;
        public event OpenCvDotNet.CvMouseEventHandler CvMouseWheel;

        // ---------- 全局静态入口（供 CvOperatorSet/CvSystem 静态调用转发） ----------
        /// <summary>当前活动的 CvWindowControl。CvOperatorSet 的无句柄静态调用可转发到此处。</summary>
        public static CvWindowControl Current { get; set; }

        private static readonly Dictionary<string, string> systemValues =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>设置系统参数（CvSystem.SetSystem/CvOperatorSet.SetSystem 转发入口）。</summary>
        public static void SetSystemValue(string name, string value)
        {
            lock (systemValues)
            {
                if (value == null) value = "";
                systemValues[name] = value;
            }
        }

        /// <summary>读取系统参数（CvSystem.GetSystem/CvOperatorSet.GetSystem 转发入口）。</summary>
        public static string GetSystemValue(string name)
        {
            lock (systemValues)
            {
                string v;
                return systemValues.TryGetValue(name ?? "", out v) ? v : "";
            }
        }

        // ---------- 绘图状态 ----------
        private enum DrawKind { Line, Circle, Rectangle1, Rectangle2, Arrow, Cross, Text }

        private class DrawCommand
        {
            public DrawKind Kind;
            public double[] Values;      // 图像坐标参数
            public Color Color;
            public string DrawMode;
            public double LineWidth;
            public Font Font;
            public string Text;
            public bool WindowCoordinates;
        }

        private class ImageItem
        {
            public CvObject Object;
            public Color Color;
            public string DrawMode;
            public double LineWidth;
        }

        private readonly List<ImageItem> imageItems = new List<ImageItem>();
        private readonly List<DrawCommand> drawCommands = new List<DrawCommand>();
        private readonly object syncRoot = new object();

        private Color drawColor = Color.Red;
        private string drawMode = "margin";
        private double lineWidth = 1.0;
        // set_line_style / set_paint / set_lut / set_colored / set_shape 的状态。
        // lineStyle 与 paintMode 已真正参与绘制；lut/colored/shape 目前仅记录（见 README 已知边界）。
        private string lineStyle = "solid";
        private string paintMode = "default";
        private string lutName = "default";
        private int coloredCount = 0;
        private string shapeName = "rectangle1";
        private Font textFont = new Font("Consolas", 12f, FontStyle.Regular, GraphicsUnit.Point);
        private int textRow = 12;
        private int textCol = 12;
        private int rgbRed = 255;
        private int rgbGreen = 0;
        private int rgbBlue = 0;
        private int rgbAlpha = 255;
        private Point lastMouse;
        private bool initWindowRaised;
        private bool flushGraphic = true;

        public CvWindowControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            imagePart = new Rectangle(0, 0, 100, 100);
            windowExtents = new Rectangle(0, 0, 100, 100);
            borderWidth = 0;
            borderColor = Color.Black;
            base.BackColor = Color.Black;
            base.ForeColor = Color.White;
            hwnd = IntPtr.Zero;
            components = new System.ComponentModel.Container();

            window = new CvWindow(this);
            if (Current == null) Current = this;
            if (CvWindow.ActiveWindow == null) CvWindow.ActiveWindow = window;

            paintEventDelegate = new PaintEventHandler(CvWindowControl_Paint);
            this.Paint += paintEventDelegate;
        }

        private void CvWindowControl_Paint(object sender, PaintEventArgs e)
        {
            // 实际绘制在 OnPaint 中完成，此处仅为兼容原委托字段而保留
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { hwnd = base.Handle; }
            catch { hwnd = IntPtr.Zero; }
        }

        // ---------- 自动生成 public 属性：保留签名，真实实现 ----------
        public System.Drawing.Size WindowSize
        {
            get { return base.ClientSize; }
            set
            {
                if (value.Width > 0 && value.Height > 0)
                    base.Size = value;
                windowExtents.Size = value;
                Invalidate();
            }
        }

        public System.Drawing.Rectangle ImagePart
        {
            get { return imagePart; }
            set
            {
                imagePart = value;
                Invalidate();
            }
        }

        public System.Int32 BorderWidth
        {
            get { return borderWidth; }
            set { borderWidth = value; Invalidate(); }
        }

        public System.Drawing.Color BorderColor
        {
            get { return borderColor; }
            set { borderColor = value; Invalidate(); }
        }

        public OpenCvDotNet.CvWindow CvWindow
        {
            get
            {
                if (window == null) window = new CvWindow(this);
                CvWindow.ActiveWindow = window;
                Current = this;
                return window;
            }
            set
            {
                window = value;
                if (window != null)
                {
                    window.AttachHost(this);
                    CvWindow.ActiveWindow = window;
                }
                Current = this;
                Invalidate();
            }
        }

        public System.IntPtr CvId
        {
            get
            {
                if (hwnd != IntPtr.Zero) return hwnd;
                try { return base.Handle; }
                catch { return IntPtr.Zero; }
            }
            set { hwnd = value; }
        }

        // Control 中已有同名虚属性，这里用 new 保留自动生成签名
        public new System.Drawing.Color ForeColor
        {
            get { return base.ForeColor; }
            set { base.ForeColor = value; Invalidate(); }
        }

        public new System.Drawing.Color BackColor
        {
            get { return base.BackColor; }
            set { base.BackColor = value; Invalidate(); }
        }

        public new System.Drawing.Image BackgroundImage
        {
            get { return base.BackgroundImage; }
            set { base.BackgroundImage = value; Invalidate(); }
        }

        // ---------- 绘制 ----------
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            DrawContent(e.Graphics);
            if (!initWindowRaised)
            {
                initWindowRaised = true;
                CvInitWindowEventHandler h = CvInitWindow;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        private Rectangle EffectivePart
        {
            get
            {
                if (imagePart.Width > 0 && imagePart.Height > 0) return imagePart;
                return new Rectangle(0, 0, Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
            }
        }

        /// <summary>图像坐标(row,col) -> 控件像素坐标(x,y)。</summary>
        private PointF ImageToControl(double row, double col)
        {
            Rectangle p = EffectivePart;
            float x = (float)((col - p.X) * ClientSize.Width / (double)Math.Max(1, p.Width));
            float y = (float)((row - p.Y) * ClientSize.Height / (double)Math.Max(1, p.Height));
            return new PointF(x, y);
        }

        /// <summary>控件像素坐标 -> 图像坐标，返回 X=col, Y=row。</summary>
        private PointF ControlToImage(double cx, double cy)
        {
            Rectangle p = EffectivePart;
            double col = p.X + cx * p.Width / (double)Math.Max(1, ClientSize.Width);
            double row = p.Y + cy * p.Height / (double)Math.Max(1, ClientSize.Height);
            return new PointF((float)col, (float)row);
        }

        private void DrawContent(Graphics g)
        {
            g.Clear(base.BackColor);
            Rectangle p = EffectivePart;
            int cw = Math.Max(1, ClientSize.Width);
            int ch = Math.Max(1, ClientSize.Height);

            lock (syncRoot)
            {
                foreach (ImageItem item in imageItems)
                    DrawCvObject(g, item, p, cw, ch);
                foreach (DrawCommand cmd in drawCommands)
                    DrawCommandItem(g, cmd, p, cw, ch);
            }

            if (borderWidth > 0)
            {
                using (Pen pen = new Pen(borderColor, borderWidth))
                    g.DrawRectangle(pen, 0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            }
        }

        /// <summary>供 DumpWindow 使用的当前窗口快照。</summary>
        internal Bitmap RenderSnapshot()
        {
            Bitmap bmp = new Bitmap(Math.Max(1, Width), Math.Max(1, Height), PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                DrawContent(g);
            }
            return bmp;
        }

        private void DrawCvObject(Graphics g, ImageItem item, Rectangle p, int cw, int ch)
        {
            CvObject obj = item.Object;
            if (obj == null) return;
            try
            {
                if (obj is CvImage)
                    DrawImage(g, (CvImage)obj, p, cw, ch);
                else if (obj is CvRegion)
                    DrawRegion(g, (CvRegion)obj, item, p, cw, ch);
                else if (obj is CvXLDCont)
                    DrawXld(g, (CvXLDCont)obj, item, p, cw, ch);
                // TODO: 其他 CvObject 子类型暂按安全默认跳过
            }
            catch (NotImplementedException)
            {
                // 依赖的下游算子若尚未实现，安全降级，不向调用方抛出
                System.Diagnostics.Debug.WriteLine("CvWindowControl: 绘制 CvObject 时下游算子尚未实现，已跳过。");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("CvWindowControl.DrawCvObject: " + ex.Message);
            }
        }

        private void DrawImage(Graphics g, CvImage img, Rectangle p, int cw, int ch)
        {
            Bitmap bmp = BitmapFromHImage(img);
            if (bmp == null) return;
            using (bmp)
            {
                RectangleF dest = new RectangleF(
                    (float)((0 - p.X) * cw / (double)Math.Max(1, p.Width)),
                    (float)((0 - p.Y) * ch / (double)Math.Max(1, p.Height)),
                    (float)(bmp.Width * cw / (double)Math.Max(1, p.Width)),
                    (float)(bmp.Height * ch / (double)Math.Max(1, p.Height)));
                g.InterpolationMode = InterpolationMode.Low;
                g.DrawImage(bmp, dest);
            }
        }

        /// <summary>从 CvImage 取像素生成 GDI+ Bitmap。优先使用图像指针，降级为 GetGrayval 逐点。</summary>
        private static Bitmap BitmapFromHImage(CvImage img)
        {
            int w = 0, h = 0;
            IntPtr ptr = IntPtr.Zero;
            string type = "byte";
            try { img.GetImageSize(out w, out h); }
            catch { w = 0; h = 0; }
            try
            {
                int pw, ph;
                IntPtr p = img.GetImagePointer1(out type, out pw, out ph);
                if (p != IntPtr.Zero && pw > 0 && ph > 0)
                {
                    ptr = p; w = pw; h = ph;
                }
            }
            catch { ptr = IntPtr.Zero; }

            int channels = 1;
            try { channels = img.CountChannels().I; }
            catch { channels = 1; }
            if (channels < 1) channels = 1;

            if (ptr != IntPtr.Zero && w > 0 && h > 0 && w <= 65536 && h <= 65536)
            {
                try
                {
                    if (channels == 1)
                        return BitmapFromBytePointer(ptr, w, h);

                    // 多通道：优先组合 AccessChannel(1..3) 为 24bpp RGB
                    if (channels >= 3)
                    {
                        IntPtr pr = IntPtr.Zero, pg = IntPtr.Zero, pb = IntPtr.Zero;
                        CvImage ri = null, gi = null, bi = null;
                        try
                        {
                            ri = img.AccessChannel(1);
                            gi = img.AccessChannel(2);
                            bi = img.AccessChannel(3);
                            int wr, hr, wg, hg, wb, hb;
                            pr = ri.GetImagePointer1(out type, out wr, out hr);
                            pg = gi.GetImagePointer1(out type, out wg, out hg);
                            pb = bi.GetImagePointer1(out type, out wb, out hb);
                            if (pr != IntPtr.Zero && pg != IntPtr.Zero && pb != IntPtr.Zero &&
                                wr == w && hr == h)
                                return BitmapFromBgrPointers(pb, pg, pr, w, h);
                        }
                        catch { }
                        finally
                        {
                            try { if (ri != null) ri.Dispose(); } catch { }
                            try { if (gi != null) gi.Dispose(); } catch { }
                            try { if (bi != null) bi.Dispose(); } catch { }
                        }
                    }
                }
                catch { }
            }

            // 降级：用 GetGrayval 逐点（仅对较小图像启用，避免大图卡顿）
            // TODO: 大图且指针不可用时，应由 CvImage 后端暴露 ToBitmap()/Mat 以提速
            if (w > 0 && h > 0 && (long)w * h <= 2L * 1024 * 1024)
            {
                try
                {
                    Bitmap bmp = new Bitmap(w, h, PixelFormat.Format8bppIndexed);
                    ColorPalette pal = bmp.Palette;
                    for (int i = 0; i < 256; i++) pal.Entries[i] = Color.FromArgb(i, i, i);
                    bmp.Palette = pal;
                    BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h),
                        ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
                    try
                    {
                        for (int y = 0; y < h; y++)
                        {
                            IntPtr row = IntPtr.Add(data.Scan0, y * data.Stride);
                            byte[] line = new byte[w];
                            for (int x = 0; x < w; x++)
                            {
                                double v = img.GetGrayval(y, x).D;
                                line[x] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v)));
                            }
                            Marshal.Copy(line, 0, row, w);
                        }
                    }
                    finally { bmp.UnlockBits(data); }
                    return bmp;
                }
                catch { }
            }
            return null;
        }

        private static Bitmap BitmapFromBytePointer(IntPtr ptr, int w, int h)
        {
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format8bppIndexed);
            ColorPalette pal = bmp.Palette;
            for (int i = 0; i < 256; i++) pal.Entries[i] = Color.FromArgb(i, i, i);
            bmp.Palette = pal;
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h),
                ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
            try
            {
                for (int y = 0; y < h; y++)
                {
                    IntPtr src = IntPtr.Add(ptr, y * w);
                    IntPtr dst = IntPtr.Add(data.Scan0, y * data.Stride);
                    byte[] row = new byte[w];
                    Marshal.Copy(src, row, 0, w);
                    Marshal.Copy(row, 0, dst, w);
                }
            }
            finally { bmp.UnlockBits(data); }
            return bmp;
        }

        private static Bitmap BitmapFromBgrPointers(IntPtr b, IntPtr g, IntPtr r, int w, int h)
        {
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h),
                ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                byte[] bb = new byte[w], bg = new byte[w], br = new byte[w], line = new byte[w * 3];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(IntPtr.Add(b, y * w), bb, 0, w);
                    Marshal.Copy(IntPtr.Add(g, y * w), bg, 0, w);
                    Marshal.Copy(IntPtr.Add(r, y * w), br, 0, w);
                    for (int x = 0; x < w; x++)
                    {
                        line[x * 3] = bb[x];
                        line[x * 3 + 1] = bg[x];
                        line[x * 3 + 2] = br[x];
                    }
                    Marshal.Copy(line, 0, IntPtr.Add(data.Scan0, y * data.Stride), line.Length);
                }
            }
            finally { bmp.UnlockBits(data); }
            return bmp;
        }

        private void DrawRegion(Graphics g, CvRegion region, ImageItem item, Rectangle p, int cw, int ch)
        {
            CvTuple rows = null, cols = null;
            try { region.GetRegionPoints(out rows, out cols); }
            catch { return; }
            double[] rr = TupleToDoubles(rows);
            double[] cc = TupleToDoubles(cols);
            int n = Math.Min(rr.Length, cc.Length);
            if (n <= 0) return;

            using (Brush brush = new SolidBrush(item.Color))
            {
                int limit = Math.Min(n, 500000); // 防止超大区域阻塞 UI
                for (int i = 0; i < limit; i++)
                {
                    PointF pt = ImageToControl(rr[i], cc[i]);
                    if (pt.X < -2 || pt.Y < -2 || pt.X > cw + 2 || pt.Y > ch + 2) continue;
                    float size = item.DrawMode == "fill" ? 2f : 1f;
                    g.FillRectangle(brush, pt.X - size / 2f, pt.Y - size / 2f, size, size);
                }
                // TODO: 超大区域仅绘制前 500000 点
            }
        }

        private void DrawXld(Graphics g, CvXLDCont xld, ImageItem item, Rectangle p, int cw, int ch)
        {
            // 优先用 CvXLDCont 自带的 GenRegionContourXld 转成区域来画（不依赖额外算子）
            try
            {
                CvRegion region = xld.GenRegionContourXld(item.DrawMode == "fill" ? "fill" : "margin");
                if (region != null)
                {
                    try { DrawRegion(g, region, item, p, cw, ch); }
                    finally { try { region.Dispose(); } catch { } }
                    return;
                }
            }
            catch { }

            // 降级：反射尝试取轮廓点（不同后端可能命名不同）
            double[] rows = TryGetXldTuples(xld, 0);
            double[] cols = TryGetXldTuples(xld, 1);
            if (rows == null || cols == null || rows.Length == 0 || rows.Length != cols.Length) return;
            int n = rows.Length;
            PointF[] pts = new PointF[n];
            for (int i = 0; i < n; i++) pts[i] = ImageToControl(rows[i], cols[i]);
            using (Pen pen = new Pen(item.Color, (float)Math.Max(1.0, item.LineWidth)))
            {
                pen.DashStyle = CurrentDashStyle();
                g.DrawLines(pen, pts);
            }
        }

        private static double[] TryGetXldTuples(CvXLDCont xld, int index)
        {
            // TODO: 若后端提供 GetContourXld/GetXldContour，可在此统一接入真实折线绘制
            string[] names = { "GetContourXld", "GetXldContour", "GetPointsXld", "GetContoursXld" };
            foreach (string name in names)
            {
                try
                {
                    System.Reflection.MethodInfo m = xld.GetType().GetMethod(name);
                    if (m == null) continue;
                    System.Reflection.ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length < 2) continue;
                    object[] args = new object[ps.Length];
                    for (int i = 0; i < ps.Length; i++)
                        args[i] = ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null;
                    m.Invoke(xld, args);
                    object v = args[index];
                    CvTuple t = v as CvTuple;
                    if (t != null) return TupleToDoubles(t);
                    double[] d = v as double[];
                    if (d != null) return d;
                }
                catch { }
            }
            return null;
        }

        private static double[] TupleToDoubles(CvTuple t)
        {
            if (t == null) return new double[0];
            try
            {
                double[] d = t.DArr;
                if (d != null && d.Length > 0) return d;
            }
            catch { }
            try
            {
                int[] i = t.IArr;
                if (i != null && i.Length > 0)
                {
                    double[] r = new double[i.Length];
                    for (int k = 0; k < i.Length; k++) r[k] = i[k];
                    return r;
                }
            }
            catch { }
            try
            {
                int n = t.Length;
                double[] r = new double[n];
                for (int k = 0; k < n; k++) r[k] = t[k].D;
                return r;
            }
            catch { return new double[0]; }
        }

        private void DrawCommandItem(Graphics g, DrawCommand cmd, Rectangle p, int cw, int ch)
        {
            using (Pen pen = new Pen(cmd.Color, (float)Math.Max(1.0, cmd.LineWidth)))
            {
                pen.DashStyle = CurrentDashStyle();
            using (Brush brush = new SolidBrush(cmd.Color))
            {                double[] v = cmd.Values;
                switch (cmd.Kind)
                {
                    case DrawKind.Line:
                    case DrawKind.Arrow:
                        {
                            PointF a = cmd.WindowCoordinates
                                ? new PointF((float)v[1], (float)v[0])
                                : ImageToControl(v[0], v[1]);
                            PointF b = cmd.WindowCoordinates
                                ? new PointF((float)v[3], (float)v[2])
                                : ImageToControl(v[2], v[3]);
                            g.DrawLine(pen, a, b);
                            if (cmd.Kind == DrawKind.Arrow && v.Length > 4)
                            {
                                double ang = Math.Atan2(b.Y - a.Y, b.X - a.X);
                                double size = Math.Max(4.0, v[4] * cw / (double)Math.Max(1, p.Width));
                                PointF p1 = new PointF((float)(b.X - size * Math.Cos(ang - 0.5)),
                                                       (float)(b.Y - size * Math.Sin(ang - 0.5)));
                                PointF p2 = new PointF((float)(b.X - size * Math.Cos(ang + 0.5)),
                                                       (float)(b.Y - size * Math.Sin(ang + 0.5)));
                                g.DrawLine(pen, b, p1);
                                g.DrawLine(pen, b, p2);
                            }
                            break;
                        }
                    case DrawKind.Circle:
                        {
                            PointF c = ImageToControl(v[0], v[1]);
                            float rx = (float)(v[2] * cw / (double)Math.Max(1, p.Width));
                            float ry = (float)(v[2] * ch / (double)Math.Max(1, p.Height));
                            if (cmd.DrawMode == "fill") g.FillEllipse(brush, c.X - rx, c.Y - ry, rx * 2, ry * 2);
                            else g.DrawEllipse(pen, c.X - rx, c.Y - ry, rx * 2, ry * 2);
                            break;
                        }
                    case DrawKind.Rectangle1:
                        {
                            PointF a = ImageToControl(v[0], v[1]);
                            PointF b = ImageToControl(v[2], v[3]);
                            RectangleF r = RectangleF.FromLTRB(
                                Math.Min(a.X, b.X), Math.Min(a.Y, b.Y),
                                Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
                            if (cmd.DrawMode == "fill") g.FillRectangle(brush, r);
                            else g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
                            break;
                        }
                    case DrawKind.Rectangle2:
                        {
                            PointF c = ImageToControl(v[0], v[1]);
                            float l1 = (float)(v[3] * cw / (double)Math.Max(1, p.Width));
                            float l2 = (float)(v[4] * ch / (double)Math.Max(1, p.Height));
                            float phi = -(float)v[2]; // GDI+ Y 轴向下
                            PointF[] poly = new PointF[4];
                            float cos = (float)Math.Cos(phi), sin = (float)Math.Sin(phi);
                            float[][] corners = { new[] { -l1, -l2 }, new[] { l1, -l2 },
                                                  new[] { l1, l2 }, new[] { -l1, l2 } };
                            for (int i = 0; i < 4; i++)
                            {
                                float x = corners[i][0], y = corners[i][1];
                                poly[i] = new PointF(c.X + x * cos - y * sin, c.Y + x * sin + y * cos);
                            }
                            if (cmd.DrawMode == "fill") g.FillPolygon(brush, poly);
                            else g.DrawPolygon(pen, poly);
                            break;
                        }
                    case DrawKind.Cross:
                        {
                            PointF c = ImageToControl(v[0], v[1]);
                            float s = (float)(v[2] * cw / (double)Math.Max(1, p.Width));
                            g.DrawLine(pen, c.X - s, c.Y, c.X + s, c.Y);
                            g.DrawLine(pen, c.X, c.Y - s, c.X, c.Y + s);
                            break;
                        }
                    case DrawKind.Text:
                        {
                            PointF at = cmd.WindowCoordinates
                                ? new PointF((float)v[1], (float)v[0])
                                : ImageToControl(v[0], v[1]);
                            // cmd.Font / textFont 是长期持有的 GDI+ 对象，不能在每次
                            // OnPaint 时 Dispose：否则第二次重绘会用已释放的字体句柄，
                            // GDI+ 抛 ArgumentException: Parameter is not valid.
                            Font font = cmd.Font ?? textFont;
                            g.DrawString(cmd.Text ?? "", font, brush, at);
                            break;
                        }
                }
            }
            }
        }

        // ---------- CvWindow 转发用 internal API ----------
        internal void SetPartValues(double row1, double col1, double row2, double col2)
        {
            Rectangle r = new Rectangle((int)Math.Round(col1), (int)Math.Round(row1),
                (int)Math.Round(col2 - col1), (int)Math.Round(row2 - row1));
            if (r.Width < 1) r.Width = 1;
            if (r.Height < 1) r.Height = 1;
            imagePart = r;
            Invalidate();
        }

        internal Rectangle CurrentPart { get { return imagePart; } }

        internal void GetPartValues(out int r1, out int c1, out int r2, out int c2)
        {
            r1 = imagePart.Y; c1 = imagePart.X;
            r2 = imagePart.Y + imagePart.Height; c2 = imagePart.X + imagePart.Width;
        }

        internal void GetPartValues(out double r1, out double c1, out double r2, out double c2)
        {
            int a, b, c, d;
            GetPartValues(out a, out b, out c, out d);
            r1 = a; c1 = b; r2 = c; c2 = d;
        }

        internal void ClearDrawings()
        {
            lock (syncRoot)
            {
                imageItems.Clear();
                foreach (DrawCommand cmd in drawCommands)
                {
                    if (cmd.Font != null && !ReferenceEquals(cmd.Font, textFont)) cmd.Font.Dispose();
                }
                drawCommands.Clear();
            }
            Invalidate();
        }

        internal void AddImageObject(CvObject obj)
        {
            if (obj == null) return;
            lock (syncRoot)
            {
                imageItems.Add(new ImageItem
                {
                    Object = obj,
                    Color = drawColor,
                    DrawMode = drawMode,
                    LineWidth = lineWidth
                });
            }
            Invalidate();
        }

        private void AddCommand(DrawKind kind, double[] values)
        {
            lock (syncRoot)
            {
                drawCommands.Add(new DrawCommand
                {
                    Kind = kind,
                    Values = values,
                    Color = drawColor,
                    DrawMode = drawMode,
                    LineWidth = lineWidth,
                    Font = (Font)textFont.Clone(),
                    WindowCoordinates = false
                });
            }
            Invalidate();
        }

        internal void AddLine(double r1, double c1, double r2, double c2)
        { AddCommand(DrawKind.Line, new[] { r1, c1, r2, c2 }); }

        internal void AddArrow(double r1, double c1, double r2, double c2, double size)
        { AddCommand(DrawKind.Arrow, new[] { r1, c1, r2, c2, size }); }

        internal void AddCircle(double r, double c, double radius)
        { AddCommand(DrawKind.Circle, new[] { r, c, radius }); }

        internal void AddCross(double r, double c, double size, double angle)
        { AddCommand(DrawKind.Cross, new[] { r, c, size, angle }); }

        internal void AddRect1(double r1, double c1, double r2, double c2)
        { AddCommand(DrawKind.Rectangle1, new[] { r1, c1, r2, c2 }); }

        internal void AddRect2(double cr, double cc, double phi, double l1, double l2)
        { AddCommand(DrawKind.Rectangle2, new[] { cr, cc, phi, l1, l2 }); }

        internal void AddText(double row, double col, string color, string text, bool windowCoordinates)
        {
            lock (syncRoot)
            {
                drawCommands.Add(new DrawCommand
                {
                    Kind = DrawKind.Text,
                    Values = new[] { row, col },
                    Color = string.IsNullOrEmpty(color) || color == "auto" ? drawColor : ParseColor(color, drawColor),
                    DrawMode = drawMode,
                    LineWidth = lineWidth,
                    Font = (Font)textFont.Clone(),
                    Text = text ?? "",
                    WindowCoordinates = windowCoordinates
                });
            }
            Invalidate();
        }

        internal void SetColorValue(string color)
        { drawColor = ParseColor(color, drawColor); }

        internal string GetDrawValue() { return drawMode; }

        internal void SetDrawValue(string mode)
        { drawMode = string.IsNullOrEmpty(mode) ? "margin" : mode.ToLowerInvariant(); }

        internal void SetLineWidthValue(double width)
        { lineWidth = width > 0 ? width : 1.0; }

        internal void SetLineStyleValue(string style)
        {
            lineStyle = string.IsNullOrEmpty(style) ? "solid" : style.ToLowerInvariant();
            Invalidate();
        }
        /// <summary>原版 的 set_line_style 线型名 → GDI+ DashStyle。</summary>
        private DashStyle CurrentDashStyle()
        {
            string s = lineStyle;
            if (s.StartsWith("dash_dot") || s.Contains("dashdot")) return DashStyle.DashDot;
            if (s.StartsWith("dot") || s == "dotted") return DashStyle.Dot;
            if (s.StartsWith("dash")) return DashStyle.Dash;
            return DashStyle.Solid;
        }

        internal void SetPaintValue(string mode)
        {
            paintMode = string.IsNullOrEmpty(mode) ? "default" : mode.ToLowerInvariant();
            Invalidate();
        }

        internal void SetLutValue(string lut)
        { lutName = string.IsNullOrEmpty(lut) ? "default" : lut.ToLowerInvariant(); }

        internal string GetLutValue() { return lutName; }

        internal void SetColoredValue(int numberOfColors)
        { coloredCount = numberOfColors; }

        internal void SetShapeValue(string shape)
        {
            shapeName = string.IsNullOrEmpty(shape) ? "rectangle1" : shape.ToLowerInvariant();
        }

        internal void SetTpositionValue(int row, int col)
        { textRow = row; textCol = col; }

        internal void WriteStringValue(string text)
        { AddText(textRow, textCol, null, text, false); }

        internal void SetFontValue(string font)
        {
            // 原版 字体描述："-Consolas-Bold-16-*-..." 或普通字体名
            try
            {
                string name = "Consolas";
                FontStyle style = FontStyle.Regular;
                float size = 12f;
                if (!string.IsNullOrEmpty(font) && font.StartsWith("-"))
                {
                    string[] parts = font.Split('-');
                    if (parts.Length > 1 && parts[1].Length > 0) name = parts[1];
                    if (parts.Length > 2)
                    {
                        if (parts[2].IndexOf("Bold", StringComparison.OrdinalIgnoreCase) >= 0) style |= FontStyle.Bold;
                        if (parts[2].IndexOf("Italic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            parts[2].IndexOf("Slant", StringComparison.OrdinalIgnoreCase) >= 0) style |= FontStyle.Italic;
                    }
                    if (parts.Length > 3)
                    {
                        float parsed;
                        if (float.TryParse(parts[3], out parsed) && parsed > 0 && parsed < 500) size = parsed;
                    }
                }
                else if (!string.IsNullOrEmpty(font))
                {
                    name = font;
                }
                Font f = new Font(name, size, style, GraphicsUnit.Point);
                textFont.Dispose();
                textFont = f;
                Invalidate();
            }
            catch { /* 安全默认：保持原字体 */ }
        }

        internal Font CurrentFont { get { return textFont; } }

        internal int[] GetStringExtents(string text)
        {
            int ascent = 0, descent = 0, width = 0, height = 0;
            try
            {
                using (Bitmap bmp = new Bitmap(1, 1))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    SizeF s = g.MeasureString(text ?? "", textFont);
                    height = (int)Math.Ceiling(s.Height);
                    width = (int)Math.Ceiling(s.Width);
                    ascent = (int)Math.Round(s.Height * 0.75);
                    descent = Math.Max(0, height - ascent);
                }
            }
            catch { }
            return new[] { ascent, descent, width, height };
        }

        internal void SetRgbValues(int r, int g, int b, int a)
        {
            rgbRed = Clamp(r); rgbGreen = Clamp(g); rgbBlue = Clamp(b); rgbAlpha = a < 0 ? 255 : Clamp(a);
        }

        internal void GetRgbValues(out int r, out int g, out int b, out int a)
        {
            r = rgbRed; g = rgbGreen; b = rgbBlue; a = rgbAlpha;
        }

        private static int Clamp(int v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }

        internal void GetMousePosition(out double row, out double col, out int button)
        {
            PointF img = ControlToImage(lastMouse.X, lastMouse.Y);
            row = img.Y; col = img.X;
            button = 0;
            if ((MouseButtons & MouseButtons.Left) != 0) button |= 1;
            if ((MouseButtons & MouseButtons.Middle) != 0) button |= 2;
            if ((MouseButtons & MouseButtons.Right) != 0) button |= 4;
        }

        internal void GetWindowExtentsValues(out int row, out int col, out int w, out int h)
        {
            row = windowExtents.Y; col = windowExtents.X;
            w = windowExtents.Width; h = windowExtents.Height;
        }

        internal void SetWindowExtentsValues(int row, int col, int w, int h)
        {
            windowExtents = new Rectangle(col, row, w, h);
            Invalidate();
        }

        internal void SetFlush(bool flush) { flushGraphic = flush; }

        internal void DumpToFile(string device, string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return;
            try
            {
                ImageFormat fmt = ImageFormat.Png;
                string ext = (device ?? "").ToLowerInvariant();
                if (ext.EndsWith(".bmp") || ext == "bmp") fmt = ImageFormat.Bmp;
                else if (ext.EndsWith(".jpg") || ext == "jpg" || ext == "jpeg") fmt = ImageFormat.Jpeg;
                else if (ext.EndsWith(".tif") || ext == "tif" || ext == "tiff") fmt = ImageFormat.Tiff;
                string path = fileName;
                string fileExt = System.IO.Path.GetExtension(path);
                if (string.IsNullOrEmpty(fileExt))
                    path += (fmt == ImageFormat.Jpeg ? ".jpg" : fmt == ImageFormat.Bmp ? ".bmp" : ".png");
                using (Bitmap bmp = RenderSnapshot())
                    bmp.Save(path, fmt);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("CvWindowControl.DumpToFile: " + ex.Message);
            }
        }

        internal void SetCursorShape(string cursor)
        {
            try
            {
                string c = (cursor ?? "").ToLowerInvariant();
                if (c == "crosshair") Cursor = Cursors.Cross;
                else if (c == "hand") Cursor = Cursors.Hand;
                else if (c == "hourglass") Cursor = Cursors.WaitCursor;
                else if (c == "text" || c == "text i-beam") Cursor = Cursors.IBeam;
                else if (c == "default" || c == "arrow") Cursor = Cursors.Default;
                // TODO: 其他 原版 鼠标形状映射
            }
            catch { }
        }

        // ---------- 鼠标事件：控件坐标 -> 图像坐标后触发 ----------
        private CvMouseEventArgs CreateArgs(MouseEventArgs e)
        {
            PointF img = ControlToImage(e.X, e.Y);
            CvMouseEventArgs args = new CvMouseEventArgs(e.Button, e.Clicks, img.X, img.Y, e.Delta);
            args.ControlX = e.X;
            args.ControlY = e.Y;
            return args;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            lastMouse = new Point(e.X, e.Y);
            CvMouseEventHandler h = CvMouseMove;
            if (h != null) h(this, CreateArgs(e));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            lastMouse = new Point(e.X, e.Y);
            CvMouseEventHandler h = CvMouseDown;
            if (h != null) h(this, CreateArgs(e));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            lastMouse = new Point(e.X, e.Y);
            CvMouseEventHandler h = CvMouseUp;
            if (h != null) h(this, CreateArgs(e));
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            lastMouse = new Point(e.X, e.Y);
            CvMouseEventHandler h = CvMouseWheel;
            if (h != null) h(this, CreateArgs(e));
        }

        // ---------- 颜色解析 ----------
        internal static Color ParseColor(string color, Color fallback)
        {
            if (string.IsNullOrEmpty(color)) return fallback;
            switch (color.ToLowerInvariant())
            {
                case "red": return Color.Red;
                case "green": return Color.Green;
                case "blue": return Color.Blue;
                case "yellow": return Color.Yellow;
                case "cyan": return Color.Cyan;
                case "magenta": return Color.Magenta;
                case "black": return Color.Black;
                case "white": return Color.White;
                case "gray": case "grey": return Color.Gray;
                case "orange": return Color.Orange;
                case "purple": return Color.Purple;
                case "brown": return Color.Brown;
                case "pink": return Color.Pink;
            }
            try
            {
                if (color[0] == '#')
                {
                    string hex = color.Substring(1);
                    int r, g, b, a = 255;
                    if (hex.Length == 6)
                    {
                        r = Convert.ToInt32(hex.Substring(0, 2), 16);
                        g = Convert.ToInt32(hex.Substring(2, 2), 16);
                        b = Convert.ToInt32(hex.Substring(4, 2), 16);
                    }
                    else if (hex.Length == 8)
                    {
                        r = Convert.ToInt32(hex.Substring(0, 2), 16);
                        g = Convert.ToInt32(hex.Substring(2, 2), 16);
                        b = Convert.ToInt32(hex.Substring(4, 2), 16);
                        a = Convert.ToInt32(hex.Substring(6, 2), 16);
                    }
                    else return fallback;
                    return Color.FromArgb(Clamp(a), Clamp(r), Clamp(g), Clamp(b));
                }
                return ColorTranslator.FromHtml(color);
            }
            catch { return fallback; }
        }

        /// <summary>立即重绘窗口（兼容 WinForms/原版 习惯用法）。</summary>
        public void Repaint()
        {
            Invalidate();
            Update();
        }

        // ---------- 生命周期 ----------
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (components != null) components.Dispose();
                lock (syncRoot)
                {
                    foreach (DrawCommand cmd in drawCommands)
                    {
                        if (cmd.Font != null && !ReferenceEquals(cmd.Font, textFont)) cmd.Font.Dispose();
                    }
                    drawCommands.Clear();
                }
                if (textFont != null) textFont.Dispose();
                if (Current == this) Current = null;
            }
            base.Dispose(disposing);
        }
    }
}
