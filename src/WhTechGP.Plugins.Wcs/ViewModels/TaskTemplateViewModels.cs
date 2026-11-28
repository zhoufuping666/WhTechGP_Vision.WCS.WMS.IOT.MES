using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// 任务模板 → 任务类型。
/// <para>
/// 原型上这一页的工具栏是一排彩色快捷按钮（四向车搬运托盘 / 顶升托盘 / 下降托盘 / 去充电 /
/// 结束充电 / 小车移动(跨层) / 路径模拟 / 小车同层测试 / 入库 / 出库），点一下即以该编码预置一条任务类型。
/// 现场首次开通时需要一次性把这批内置类型建出来，逐个手填编码极易写错（编码是任务下发的依据）。
/// </para>
/// </summary>
public partial class TaskTypeViewModel : WcsCrudViewModel<WcsTaskType>
{
    /// <summary>
    /// 内置任务类型清单：(编码, 资源键, 卡片色)。
    /// <para>
    /// 编码必须与实际下发/回传报文里用的字符串完全一致，不能本地化——
    /// 这里中文名只做界面展示，写库的 <c>Code</c> 永远是这里的英文常量。
    /// </para>
    /// </summary>
    private static readonly (string Code, string NameKey, string Color)[] BuiltInTypes =
    {
        ("fourwayMovePallet", "Wcs.V.TaskFourWayMovePallet", "#409EFF"),
        ("palletUp", "Wcs.V.TaskPalletUp", "#67C23A"),
        ("palletDown", "Wcs.V.TaskPalletDown", "#E6A23C"),
        ("goCharge", "Wcs.V.TaskGoCharge", "#909399"),
        ("endCharge", "Wcs.V.TaskEndCharge", "#909399"),
        ("carMoveCrossFloor", "Wcs.V.TaskCarMoveCrossFloor", "#9C27B0"),
        ("pathSimulate", "Wcs.V.TaskPathSimulate", "#00BCD4"),
        ("carSameFloorTest", "Wcs.V.TaskCarSameFloorTest", "#00BCD4"),
        ("in", "Wcs.V.TaskIn", "#67C23A"),
        ("out", "Wcs.V.TaskOut", "#F56C6C"),
    };

