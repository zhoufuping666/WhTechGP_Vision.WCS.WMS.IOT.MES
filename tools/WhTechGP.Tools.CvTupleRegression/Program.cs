using System;
using System.IO;
using System.Windows.Forms;
using OpenCvDotNet;
using OpenCvSharp;
using VM.OpenCv.Config;

namespace CvTupleRegression
{
    internal static class Program
    {
        [STAThread]
        private static int Main()
        {
            int failed = 0;

            void Check(string name, bool ok, string detail = "")
            {
                Console.WriteLine((ok ? "PASS " : "FAIL ") + name + " " + detail);
                if (!ok) failed++;
            }

            try
            {
                var t = new CvTuple().TupleEqual("Win");
                Check("空元组在左/TupleEqual", t.TupleLength() == 0, "len=" + t.TupleLength());
            }
            catch (Exception ex) { Check("空元组在左/TupleEqual", false, ex.GetType().Name + ": " + ex.Message); }

            try
            {
                var t = new CvTuple(16).TupleEqual(new CvTuple());
                Check("空元组在右/TupleEqual", t.TupleLength() == 0, "len=" + t.TupleLength());
            }
            catch (Exception ex) { Check("空元组在右/TupleEqual", false, ex.GetType().Name + ": " + ex.Message); }

            try
            {
                var t = new CvTuple().TupleNotEqual("false");
                Check("空元组/TupleNotEqual", t.TupleLength() == 0, "len=" + t.TupleLength());
            }
            catch (Exception ex) { Check("空元组/TupleNotEqual", false, ex.GetType().Name + ": " + ex.Message); }

            try
            {
                var t = new CvTuple(1).TupleAdd(new CvTuple());
                Check("空元组/TupleAdd", t.TupleLength() == 0, "len=" + t.TupleLength());
            }
            catch (Exception ex) { Check("空元组/TupleAdd", false, ex.GetType().Name + ": " + ex.Message); }

            try
            {
                CvOperatorSet.GetSystem("operating_system", out var os);
                Check("GetSystem(operating_system)", os.S == "Windows 10", "value=" + os.S);
            }
            catch (Exception ex) { Check("GetSystem(operating_system)", false, ex.GetType().Name + ": " + ex.Message); }

            try
            {
                var fonts = new CvTuple();
                fonts[0] = "Consolas";
                fonts[1] = "Courier New";
                Check("越界索引赋值自动扩容", fonts.TupleLength() == 2 && fonts[1] == "Courier New",
                    "len=" + fonts.TupleLength());
            }
            catch (Exception ex) { Check("越界索引赋值自动扩容", false, ex.GetType().Name + ": " + ex.Message); }

            try
            {
                CvOperatorSet.OpenWindow(0, 0, 100, 100, new CvTuple(), "visible", "", out var hwnd);
                ShowTool.SetFont(hwnd, 16, "false", "false");
                Check("ShowTool.SetFont 不抛异常", true);
                ShowTool.SetMsg(hwnd, "TEST", "image", 10, 10, "green", "false");
                Check("ShowTool.SetMsg 不抛异常", true);
                CvOperatorSet.CloseWindow(hwnd);
            }
            catch (Exception ex) { Check("ShowTool.SetFont 不抛异常", false, ex.GetType().Name + ": " + ex.Message); }

            try
            {
                using (var host = new CvWindowControl())
                {
                    host.CreateControl();
                    CvWindowControl.Current = host;
                    CvOperatorSet.OpenWindow(0, 0, 200, 200, new CvTuple(host.Handle), "visible", "", out var hwnd);
                    ShowTool.SetFont(hwnd, 16, "false", "false");
                    ShowTool.SetMsg(hwnd, "TEXT", "image", 10, 10, "green", "false");
                    host.Invalidate(true);
                    host.Update();
                    host.Invalidate(true);
                    host.Update();
                    Check("文字命令连续两次重绘不抛异常", true);
                    CvOperatorSet.CloseWindow(hwnd);
                }
            }
            catch (Exception ex) { Check("文字命令连续两次重绘不抛异常", false, ex.GetType().Name + ": " + ex.Message); }

            // 中文路径读图：ImRead 在 Windows 上读不出非 ASCII 文件名，必须走字节解码
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "cvio-中文测试");
                Directory.CreateDirectory(dir);
                string srcFile = Path.Combine(dir, "仿真图_01.png");

                using (var m2 = new Mat(64, 80, MatType.CV_8UC3, new Scalar(30, 200, 40)))
                {
                    Cv2.ImEncode(".png", m2, out byte[] data);
                    File.WriteAllBytes(srcFile, data);
                }

                var img = new CvImage();
                img.ReadImage(srcFile);
                img.GetImageSize(out int w, out int h);
                Check("中文路径读图", img.IsInitialized() && w == 80 && h == 64, $"{w}x{h}");

                string dstFile = Path.Combine(dir, "结果图_中文目录.png");
                img.WriteImage("", 0, dstFile);
                var fi = new FileInfo(dstFile);
                Check("中文路径写图", fi.Exists && fi.Length > 0, fi.Exists ? fi.Length + "B" : "不存在");
            }
            catch (Exception ex) { Check("中文路径读图", false, ex.GetType().Name + ": " + ex.Message); }

            Console.WriteLine(failed == 0 ? "ALL PASS" : ("FAILED=" + failed));
            return failed;
        }
    }
}
