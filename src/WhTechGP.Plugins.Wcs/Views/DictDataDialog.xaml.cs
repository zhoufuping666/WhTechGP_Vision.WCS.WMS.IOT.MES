using System.Windows;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>字典明细的新增 / 修改弹窗。</summary>
public partial class DictDataDialog : Window
{
    public DictDataDialog(DictDataEditViewModel viewModel)
    {
        InitializeComponent();

        DataContext = viewModel;

        viewModel.RequestClose += (_, _) =>
        {
            // 只有校验通过并点了保存才回 true，调用方据此决定是否重新加载明细
            DialogResult = viewModel.Success;
            Close();
        };

        Loaded += (_, _) => viewModel.InitializeCommand.Execute(null);
    }
}