    public TaskTypeViewModel(
        IRepository<WcsTaskType> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.TaskTypeCode).Required().WithWidth(190),
            new WcsFieldDefinition("Name", WcsKeys.Field.TaskType).Required().WithWidth(170),
            new WcsFieldDefinition("WarehouseCode", WcsKeys.Field.Warehouse, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.Warehouse).WithWidth(120),
            new WcsFieldDefinition("WarehouseName", WcsKeys.Field.WarehouseName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(130),
            new WcsFieldDefinition("Priority", WcsKeys.Field.Priority, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("IsBuiltIn", WcsKeys.Field.BuiltIn, WcsEditorKind.Boolean)
                .ReadOnlyField().WithWidth(100),
            new WcsFieldDefinition("ColorTag", WcsKeys.Field.ColorTag, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(100),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };

        BuildQuickButtons();
        OnLanguageChangedCore();
    }

    protected override string TitleKey => WcsKeys.Page.TaskType;

    protected override string? OrderBy => $"{Q("Priority")} ASC, {Q("Code")} ASC";

    /// <summary>内置类型快捷按钮（点一下预置一条）。</summary>
    public ObservableCollection<TaskTypeQuickButton> QuickButtons { get; } = new();

    private void BuildQuickButtons()
    {
        QuickButtons.Clear();

        foreach (var (code, nameKey, color) in BuiltInTypes)
        {
            QuickButtons.Add(new TaskTypeQuickButton
            {
                Code = code,
                LabelKey = nameKey,
                Label = L(nameKey),
                Color = color,
                Command = CreateBuiltInCommand,
                CommandParameter = code,
            });
        }
    }

    /// <summary>
    /// 快捷新增：按内置编码预置一条任务类型并直接落库。
    /// <para>
    /// 不走编辑弹窗——这批类型的编码与名称是固定的，让用户改反而会引入和报文不一致的风险。
    /// 只需要确认一次，落库后可在列表里改优先级等次要属性。
    /// </para>
    /// </summary>
    [RelayCommand]
    private async Task CreateBuiltInAsync(string? code)
    {
        if (string.IsNullOrEmpty(code)) return;

        var preset = BuiltInTypes.FirstOrDefault(t => t.Code == code);
        if (preset.Code is null)
        {
            StatusMessage = L(WcsKeys.Message.NoData);
            return;
        }

        var exists = (await Repository.GetAllAsync())
            .Any(t => string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase));

        if (exists)
        {
            // 编码是任务下发的关键字段，重复时直接拒绝而不是覆盖
            StatusMessage = string.Format(L(WcsKeys.Message.DuplicateCode), code);
            return;
        }

        var name = L(preset.NameKey);

        // 统一走 WcsWindowHelper：自检/自动化下会被抑制，避免模态框挂死 UI 线程
        var confirm = WcsWindowHelper.ShowMessage(
            string.Format(L(WcsKeys.Message.BuiltInCreateConfirm), code, name),
            L(TitleKey),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (confirm != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            IsLoading = true;

            var entity = new WcsTaskType
            {
                Code = code,
                Name = name,
                IsBuiltIn = true,
                ColorTag = preset.Color,
                Priority = BuiltInTypes.ToList().FindIndex(t => t.Code == code) + 1,
                WarehouseCode = WarehouseFilter?.Value,
                WarehouseName = WarehouseFilter?.Text,
            };

            await Repository.InsertAsync(entity);
            Lookups?.Invalidate();

            StatusMessage = L(WcsKeys.Message.Added);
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

    protected override string? VerifyDeletable(WcsTaskType entity)
        => entity.IsBuiltIn ? L(WcsKeys.Message.BuiltInNotDeletable) : null;

    protected override void OnLanguageChangedCore()
    {
        // 按钮文案是运行时生成的，语言切换时要手工刷新
        foreach (var button in QuickButtons)
            button.Label = L(button.LabelKey);
    }
}

/// <summary>任务类型的快捷新增按钮。</summary>
public partial class TaskTypeQuickButton : ObservableObject
{
    public string Code { get; set; } = string.Empty;

    public string LabelKey { get; set; } = string.Empty;

    [ObservableProperty] private string _label = string.Empty;

    /// <summary>卡片底色（原型里每个类型有自己的色标）。</summary>
    public string Color { get; set; } = "#409EFF";

    public ICommand? Command { get; set; }

    public object? CommandParameter { get; set; }
}

/// <summary>
/// 任务模板 → 执行器。左侧 JOB 分组树，右侧该分组下的执行器列表。
/// </summary>
public partial class ExecutorViewModel : WcsCrudViewModel<WcsExecutor>
{
    private readonly IRepository<WcsExecutorGroup> _groupRepository;

    /// <summary>当前选中的分组 Id（null = 全部）。</summary>
    [ObservableProperty] private long? _selectedGroupId;

    [ObservableProperty] private ExecutorGroupNode? _selectedGroup;

    /// <summary>分组树（含「全部」根节点）。</summary>
    public ObservableCollection<ExecutorGroupNode> Groups { get; } = new();

    public ExecutorViewModel(
        IRepository<WcsExecutor> repository,
        IRepository<WcsExecutorGroup> groupRepository,
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        ILogService? logService = null,
        IWcsLookupService? lookups = null)
        : base(repository, serviceProvider, unitOfWork, languageService, logService, lookups)
    {
        _groupRepository = groupRepository;

        Fields = new List<WcsFieldDefinition>
        {
            new WcsFieldDefinition("Id", WcsKeys.Field.Id, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(70),
            new WcsFieldDefinition("GroupId", WcsKeys.Field.GroupId, WcsEditorKind.Lookup)
                .FromLookup(WcsLookupKind.ExecutorGroup).Required().WithWidth(120),
            new WcsFieldDefinition("GroupName", WcsKeys.Field.GroupName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(140),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(180),
            new WcsFieldDefinition("ExecutorType", WcsKeys.Field.ExecutorType, WcsEditorKind.Combo)
                .WithOption("执行函数", "执行函数", "Wcs.V.ExecFunc")
                .WithOption("执行条件", "执行条件", "Wcs.V.ExecCondition")
                .WithOption("成功回调", "成功回调", "Wcs.V.ExecSuccessCallback")
                .WithOption("成功条件", "成功条件", "Wcs.V.ExecSuccessCondition")
                .WithWidth(140),
            new WcsFieldDefinition("ClassName", WcsKeys.Field.ClassName).WithWidth(240),
            new WcsFieldDefinition("MethodName", WcsKeys.Field.MethodName).WithWidth(160),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "addGroup",
            LabelKey = L(WcsKeys.Action.AddGroup),
            Icon = "FolderPlus",
            Command = AddGroupCommand,
        });

        ExtraActions.Add(new WcsToolAction
        {
            Key = "deleteGroup",
            LabelKey = L(WcsKeys.Action.DeleteGroup),
            Icon = "FolderRemove",
            RequiresSelection = true,
            Command = DeleteGroupCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.Executor;

    protected override string? OrderBy => $"{Q("GroupId")} ASC, {Q("Name")} ASC";

    public override async Task InitializeAsync()
    {
        // 分组树要先于列表加载：列表的选中分组决定了 BuildWhere 的过滤条件
        await LoadGroupsAsync();
        await base.InitializeAsync();
    }

    /// <summary>按选中分组过滤（纯条件表达式，WHERE 由仓储补）。</summary>
    protected override string? BuildWhere(out object? parameters)
    {
        if (SelectedGroupId is not { } groupId)
        {
            parameters = null;
            return null;
        }

        parameters = new { GroupId = groupId };
        return $"{Q("GroupId")} = @GroupId";
    }

    private async Task LoadGroupsAsync()
    {
        try
        {
            var groups = (await _groupRepository.GetAllAsync())
                .OrderBy(g => g.Sort)
                .ThenBy(g => g.Name)
                .ToList();

            var current = SelectedGroupId;

            Groups.Clear();

            // 「全部」伪节点：Id = -1，代表不按分组过滤
            Groups.Add(new ExecutorGroupNode
            {
                Id = -1,
                Name = L(WcsKeys.Message.AllGroups),
                Sort = int.MinValue,
            });

            foreach (var group in groups)
            {
                Groups.Add(new ExecutorGroupNode
                {
                    Id = group.Id,
                    Name = group.Name,
                    Icon = group.Icon,
                    Description = group.Description,
                    Sort = group.Sort,
                });
            }

            // 保持原选中；分组被删了就回到「全部」
            SelectedGroup = Groups.FirstOrDefault(g => g.Id == current) ?? Groups.FirstOrDefault();
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.LoadFailed) + "：" + ex.Message;
        }
    }

    partial void OnSelectedGroupChanged(ExecutorGroupNode? value)
    {
        // 「全部」节点用 -1 表示，真正传给查询时按 null 处理
        SelectedGroupId = value is null || value.Id <= 0 ? null : value.Id;
        _ = LoadAsync();
    }

    /// <summary>新增分组。</summary>
    [RelayCommand]
    private async Task AddGroupAsync()
    {
        var vm = ActivatorUtilities.CreateInstance<ExecutorGroupEditViewModel>(ServiceProvider, L(WcsKeys.Action.AddGroup));
        var window = ActivatorUtilities.CreateInstance<Views.ExecutorGroupDialog>(ServiceProvider, vm);
        WcsWindowHelper.SafeSetOwner(window);

        if (WcsWindowHelper.ShowDialogSafe(window) != true) return;

        try
        {
            IsLoading = true;

            await _groupRepository.InsertAsync(new WcsExecutorGroup
            {
                Name = vm.Name,
                Description = vm.Description,
                Icon = string.IsNullOrWhiteSpace(vm.Icon) ? "FolderOutline" : vm.Icon,
                Sort = vm.Sort,
            });

            Lookups?.Invalidate();
            StatusMessage = L(WcsKeys.Message.Added);
            await LoadGroupsAsync();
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

    /// <summary>
    /// 删除分组。组内还有执行器时拒绝删除——
    /// 否则那些执行器会变成孤儿数据，界面上再也选不到，只能直接改库。
    /// </summary>
    [RelayCommand]
    private async Task DeleteGroupAsync()
    {
        var group = SelectedGroup;
        if (group is null || group.Id <= 0)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        try
        {
            var inUse = (await Repository.GetAllAsync()).Any(e => e.GroupId == group.Id);
            if (inUse)
            {
                var blocked = string.Format(L(WcsKeys.Message.GroupNotEmpty), group.Name);
                StatusMessage = blocked;
                WcsWindowHelper.ShowMessage(blocked, L(TitleKey),
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return;
            }
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.LoadFailed) + "：" + ex.Message;
            return;
        }

        // 统一走 WcsWindowHelper：自检/自动化下会被抑制，避免模态框挂死 UI 线程
        var confirm = WcsWindowHelper.ShowMessage(
            string.Format(L(WcsKeys.Message.DeleteConfirmBody), group.Name),
            L(WcsKeys.Message.DeleteConfirmTitle),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (confirm != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            IsLoading = true;

            if (await _groupRepository.DeleteAsync(group.Id))
            {
                StatusMessage = string.Format(L(WcsKeys.Message.Deleted), group.Name);
                SelectedGroupId = null;
                Lookups?.Invalidate();
                await LoadGroupsAsync();
                await LoadAsync();
            }
            else
            {
                StatusMessage = L(WcsKeys.Message.DeleteFailed);
            }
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

    protected override void ApplyDefaults(WcsExecutor entity)
    {
        if (SelectedGroupId is { } groupId && entity.GroupId == 0)
        {
            entity.GroupId = groupId;
            entity.GroupName = SelectedGroup?.Name;
        }
    }

    protected override string? ValidateBeforeSave(WcsExecutor entity, bool isNew)
    {
        if (entity.GroupId <= 0)
            return string.Format(L(WcsKeys.Message.RequiredMissing), L(WcsKeys.Field.Group));

        if (string.IsNullOrWhiteSpace(entity.Name))
            return string.Format(L(WcsKeys.Message.RequiredMissing), L(WcsKeys.Field.Name));

        return null;
    }

    protected override string? VerifyDeletable(WcsExecutor entity) => null;

    protected override void OnLanguageChangedCore()
    {
        // 「全部」节点的文案是运行时拼的，切语言要重建
        _ = LoadGroupsAsync();
    }
}

/// <summary>执行器分组节点（左侧树）。</summary>
public partial class ExecutorGroupNode : ObservableObject
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Icon { get; set; }

    public string? Description { get; set; }

    public int Sort { get; set; }
}

/// <summary>新增 / 修改执行器分组的小弹窗 ViewModel。</summary>
public partial class ExecutorGroupEditViewModel : ObservableObject
{
    public ExecutorGroupEditViewModel(string title, WcsExecutorGroup? existing = null)
    {
        Title = title;

        if (existing is not null)
        {
            Name = existing.Name;
            Description = existing.Description ?? string.Empty;
            Icon = existing.Icon ?? string.Empty;
            Sort = existing.Sort;
        }
    }

    public string Title { get; }

    [ObservableProperty] private string _name = string.Empty;

    [ObservableProperty] private string _description = string.Empty;

    [ObservableProperty] private string _icon = "FolderOutline";

    [ObservableProperty] private int _sort;

    [ObservableProperty] private string _errorMessage = string.Empty;

    /// <summary>校验错误文案（由弹窗注入本地化文本）。</summary>
    public Func<string, string>? Localize { get; set; }

    public event EventHandler? RequestClose;

    public bool Success { get; private set; }

    [RelayCommand]
    private void Confirm()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            ErrorMessage = Localize?.Invoke(WcsKeys.Message.NameRequired) ?? WcsKeys.Message.NameRequired;
            return;
        }

        Success = true;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel()
    {
        Success = false;
        RequestClose?.Invoke(this, EventArgs.Empty);
    }
}
