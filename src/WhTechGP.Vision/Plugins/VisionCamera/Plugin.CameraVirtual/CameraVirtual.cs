using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using OpenCvDotNet;
using VM.Start.Attributes;
using VM.Start.Common.Enums;
using VM.Start.Common.Provide;
using VM.Start.Core;
using VM.Start.Models;
using WhTechGP.Core.Simulation;

namespace Plugin.CameraVirtual
{
    /// <summary>
    /// 虚拟相机（仿真专用）。
    /// <para>
    /// 不依赖任何厂商 SDK：按文件名顺序循环读取 <see cref="ImageFolder"/> 下的图片，
    /// 没有图片时自动生成一张带时间戳的示例图，保证新机器装完就能把视觉流程跑起来。
    /// </para>
    /// <para>
    /// 只在全局仿真开启时采集。这样“仿真”不是一句口号：真实相机被基类拦截，
    /// 虚拟相机明确只在仿真下工作，操作员不会把演示结果当成真机结果。
    /// </para>
    /// </summary>
    [Category("相机")]
    [DisplayName("虚拟相机（仿真）")]
    [Serializable]
    public class CameraVirtual : CameraBase
    {
        private static readonly string[] SupportedExtensions =
        {
            ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff"
        };

        private string _imageFolder = Path.Combine(AppContext.BaseDirectory, "ConfigFile", "SimImages");
        private int _frameIntervalMs = 50;
        private int _frameIndex;

        public CameraVirtual() : base()
        {
        }

        /// <summary>虚拟设备：全局仿真开启时仍允许连接。</summary>
        [Browsable(false)]
        public override bool IsSimulationDevice => true;

        /// <summary>
        /// 日志前缀。基类 <c>Remarks</c> 未赋值时是空串，直接拼进日志会变成「: 虚拟相机已连接」，
        /// 现场看日志时不容易定位是哪个设备的输出。
        /// </summary>
        private string Tag => string.IsNullOrWhiteSpace(Remarks) ? "虚拟相机" : Remarks;

        [Category("相机"), DisplayName("图片目录"),
         Description("按文件名顺序循环读取；目录为空时自动生成一张示例图。")]
        public string ImageFolder
        {
            get { return _imageFolder; }
            set { _imageFolder = value; }
        }

        [Category("相机"), DisplayName("帧间隔(ms)"),
         Description("模拟相机节拍，0 表示不等待。默认 50ms。")]
        public int FrameIntervalMs
        {
            get { return _frameIntervalMs; }
            set { _frameIntervalMs = Math.Max(0, value); }
        }

        public override List<CameraInfoModel> SearchCameras()
        {
            return new List<CameraInfoModel>
            {
                new CameraInfoModel
                {
                    SerialNO = "SIM-001",
                    CameraIP = "127.0.0.1",
                    CamName = "虚拟相机",
                    MaskName = "SIM-001",
                    Connected = false,
                }
            };
        }

        public override void ConnectDev()
        {
            base.ConnectDev();

            if (string.IsNullOrWhiteSpace(SerialNo))
                SerialNo = "SIM-001";

            CameraType = "虚拟相机";
            EnsureSampleImage();

            WidthMax = 1280;
            HeightMax = 960;
            Width = 1280;
            Height = 960;
            Connected = true;

            // 打印解析后的绝对路径与图片数量：用户最常犯的错是把图片放到源码根目录，
            // 而程序按 exe 目录读取，日志里给出绝对路径可一眼看出放错没有。
            var absoluteFolder = Path.GetFullPath(ImageFolder);
            var fileCount = GetImageFiles().Count;
            Logger.AddLog($"{Tag}: 虚拟相机已连接，图片目录 {absoluteFolder}，共 {fileCount} 张图片", eMsgType.Info);
            if (fileCount == 1 && File.Exists(Path.Combine(ImageFolder, "sim-sample.png")))
                Logger.AddLog($"{Tag}: 当前只有自动生成的示例图，请把现场图片放到 {absoluteFolder}", eMsgType.Warn);
        }

        public override void DisConnectDev()
        {
            Connected = false;
            base.DisConnectDev();
        }

