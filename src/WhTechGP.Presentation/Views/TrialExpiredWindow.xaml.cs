using System.Windows;
using WhTechGP.Core.Licensing;

namespace WhTechGP.Presentation.Views
{
    /// <summary>试用到期后的平台闸门：可输入正式授权码，或退出程序。</summary>
    public partial class TrialExpiredWindow : Window
    {
        private readonly TrialCheckResult _result;

        public TrialExpiredWindow(TrialCheckResult result)
        {
            InitializeComponent();
            _result = result;
            tbMachineCode.Text = result.MachineCode;
            tbReason.Text = string.IsNullOrWhiteSpace(result.Reason) ? string.Empty : result.Reason;
        }

        private void btnActivate_Click(object sender, RoutedEventArgs e)
        {
            if (!TrialLicense.TryActivate(tbLicenseCode.Text.Trim(), out var error))
            {
                tbReason.Text = error;
                return;
            }

            var check = TrialLicense.Check();
            if (check.Status != TrialStatus.Licensed)
            {
                tbReason.Text = "授权码已写入，但校验未通过：" + check.Reason;
                return;
            }

            DialogResult = true;
            Close();
        }

        private void btnExit_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
