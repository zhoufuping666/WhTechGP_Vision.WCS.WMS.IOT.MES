using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// 日志管理 → 操作日志。工具栏比常规页多「详细」与「清空」。
/// </summary>
public partial class OperLogViewModel : WcsCrudViewModel<WcsOperLog>
{
    public OperLogViewModel(
        IRepository<WcsOperLog> repository,
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        ILogService? logService = null,
        IWcsLookupService? lookups = null)
        : base(repository, serviceProvider, unitOfWork, languageService, logService, lookups)
    {
        Fields = new List<WcsFieldDefinition>
        {
            new WcsFieldDefinition("Id", WcsKeys.Field.Id, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(70),
            new WcsFieldDefinition("Module", WcsKeys.Field.Module).WithWidth(150),
            new WcsFieldDefinition("OperType", WcsKeys.Field.OperType).WithWidth(120),
            new WcsFieldDefinition("OperatorName", WcsKeys.Field.OperatorName).WithWidth(130),
            new WcsFieldDefinition("OperIp", WcsKeys.Field.OperIp).WithWidth(140),
            new WcsFieldDefinition("OperStatus", WcsKeys.Field.OperStatus, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("OperTime", WcsKeys.Field.OperTime, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
            new WcsFieldDefinition("RequestBody", WcsKeys.Field.RequestBody, WcsEditorKind.Multiline).WithWidth(260),
            new WcsFieldDefinition("ResponseBody", WcsKeys.Field.ResponseBody, WcsEditorKind.Multiline).WithWidth(260),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "detail",
            LabelKey = L(WcsKeys.Action.Detail),
            Icon = "TextBoxSearch",
            RequiresSelection = true,
            Command = ShowDetailCommand,
        });

        ExtraActions.Add(new WcsToolAction
        {
            Key = "clear",
            LabelKey = L(WcsKeys.Action.Clear),
            Icon = "DeleteSweepOutline",
            Command = ClearCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.OperLog;

    protected override bool CanAdd => false;

    protected override bool CanEdit => false;

    protected override bool CanDelete => false;

    protected override string? OrderBy => $"{Q("Id")} DESC";

    /// <summary>
    /// 「清空」操作日志。
    /// <para>
    /// 走仓储的托管删除（逻辑删除）而不是 <c>TRUNCATE</c>：
    /// 一次物理清空会让审计链路出现无法解释的断档，而审计日志本身通常有留存要求。
    /// 真要物理清理应由运维在库上按保留策略执行。
    /// </para>
    /// </summary>
    [RelayCommand]
    private async Task ClearAsync()
    {
        // 统一走 WcsWindowHelper：自检/自动化下会被抑制，避免模态框挂死 UI 线程
        var confirm = WcsWindowHelper.ShowMessage(
            L(WcsKeys.Message.ClearConfirmBody),
            L(WcsKeys.Message.ClearConfirmTitle),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (confirm != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            IsLoading = true;

            var all = await Repository.GetAllAsync();
            var removed = 0;

            foreach (var log in all)
            {
                if (await Repository.DeleteAsync(log.Id)) removed++;
            }

            StatusMessage = string.Format(L(WcsKeys.Message.Cleared), removed);
            await WriteLogAsync("Warn", $"{L(TitleKey)} - {L(WcsKeys.Action.Clear)} x{removed}");

            PageIndex = 1;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.DeleteFailed) + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }
}

/// <summary>
/// 日志管理 → 登录日志。工具栏比常规页多「解锁」。
/// </summary>
public partial class LoginLogViewModel : WcsCrudViewModel<WcsLoginLog>
{
    public LoginLogViewModel(
        IRepository<WcsLoginLog> repository,
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        ILogService? logService = null,
        IWcsLookupService? lookups = null)
        : base(repository, serviceProvider, unitOfWork, languageService, logService, lookups)
    {
        Fields = new List<WcsFieldDefinition>
        {
            new WcsFieldDefinition("Id", WcsKeys.Field.Id, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(70),
            new WcsFieldDefinition("UserName", WcsKeys.Field.UserName).WithWidth(140),
            new WcsFieldDefinition("LoginIp", WcsKeys.Field.LoginIp).WithWidth(140),
            new WcsFieldDefinition("LoginLocation", WcsKeys.Field.LoginLocation).WithWidth(150),
            new WcsFieldDefinition("Browser", WcsKeys.Field.Browser).WithWidth(150),
            new WcsFieldDefinition("Os", WcsKeys.Field.Os).WithWidth(130),
            new WcsFieldDefinition("LoginStatus", WcsKeys.Field.LoginStatus, WcsEditorKind.Integer).WithWidth(100),
            new WcsFieldDefinition("LoginTime", WcsKeys.Field.LoginTime, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
            new WcsFieldDefinition("IsLocked", WcsKeys.Field.Locked, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("Message", WcsKeys.Field.Message, WcsEditorKind.Multiline).WithWidth(240),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "unlock",
            LabelKey = L(WcsKeys.Action.Unlock),
            Icon = "LockOpenOutline",
            RequiresSelection = true,
            Command = UnlockCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.LoginLog;

    protected override bool CanAdd => false;

    protected override bool CanEdit => false;

    protected override bool CanDelete => false;

    protected override string? OrderBy => $"{Q("Id")} DESC";

    /// <summary>
    /// 「解锁」：把因连续登录失败而被锁的账号放行。
    /// <para>
    /// 现场很常见：操作员连着输错几次密码，账号被锁，本人在现场等，必须后台解开。
    /// 这一页记的是「尝试历史」，所以解锁是把该用户的锁定标记清掉，并在日志里留一条痕迹。
    /// </para>
    /// </summary>
    [RelayCommand]
    private async Task UnlockAsync()
    {
        var target = SelectedRow?.Entity;
        if (target is null)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        if (!target.IsLocked)
        {
            StatusMessage = L(WcsKeys.Message.NotLocked);

            // 顺手把可能残留的锁定标记清掉，避免用户看到「解锁失败」却不知道原因
        }

        try
        {
            IsLoading = true;

            target.IsLocked = false;
            target.Message = L(WcsKeys.Message.UnlockedBy);

            await Repository.UpdateAsync(target);

            StatusMessage = string.Format(L(WcsKeys.Message.UnlockDone), target.UserName ?? "-");
            await WriteLogAsync("Warn", $"{L(TitleKey)} - {L(WcsKeys.Action.Unlock)} {target.UserName}");
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.SaveFailed) + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }
}
