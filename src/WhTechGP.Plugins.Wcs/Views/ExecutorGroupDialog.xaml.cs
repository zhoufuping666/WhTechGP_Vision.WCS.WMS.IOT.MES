using System.Windows;
using WhTechGP.Plugins.Wcs.ViewModels;

namespace WhTechGP.Plugins.Wcs.Views;

/// <summary>新增 / 修改执行器分组的小弹窗。</summary>
public partial class ExecutorGroupDialog : Window
{
    public ExecutorGroupDialog(ExecutorGroupEditViewModel viewModel, WhTechGP.Application.Services.ILanguageService? languageService = null)
    {
        InitializeComponent();

        DataContext = viewModel;

        // 小弹窗没走通用编辑窗那套，本地化文案由外部注入
        viewModel.Localize = key => languageService?.GetString(key) ?? key;

        viewModel.RequestClose += (_, _) =>
        {
            DialogResult = viewModel.Success;
            Close();
        };
    }
}
