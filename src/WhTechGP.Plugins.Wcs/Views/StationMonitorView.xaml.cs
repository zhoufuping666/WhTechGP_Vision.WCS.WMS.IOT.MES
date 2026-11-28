using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>
/// 站台监控：2D 画布 + 站台信息 / 设备信息 / 站台日志。
/// <para>
/// 画布上的拖动交互放在代码后置：WPF 没有内置的「可拖动图元」，
/// 标准做法是记录按下时的偏移量，MouseMove 时换算成 Canvas 坐标。
/// 只在「修改模型」编辑模式下才允许拖动，避免误操作改动现场布局。
/// </para>
/// </summary>
public partial class StationMonitorView : UserControl
{
    private bool _loaded;
    private StationShape? _dragging;
    private Point _dragOffset;

    public StationMonitorView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) return;
        _loaded = true;

        if (DataContext is StationMonitorViewModel vm)
            await vm.RefreshAsync();
    }

    private void Station_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not StationMonitorViewModel vm || sender is not FrameworkElement element) return;

        if (element.DataContext is not StationShape station) return;

        // 无论是否编辑模式，点击都切换选中项——右侧「站台信息」要跟着变
        vm.SelectedStation = station;

        if (!vm.IsEditModel) return;

        _dragging = station;
        _dragOffset = e.GetPosition(element);
        element.CaptureMouse();
        e.Handled = true;
    }

    private void Station_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragging is null || DataContext is not StationMonitorViewModel vm) return;
        if (e.LeftButton != MouseButtonState.Pressed) return;
        if (sender is not FrameworkElement element) return;

        var position = e.GetPosition(ModelCanvas);

        // 减去按下时的图元内偏移，避免图元「跳」到鼠标位置
        vm.MoveStation(_dragging, position.X - _dragOffset.X, position.Y - _dragOffset.Y);
    }

    private void Station_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragging is null) return;

        if (sender is FrameworkElement element) element.ReleaseMouseCapture();

        _dragging = null;
        e.Handled = true;
    }
}
