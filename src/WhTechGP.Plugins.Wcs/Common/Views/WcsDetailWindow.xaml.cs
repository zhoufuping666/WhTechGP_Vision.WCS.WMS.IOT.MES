using System.Windows;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.Common.Views;

/// <summary>只读详情弹窗（日志类页面「详细」按钮，以及接口记录的报文查看）。</summary>
public partial class WcsDetailWindow : Window
{
    public WcsDetailWindow(WcsDetailViewModelBase viewModel)
    {
        InitializeComponent();

        DataContext = viewModel;
        viewModel.RequestClose += (_, _) => Close();
    }
}
