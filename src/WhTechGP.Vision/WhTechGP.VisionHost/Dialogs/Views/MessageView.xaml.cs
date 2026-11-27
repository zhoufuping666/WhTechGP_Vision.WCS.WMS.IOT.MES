using MahApps.Metro.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using VM.Start.Common.Enums;
using VM.Start.Common.Provide;
using VM.Start.Dialogs.ViewModels;
using VM.Start.Localization;


namespace VM.Start.Dialogs.Views
{
    /// <summary>
    /// MessageView.xaml 的交互逻辑
    /// </summary>
    public partial class MessageView : MetroWindow
    {
        public MessageView()
        {
            InitializeComponent();
            DataContext = new MessageViewModel();
        }
        private static MessageView _instance;
        public static MessageView Ins
        {
            get
            {
                Application.Current.Dispatcher.Invoke(() => { _instance = new MessageView(); });
                return _instance;
            }
        }

        private MessageBoxButton _MessageBoxButton;
        public void MessageBoxShow(string msg, eMsgType msgType = eMsgType.Info, MessageBoxButton messageBoxButton = MessageBoxButton.OK, bool allowClose = true)
        {
            Application.Current.Dispatcher.Invoke(new Action(() =>
            {
                try
                {
                    _fallbackConfirmed = false;
                    var vm = DataContext as MessageViewModel;
                    if (allowClose == false)
                    {
                        vm.ConfirmVisibility = Visibility.Collapsed;
                        vm.IsCloseButtonEnabled = false;
                        vm.IsMinButtonEnabled = false;
                    }
                    _MessageBoxButton = messageBoxButton;
                    vm.Message = msg;
                    this.Topmost = true;
                    switch (messageBoxButton)
                    {
                        case MessageBoxButton.OK:
                            vm.ConfirmVisibility = Visibility.Visible;
                            vm.CancelVisibility = Visibility.Hidden;
                            break;
                        case MessageBoxButton.OKCancel:
                            vm.ConfirmVisibility = Visibility.Visible;
                            vm.CancelVisibility = Visibility.Visible;
                            break;
                        case MessageBoxButton.YesNoCancel:
                            break;
                        case MessageBoxButton.YesNo:
                            break;
                        default:
                            break;
                    }
                    switch (msgType)
                    {
                        case eMsgType.Info:
                            vm.ToolBarMsg = Resource.Info;
                            SetIcon(vm, "Info.png");
                            break;
                        case eMsgType.Warn:
                            vm.ToolBarMsg = Resource.Warn;
                            SetIcon(vm, "Warn.png");
                            break;
                        case eMsgType.Error:
                            vm.ToolBarMsg = Resource.Error;
                            SetIcon(vm, "Error.png");
                            break;
                        default:
                            break;
                    }
                    ShowDialog();
                }
                catch (Exception ex)
                {
                    // 原来这里是空 catch：只要窗口构造/显示出一点问题，调用方拿到的 DialogResult
                    // 就是 null，表现为「点了菜单没反应」，且日志里一点线索都没有。
                    Logger.GetExceptionMsg(ex, "提示框显示失败", ShowDialog: false);
                    Logger.AddLog("提示框显示失败：" + ex.Message, eMsgType.Error);
                    try
                    {
                        // 兜底：用系统消息框保证「确认/取消」语义不丢
                        var r = MessageBox.Show(
                            msg,
                            string.IsNullOrEmpty(msgType.ToString()) ? "提示" : msgType.ToString(),
                            messageBoxButton,
                            msgType == eMsgType.Error ? MessageBoxImage.Error
                                : msgType == eMsgType.Warn ? MessageBoxImage.Warning
                                : MessageBoxImage.Information);
                        if (r == MessageBoxResult.OK || r == MessageBoxResult.Yes)
                            _fallbackConfirmed = true;
                    }
                    catch
                    {
                    }
                }
            }));

        }

        /// <summary>
        /// 弹窗失败时用系统消息框兜底的结果。<see cref="DialogResult"/> 只能在 ShowDialog 期间赋值，
        /// 原生消息框路径下改用这个标记，调用方（原业务代码）按 DialogResult 读不到时再看它。
        /// </summary>
        private bool _fallbackConfirmed;

        /// <summary>弹窗失败、改用系统消息框时，用户是否点了确认。</summary>
        public bool FallbackConfirmed => _fallbackConfirmed;

        /// <summary>图标加载单独兜住：图片缺失/URI 异常不应连带整个提示框都弹不出来。</summary>
        private static void SetIcon(MessageViewModel vm, string fileName)
        {
            try
            {
                vm.Icon = new BitmapImage(
                    new Uri("pack://application:,,,/VM.Start;component/Assets/Images/" + fileName, UriKind.Absolute));
            }
            catch (Exception ex)
            {
                Logger.GetExceptionMsg(ex, "提示框图标加载失败：" + fileName, ShowDialog: false);
            }
        }

        private void btnConfirm_Click(object sender, RoutedEventArgs e)
        {
            switch (_MessageBoxButton)
            {
                case MessageBoxButton.OK:
                    this.DialogResult = true;
                    break;
                case MessageBoxButton.OKCancel:
                    this.DialogResult = true;
                    break;
                case MessageBoxButton.YesNoCancel:
                    break;
                case MessageBoxButton.YesNo:
                    break;
                default:
                    break;
            }

        }

        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            switch (_MessageBoxButton)
            {
                case MessageBoxButton.OK:
                    this.DialogResult = false;
                    break;
                case MessageBoxButton.OKCancel:
                    this.DialogResult = false;
                    break;
                case MessageBoxButton.YesNoCancel:
                    break;
                case MessageBoxButton.YesNo:
                    break;
                default:
                    break;
            }
        }
        private void MetroWindow_PreviewKeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                btnConfirm_Click(null, null);
            }
            else if (e.Key == Key.Escape)
            {
                btnCancel_Click(null, null);
            }
        }
    }
}