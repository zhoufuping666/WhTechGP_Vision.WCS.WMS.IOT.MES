using System.Windows;

namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// WCS 弹窗的公共辅助方法。
/// <para>
/// 主要用于统一「给弹窗设置 Owner」这一动作——它有一个不显眼但后果严重的坑：
/// <c>Window.Owner</c> 只在窗口**已经显示**后才允许赋值，否则抛
/// <see cref="InvalidOperationException"/>（「无法将 Owner 属性设置为之前未显示的 Window」）。
/// </para>
/// <para>
/// 这个异常发生在 UI 线程，会被 Dispatcher 的全局处理器接住并弹出模态错误框，
/// 在用户侧的表现就是「点新增之后整个界面卡死」——错误框挡住了主窗口，
/// 且因为异常发生在命令执行链里，列表也不会刷新。
/// 触发时机很现实：登录后主窗口刚构造、尚未 Loaded 时点按钮；或自检等无界面流程。
/// </para>
/// </summary>
public static class WcsWindowHelper
{
    /// <summary>
    /// 无人值守开关。开启后所有确认框直接返回「是」、提示框直接返回「确定」且不显示。
    /// <para>
    /// 供启动自检使用：自检要依次触发几十个页面的命令，任何一次
    /// <c>MessageBox.Show</c> 都会进入模态消息循环并永久阻塞自动化流程
    ///（表现为看门狗超时退出），但因为不是异常，日志里看不出原因。
    /// </para>
    /// </summary>
    public static bool SuppressDialogs { get; set; }

    /// <summary>
    /// 安全弹出提示/确认框。开启 <see cref="SuppressDialogs"/> 时不再显示，
    /// 确认类返回「是」、提示类返回「确定」，让命令链路能继续跑完。
    /// </summary>
    public static MessageBoxResult ShowMessage(
        string message,
        string caption,
        MessageBoxButton buttons = MessageBoxButton.OK,
        MessageBoxImage icon = MessageBoxImage.Information)
    {
        if (SuppressDialogs)
        {
            return buttons is MessageBoxButton.YesNo or MessageBoxButton.YesNoCancel
                ? MessageBoxResult.Yes
                : MessageBoxResult.OK;
        }

        return MessageBox.Show(message, caption, buttons, icon);
    }

    /// <summary>
    /// 安全地给弹窗设置 Owner：主窗口未显示时退化为屏幕居中，不抛异常。
    /// </summary>
    public static void SafeSetOwner(Window window, Window? owner = null)
    {
        owner ??= System.Windows.Application.Current?.MainWindow;

        // IsLoaded + IsVisible 双重判断：仅 Loaded 但仍被隐藏（如最小化到托盘、
        // 或登录窗尚未关闭）时设 Owner 同样会抛。
        if (!SuppressDialogs && owner is not null && owner.IsLoaded && owner.IsVisible)
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }

    /// <summary>
    /// 安全弹出对话框。开启 <see cref="SuppressDialogs"/> 时直接返回「取消」，
    /// 避免模态循环阻塞自检。
    /// </summary>
    public static bool? ShowDialogSafe(Window window)
    {
        if (SuppressDialogs) return false;

        SafeSetOwner(window);
        return window.ShowDialog();
    }
}