        public override bool CaptureImage(bool byHand)
        {
            if (!SimulationRuntime.IsEnabled)
            {
                Logger.AddLog(
                    $"{Tag}: 虚拟相机仅在全局仿真模式下采集，请先在偏好设置中开启全局仿真。",
                    eMsgType.Warn);
                // 采集模块在 CaptureImage 之后无条件 EventWait.WaitOne()，
                // 这条分支若不置位会把流程线程永久卡死（关仿真的常见场景）。
                SignalAcquisitionDone();
                return false;
            }

            try
            {
                if (!Connected)
                    ConnectDev();

                var files = GetImageFiles();
                if (files.Count == 0)
                {
                    EnsureSampleImage();
                    files = GetImageFiles();
                }

                if (files.Count == 0)
                {
                    Logger.AddLog($"{Tag}: 图片目录中没有可用图片：{ImageFolder}", eMsgType.Error);
                    return false;
                }

                // 多线程同时触发采集时，序号必须原子递增，否则会重复/跳过帧
                var index = Interlocked.Increment(ref _frameIndex) - 1;
                var path = files[index % files.Count];

                if (_frameIntervalMs > 0)
                    Thread.Sleep(_frameIntervalMs);

                var image = new CvImage(path);
                image.GetImageSize(out int width, out int height);

                Image = image;
                Width = width;
                Height = height;

                var handler = ImageGrab;
                handler?.Invoke(Image);

                return true;
            }
            catch (Exception ex)
            {
                Logger.AddLog($"{Tag}: 虚拟相机采集失败：{ex.Message}", eMsgType.Error);
                return false;
            }
            finally
            {
                // 成功/失败/异常都必须置位：采集模块的 EventWait.WaitOne() 没有超时，
                // 任何一条 return 漏掉都会让流程线程永久阻塞。集中在一处保证不会漏。
                SignalAcquisitionDone();
            }
        }

        /// <summary>
        /// 置位三个采集完成信号，与真实相机插件的采集回调语义一致。
        /// 所有退出路径统一走这里，避免任一分支漏掉导致采集模块永久等待。
        /// </summary>
        private void SignalAcquisitionDone()
        {
            EventWait.Set();
            SignalWait.Set();
            GetSignalWait.Set();
        }

        public override void SetGain(float value)
        {
            Gain = value;
        }

        public override void SetExposureTime(float value)
        {
            ExposeTime = value;
        }

        public override bool SetTriggerMode(eTrigMode mode)
        {
            TrigMode = mode;
            return true;
        }

        private List<string> GetImageFiles()
        {
            try
            {
                if (!Directory.Exists(ImageFolder))
                    return new List<string>();

                return Directory
                    .GetFiles(ImageFolder)
                    .Where(f => SupportedExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                Logger.AddLog($"{Tag}: 读取虚拟相机图片目录失败：{ex.Message}", eMsgType.Error);
                return new List<string>();
            }
        }

        /// <summary>
        /// 目录为空时生成一张 1280×960 的示例图。
        /// 目的不是“好看”，而是让首次部署的机器不用准备图片也能把流程跑通、验证界面。
        /// </summary>
        private void EnsureSampleImage()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(ImageFolder))
                    ImageFolder = Path.Combine(AppContext.BaseDirectory, "ConfigFile", "SimImages");

                Directory.CreateDirectory(ImageFolder);

                if (GetImageFiles().Count > 0)
                    return;

                var path = Path.Combine(ImageFolder, "sim-sample.png");

                using (var bitmap = new Bitmap(1280, 960, PixelFormat.Format24bppRgb))
                using (var graphics = Graphics.FromImage(bitmap))
                using (var titleFont = new Font("Microsoft YaHei", 56, FontStyle.Bold))
                using (var infoFont = new Font("Consolas", 24))
                {
                    graphics.Clear(Color.FromArgb(32, 34, 38));
                    graphics.DrawString("SIMULATION", titleFont, Brushes.Orange, 80, 360);
                    graphics.DrawString("Virtual Camera / " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                        infoFont, Brushes.White, 84, 470);
                    graphics.DrawString(" Replace images in: " + ImageFolder,
                        infoFont, Brushes.LightGray, 84, 520);

                    bitmap.Save(path, ImageFormat.Png);
                }

                Logger.AddLog($"{Tag}: 已生成虚拟相机示例图 {path}", eMsgType.Info);
            }
            catch (Exception ex)
            {
                Logger.AddLog($"{Tag}: 生成虚拟相机示例图失败：{ex.Message}", eMsgType.Warn);
            }
        }
    }
}
