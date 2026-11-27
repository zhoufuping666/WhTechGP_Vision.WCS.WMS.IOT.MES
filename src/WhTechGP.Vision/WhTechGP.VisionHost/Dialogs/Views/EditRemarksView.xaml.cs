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
    public partial class EditRemarksView : MetroWindow
    {
        public EditRemarksView()
        {
            InitializeComponent();
            DataContext = new EditRemarksViewModel();
        }
        private static EditRemarksView _instance;
        public static EditRemarksView Ins
        {
            get
            {
                Application.Current.Dispatcher.Invoke(() => { _instance = new EditRemarksView(); });
                return _instance;
            }
        }

        public string MessageBoxShow(string message)
        {
            tbMessage.Text = message;
            var vm = DataContext as EditRemarksViewModel;
            Application.Current.Dispatcher.Invoke(new Action(() =>
            {
                try
                {
                    this.Topmost = true;
                    vm.ToolBarMsg = "编辑备注";
                    try
                    {
                        // 图标单独兜住：URI/图片有问题时不应连带整个输入框都弹不出来
                        vm.Icon = new BitmapImage(
                            new Uri("pack://application:,,,/VM.Start;component/Assets/Images/Info.png", UriKind.Absolute));
                    }
                    catch (Exception iconEx)
                    {
                        Logger.GetExceptionMsg(iconEx, "编辑备注图标加载失败", ShowDialog: false);
                    }
                    ShowDialog();
                }
                catch (Exception ex)
                {
                    // 空 catch 会把「重命名没反应」这类故障彻底掩盖掉
                    Logger.GetExceptionMsg(ex, "编辑备注窗口显示失败", ShowDialog: false);
                    Logger.AddLog("编辑备注窗口显示失败：" + ex.Message, eMsgType.Error);
                }
            }));
            return tbMessage.Text;

        }

        private void btnConfirm_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = true;

        }

        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
        }


        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            tbMessage.Focus();
            tbMessage.SelectAll();
        }

        private void tbMessage_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                btnConfirm_Click(null, null);
            }
        }
    }
}