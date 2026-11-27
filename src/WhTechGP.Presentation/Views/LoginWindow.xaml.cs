using System.Windows;
using System.Windows.Controls;
using WhTechGP.Application.ViewModels;

namespace WhTechGP.Presentation.Views;

/// <summary>
/// 登录窗口：左侧品牌区 + 右侧登录表单（对齐《全业务管理平台 UI 设计文档》图 2.1-1）。
/// </summary>
public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();

        // 账号已回填时把焦点直接放到密码框——现场登录每次都从「敲密码」开始
        Loaded += (_, _) =>
        {
            if (string.IsNullOrEmpty(PasswordInput.Password))
            {
                PasswordInput.Focus();
            }
            else
            {
                PasswordInput.SelectAll();
                PasswordInput.Focus();
            }
        };
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is LoginViewModel vm && sender is PasswordBox box)
            vm.Password = box.Password;

        // 自定义 PasswordBox 模板里没有占位符支持，这里手工同步一次可见性
        if (sender is PasswordBox pb)
            PasswordHint.Visibility = string.IsNullOrEmpty(pb.Password) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    /// <summary>
    /// 「忘记密码？」：本平台账号由管理员统一维护，引导用户找管理员重置。
    /// 刻意不用模态框——登录页在自检/无人值守流程里也会被构造，弹窗会把 UI 线程挂死。
    /// </summary>
    private void OnForgotClick(object sender, RoutedEventArgs e)
        => (DataContext as LoginViewModel)?.ShowForgotPasswordHint();
}
