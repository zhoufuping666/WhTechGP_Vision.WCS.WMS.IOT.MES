using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ZXing;

class P
{
    static byte[] Rot90(byte[] src, int w, int h, int times)
    {
        if (times == 0) return src;
        byte[] cur = src; int cw = w, ch = h;
        for (int t = 0; t < times; t++)
        {
            var dst = new byte[cw * ch];
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                    dst[(cw - 1 - x) * ch + y] = cur[y * cw + x];
            cur = dst; int tmp = cw; cw = ch; ch = tmp;
        }
        return cur;
    }

    static int Main(string[] a)
    {
        foreach (var f in a)
        {
            using var bmp = new Bitmap(f);
            int w = bmp.Width, h = bmp.Height;
            using var g24 = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (var gr = Graphics.FromImage(g24)) gr.DrawImage(bmp, 0, 0, w, h);
            var d = g24.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            var rgb = new byte[d.Stride * h];
            Marshal.Copy(d.Scan0, rgb, 0, rgb.Length);
            g24.UnlockBits(d);

            var gray = new byte[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = y * d.Stride + x * 3;
                    gray[y * w + x] = (byte)((rgb[o] * 29 + rgb[o + 1] * 150 + rgb[o + 2] * 77) >> 8);
                }

            // 落盘灰度图，便于肉眼核对转换是否正确
            using (var gb = new Bitmap(w, h, PixelFormat.Format8bppIndexed))
            {
                var pal = gb.Palette; for (int i = 0; i < 256; i++) pal.Entries[i] = Color.FromArgb(i, i, i);
                gb.Palette = pal;
                var bd = gb.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
                var dstRow = new byte[bd.Stride];
                for (int y = 0; y < h; y++)
                {
                    Array.Copy(gray, y * w, dstRow, 0, w);
                    Marshal.Copy(dstRow, 0, IntPtr.Add(bd.Scan0, y * bd.Stride), w);
                }
                gb.UnlockBits(bd);
                gb.Save(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gray_" + System.IO.Path.GetFileNameWithoutExtension(f) + ".png"), ImageFormat.Png);
            }

            var reader = new BarcodeReaderGeneric();
            reader.Options.TryHarder = true;
            reader.Options.PossibleFormats = new[] { BarcodeFormat.QR_CODE };

            ZXing.Result r1 = null, r2 = null, r3 = null;
            for (int rot = 0; rot < 4 && r1 == null; rot++)
            {
                int rw = (rot % 2 == 0) ? w : h, rh = (rot % 2 == 0) ? h : w;
                var buf = Rot90(gray, w, h, rot);
                try { r1 = reader.Decode(new PlanarYUVLuminanceSource(buf, rw, rh, 0, 0, rw, rh, false)); }
                catch (Exception e) { Console.WriteLine("rot" + rot + " " + e.Message); }
            }
            try { r1 = reader.Decode(new PlanarYUVLuminanceSource(gray, w, h, 0, 0, w, h, false)); } catch (Exception e) { Console.WriteLine("P1 " + e.Message); }
            try { r2 = reader.Decode(new RGBLuminanceSource(rgb, w, h, RGBLuminanceSource.BitmapFormat.BGR24)); } catch (Exception e) { Console.WriteLine("P2 " + e.Message); }
            try { r3 = reader.Decode(new BitmapLuminanceSource(bmp)); } catch (Exception e) { Console.WriteLine("P3 " + e.Message); }
            Console.WriteLine($"{System.IO.Path.GetFileName(f)}: planar={(r1 == null ? "null" : r1.Text)} rgb={(r2 == null ? "null" : r2.Text)} bitmap={(r3 == null ? "null" : r3.Text)}");
        }
        return 0;
    }
}
