using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Management;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WhTechGP.Core.Licensing;
using VM.Start.Common;
using VM.Start.PersistentData;
using VM.Start.Common.Enums;
using VM.Start.Common.Helper;
using VM.Start.Common.Provide;
using VM.Start.Dialogs.ViewModels;

namespace VM.Start.Dialogs.Views
{
    /// <summary>
    /// EncryptionView.xaml 的交互逻辑
    /// </summary>
    public partial class EncryptionView : Window
    {
        #region Singleton
        private static readonly EncryptionView _instance = new EncryptionView();

        private EncryptionView()
        {
            InitializeComponent();
            LoadIcon();
            // 旧注册码算法保留兼容；新令牌使用更强的机器指纹
            LegacyMachineCode = getCpu() + GetDiskVolumeSerialNumber();
            MachineCode = MachineFingerprint.Value;
            tbMachineCode.Text = MachineFingerprint.DisplayCode + SystemConfig.Ins.ProbationNum.ToString("X2");
            License = MD5Provider.GetMD5String(LegacyMachineCode);
            ProbationLicense = DesEncrypt.Encrypt(LegacyMachineCode + SystemConfig.Ins.ProbationNum.ToString("X2"));
        }
        public static EncryptionView Ins
        {
            get { return _instance; }
        }

        #endregion

        #region Prop

        public string MachineCode;
        public string LegacyMachineCode;
        public static string License;
        public string ProbationLicense;
        private static int ProbationTimeLimit = 720;//一个月30*24=720
        public static bool RegisterSuccess = false;

        #endregion
        private void LoadIcon()
        {
            ImageBrush imageBrush = new ImageBrush();
            if (!File.Exists(SystemConfig.Ins.SoftwareIcoPath))
            {
                SystemConfig.Ins.SoftwareIcoPath = FilePaths.DefultSoftwareIcon;
            }
            imageBrush.ImageSource = new BitmapImage(new Uri(SystemConfig.Ins.SoftwareIcoPath, UriKind.Relative));
            bdImage.Background = imageBrush;
        }

        /// <summary>
        /// 试用期计时：到期只禁用流程运行并提示，不再由视觉插件结束宿主进程。
        /// </summary>
        public void ProbationTime()
        {
            if (LicenseGuard.IsActivated && LicenseGuard.Mode.StartsWith("Signed", StringComparison.Ordinal)) return;
            // 15 天试用按安装锚点判定，不再用旧版「运行小时累计」计时，避免两套时钟互相打架。
            if (TrialLicense.IsManagedTrial || LicenseGuard.Mode == "Trial") return;
            if (License == SystemConfig.Ins.License) return; // 永久授权无需计时

            Task.Run(async () =>
            {
                while (true)
                {
                    try
                    {
                        if (SystemConfig.Ins.ProbationTime > ProbationTimeLimit)
                        {
                            LicenseGuard.Deny("试用期已结束，请联系开发者。");
                            Application.Current?.Dispatcher.Invoke(() =>
                                MessageView.Ins.MessageBoxShow("软件已过试用期，请联系开发者！", eMsgType.Warn, MessageBoxButton.OKCancel));
                            break;
                        }

                        SystemConfig.Ins.ProbationTime++;
                        SystemConfig.Ins.SaveSystemConfig();
                        await Task.Delay(3600000);
                    }
                    catch (Exception ex)
                    {
                        Logger.GetExceptionMsg(ex);
                        break;
                    }
                }
            });
        }

        public bool ConfirmLicense()
        {
            try
            {
                LicenseGuard.Refresh();
                if (LicenseGuard.IsActivated)
                {
                    AboutViewModel.Ins.ActiveState = LicenseGuard.Mode == "Trial"
                        ? eActiveState.Probation
                        : eActiveState.Actived;
                    return true;
                }

                if (License == SystemConfig.Ins.License)
                {
                    LicenseGuard.MarkLegacyActivated();
                    AboutViewModel.Ins.ActiveState = eActiveState.Actived;
                    return true;
                }

                if (ProbationLicense == AnalysisProbationLicense(SystemConfig.Ins.ProbationLicense))
                {
                    // 试用期已耗尽：旧试用码即使仍能匹配机器，也不能再激活流程运行。
                    // 否则到期后只要打开一次【软件授权】窗口，ConfirmLicense 就会把闸门重新打开。
                    if (SystemConfig.Ins.ProbationTime > ProbationTimeLimit)
                    {
                        LicenseGuard.Deny("试用期已结束，请联系开发者。");
                        AboutViewModel.Ins.ActiveState = eActiveState.NotActived;
                        return false;
                    }
                    LicenseGuard.MarkLegacyActivated();
                    AboutViewModel.Ins.ActiveState = eActiveState.Probation;
                    return true;
                }

                AboutViewModel.Ins.ActiveState = eActiveState.NotActived;
                return false;
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex);
                return false;
            }
        }
        private string AnalysisProbationLicense(string probationLicense)
        {
            string str = "";
            try
            {
                if (probationLicense == null)
                {
                    str = probationLicense;
                    return str;
                }
                str = DesEncrypt.Decrypt(probationLicense);
                ProbationTimeLimit = int.Parse(str.Substring(str.Length - 2, 2), NumberStyles.HexNumber) * 24;
                str = str.Substring(0, str.Length - 2);
                str = DesEncrypt.Encrypt(str);
                return str;
            }
            catch (Exception)
            {
                return str;
            }
        }
        private void btnExit_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
        }
        /// <summary>
        /// 获取CPU的参数
        /// </summary>
        /// <returns></returns>
        public string getCpu()
        {
            string strCpu = null;
            ManagementClass myCpu = new ManagementClass("win32_Processor");
            ManagementObjectCollection myCpuConnection = myCpu.GetInstances();
            foreach (ManagementObject myObject in myCpuConnection)
            {
                strCpu = myObject.Properties["Processorid"].Value.ToString();
                break;
            }
            return strCpu.Substring(strCpu.Length-8, 8);
        }
        /// <summary>
        /// 获取硬盘的参数
        /// </summary>
        /// <returns></returns>
        public string GetDiskVolumeSerialNumber()
        {
            ManagementClass mc = new ManagementClass("Win32_NetworkAdapterConfiguration");
            ManagementObject disk = new ManagementObject("win32_logicaldisk.deviceid=\"c:\"");
            disk.Get();
            return disk.GetPropertyValue("VolumeSerialNumber").ToString();
        }
        #region 改善用户体验


        #endregion

        #region 无边框窗体拖动
        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            // 获取鼠标相对标题栏位置 
            Point position = e.GetPosition(this);
            // 如果鼠标位置在标题栏内，允许拖动 
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                if (position.X >= 0 && position.X < this.ActualWidth && position.Y >= 0 && position.Y < this.ActualHeight)
                {
                    this.DragMove();
                }
            }
        }

        #endregion

        private void btnRegister_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (tbRegistrationCode.Text != "")
                {
                    var code = tbRegistrationCode.Text.Trim();
                    if (LicenseToken.TryVerify(code, out var payload, out var tokenError))
                    {
                        SystemConfig.Ins.LicenseToken = code;
                        SystemConfig.Ins.SaveSystemConfig();
                        LicenseGuard.Refresh();
                        AboutViewModel.Ins.ActiveState = eActiveState.Actived;
                        Logger.AddLog($"软件授权成功：{payload.Customer}，有效期至 {payload.ExpiresUtc:yyyy-MM-dd}", eMsgType.Success);
                        MessageView.Ins.MessageBoxShow("注册成功！");
                        RegisterSuccess = true;
                        this.DialogResult = true;
                        return;
                    }

                    if (code == License)
                    {
                        MessageView.Ins.MessageBoxShow("注册成功！");
                        SystemConfig.Ins.License = tbRegistrationCode.Text;
                        SystemConfig.Ins.SaveSystemConfig();
                        AboutViewModel.Ins.ActiveState = eActiveState.Actived;
                        RegisterSuccess = true;
                        this.DialogResult = true;
                    }
                    else if (AnalysisProbationLicense(tbRegistrationCode.Text) == ProbationLicense)
                    {
                        MessageView.Ins.MessageBoxShow("试用码注册成功！");
                        SystemConfig.Ins.ProbationLicense = tbRegistrationCode.Text;
                        SystemConfig.Ins.ProbationTime = 0;
                        SystemConfig.Ins.SaveSystemConfig();
                        AboutViewModel.Ins.ActiveState = eActiveState.Probation;
                        RegisterSuccess = true;
                        this.DialogResult = true;
                    }
                    else
                    {
                        MessageView.Ins.MessageBoxShow("注册失败！", eMsgType.Warn);
                    }
                }
                else
                {
                    MessageView.Ins.MessageBoxShow("注册码为空！", eMsgType.Warn);
                }
            }
            catch (Exception ex)
            {
                MessageView.Ins.MessageBoxShow("注册码错误，注册失败！", eMsgType.Warn);
            }
        }

        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            this.Hide();
            e.Cancel = true;
            base.OnClosing(e);
        }

        private void window_Activated(object sender, EventArgs e)
        {
            tbRegistrationCode.Focus();
        }
    }
}