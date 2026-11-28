using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// 系统管理 → 字典管理（主从结构：左字典类型、右字典数据）+「刷新缓存」。
/// </summary>
public partial class DictViewModel : WcsCrudViewModel<WcsDictType>
{
    private readonly IRepository<WcsDictData> _dataRepository;

    /// <summary>选中字典类型下的明细项。</summary>
    public ObservableCollection<WcsDictData> DataItems { get; } = new();

    [ObservableProperty] private WcsDictData? _selectedData;

    /// <summary>当前选中字典类型下的明细条数（用于「暂无数据」提示）。</summary>
    public int DataItemsCount => DataItems.Count;

    public DictViewModel(
        IRepository<WcsDictType> repository,
        IRepository<WcsDictData> dataRepository,
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        ILogService? logService = null,
        IWcsLookupService? lookups = null)
        : base(repository, serviceProvider, unitOfWork, languageService, logService, lookups)
    {
        _dataRepository = dataRepository;

        Fields = new List<WcsFieldDefinition>
        {
            new WcsFieldDefinition("Id", WcsKeys.Field.Id, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(70),
            new WcsFieldDefinition("Name", WcsKeys.Field.DictName).Required().WithWidth(180),
            new WcsFieldDefinition("DictTypeCode", WcsKeys.Field.DictTypeCode).Required().WithWidth(200),
            new WcsFieldDefinition("IsEnabled", WcsKeys.Field.Enabled, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).WithWidth(220),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "addData",
            LabelKey = L(WcsKeys.Action.Add),
            Icon = "Plus",
            RequiresSelection = true,
            Command = AddDataCommand,
        });

        ExtraActions.Add(new WcsToolAction
        {
            Key = "deleteData",
            LabelKey = L(WcsKeys.Action.Delete),
            Icon = "DeleteOutline",
            RequiresSelection = true,
            Command = DeleteDataCommand,
        });

        ExtraActions.Add(new WcsToolAction
        {
            Key = "refreshCache",
            LabelKey = L(WcsKeys.Action.RefreshCache),
            Icon = "Cached",
            Command = RefreshCacheCommand,
        });

        PropertyChanged += OnSelectedRowPropertyChanged;
    }

    protected override string TitleKey => WcsKeys.Page.Dict;

    protected override string? OrderBy => $"{Q("DictTypeCode")} ASC";

    /// <summary>
    /// 选中字典类型变化时加载其明细。
    /// <para>
    /// 不能覆写 <c>OnSelectedRowChanged</c>：SelectedRow 是基类的 [ObservableProperty]，
    /// 生成的 partial 方法只存在于基类那一半，子类实现会报 CS0759。这里改为监听属性变更。
    /// </para>
    /// </summary>
    private void OnSelectedRowPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SelectedRow))
            _ = LoadDataAsync();
    }

    /// <summary>加载选中字典类型下的明细。</summary>
    private async Task LoadDataAsync()
    {
        DataItems.Clear();

        var code = SelectedRow?.Entity.DictTypeCode;
        if (string.IsNullOrEmpty(code))
        {
            OnPropertyChanged(nameof(DataItemsCount));
            return;
        }

        try
        {
            var items = (await _dataRepository.GetAllAsync())
                .Where(d => string.Equals(d.DictTypeCode, code, StringComparison.OrdinalIgnoreCase))
                .OrderBy(d => d.Sort)
                .ThenBy(d => d.Label)
                .ToList();

            foreach (var item in items) DataItems.Add(item);
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.LoadFailed) + "：" + ex.Message;
        }

        OnPropertyChanged(nameof(DataItemsCount));
    }

    /// <summary>在选中字典类型下新增一条明细。</summary>
    [RelayCommand]
    private async Task AddDataAsync()
    {
        var typeCode = SelectedRow?.Entity.DictTypeCode;
        if (string.IsNullOrEmpty(typeCode))
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        // ActivatorUtilities 的 params object[] 在启用可空分析时被推断为非空，
        // 这里两个实参都可能为 null（语言服务未注册过），先装箱成局部变量再传。
        object existingArg = (object?)null!;
        object languageArg = LanguageService!;

        var vm = ActivatorUtilities.CreateInstance<DictDataEditViewModel>(
            ServiceProvider, typeCode, existingArg, languageArg);

        var window = ActivatorUtilities.CreateInstance<Views.DictDataDialog>(ServiceProvider, vm);
        WcsWindowHelper.SafeSetOwner(window);

        if (WcsWindowHelper.ShowDialogSafe(window) != true) return;

        try
        {
            IsLoading = true;

            await _dataRepository.InsertAsync(new WcsDictData
            {
                DictTypeCode = typeCode,
                Label = vm.Label,
                Value = vm.Value,
                ListClass = vm.ListClass,
                Sort = vm.Sort,
                IsEnabled = vm.IsEnabled,
            });

            StatusMessage = L(WcsKeys.Message.Added);
            await LoadDataAsync();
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

    [RelayCommand]
    private async Task DeleteDataAsync()
    {
        if (SelectedData is not { } data)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        // 统一走 WcsWindowHelper：自检/自动化下会被抑制，避免模态框挂死 UI 线程
        var confirm = WcsWindowHelper.ShowMessage(
            string.Format(L(WcsKeys.Message.DeleteConfirmBody), data.Label),
            L(WcsKeys.Message.DeleteConfirmTitle),
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (confirm != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            IsLoading = true;

            if (await _dataRepository.DeleteAsync(data.Id))
            {
                StatusMessage = string.Format(L(WcsKeys.Message.Deleted), data.Label);
                await LoadDataAsync();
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

    /// <summary>
    /// 「刷新缓存」：字典在内存里有一份缓存供业务快速读取，
    /// 改完字典必须主动失效，否则新值要等缓存过期才生效，现场会以为「改了没反应」。
    /// </summary>
    [RelayCommand]
    private async Task RefreshCacheAsync()
    {
        Lookups?.Invalidate();
        StatusMessage = L(WcsKeys.Message.CacheRefreshed);
        await WriteLogAsync("Info", $"{L(TitleKey)} - {L(WcsKeys.Action.RefreshCache)}");
        await Task.CompletedTask;
    }

    protected override void OnLanguageChangedCore()
    {
        OnPropertyChanged(nameof(DataItemsCount));
    }
}

/// <summary>字典明细的新增 / 修改弹窗 ViewModel。</summary>
public partial class DictDataEditViewModel : ObservableObject, IWcsLanguageAware
{
    public DictDataEditViewModel(
        string dictTypeCode,
        WcsDictData? existing,
        ILanguageService? languageService = null)
    {
        DictTypeCode = dictTypeCode;
        LanguageService = languageService;

        if (existing is not null)
        {
            Label = existing.Label;
            Value = existing.Value;
            ListClass = existing.ListClass ?? "default";
            Sort = existing.Sort;
            IsEnabled = existing.IsEnabled;
        }
    }

    public ILanguageService? LanguageService { get; }

    public string Localize(string key) => L(key);

    public string Title => string.Format(L(WcsKeys.Message.DictDataTitle), DictTypeCode);

    public string DictTypeCode { get; }

    [ObservableProperty] private string _label = string.Empty;

    [ObservableProperty] private string _value = string.Empty;

    [ObservableProperty] private string _listClass = "default";

    /// <summary>
    /// 样式下拉的选中项。
    /// <para>
    /// ComboBox 直接绑 <see cref="ListClass"/> 字符串是可行的，但候选集合是延迟加载的，
    /// 绑定时机早于候选填充时 SelectedItem 会被清成 null；这里包一层显式回写，行为可控。
    /// </para>
    /// </summary>
    public WcsOption? SelectedListClassOption
    {
        get => ListClassOptions.FirstOrDefault(o => o.Value == ListClass);
        set
        {
            if (value is not null) ListClass = value.Value;
            OnPropertyChanged();
        }
    }

    [ObservableProperty] private int _sort;

    [ObservableProperty] private bool _isEnabled = true;

    [ObservableProperty] private string _errorMessage = string.Empty;

    public event EventHandler? RequestClose;

    public bool Success { get; private set; }

    public ObservableCollection<WcsOption> ListClassOptions { get; } = new();

    [RelayCommand]
    public void Initialize()
    {
        ListClassOptions.Clear();
        ListClassOptions.Add(new WcsOption("default", L(WcsKeys.Value.StyleDefault)));
        ListClassOptions.Add(new WcsOption("primary", L(WcsKeys.Value.StylePrimary)));
        ListClassOptions.Add(new WcsOption("success", L(WcsKeys.Value.StyleSuccess)));
        ListClassOptions.Add(new WcsOption("warning", L(WcsKeys.Value.StyleWarning)));
        ListClassOptions.Add(new WcsOption("danger", L(WcsKeys.Value.StyleDanger)));

        OnPropertyChanged(nameof(SelectedListClassOption));
    }

    [RelayCommand]
    private void Confirm()
    {
        if (string.IsNullOrWhiteSpace(Label))
        {
            ErrorMessage = string.Format(L(WcsKeys.Message.RequiredMissing), L(WcsKeys.Field.DictLabel));
            return;
        }

        if (string.IsNullOrWhiteSpace(Value))
        {
            ErrorMessage = string.Format(L(WcsKeys.Message.RequiredMissing), L(WcsKeys.Field.DictValue));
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

    private string L(string key) => LanguageService?.GetString(key) ?? key;
}

/// <summary>
/// 系统管理 → 参数设置（内置参数不允许删除）+「刷新缓存」。
/// </summary>
public partial class ParamViewModel : WcsCrudViewModel<WcsParam>
{
    public ParamViewModel(
        IRepository<WcsParam> repository,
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
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(180),
            new WcsFieldDefinition("KeyName", WcsKeys.Field.KeyName).Required().WithWidth(220),
            new WcsFieldDefinition("KeyValue", WcsKeys.Field.KeyValue).WithWidth(220),
            new WcsFieldDefinition("IsBuiltIn", WcsKeys.Field.BuiltIn, WcsEditorKind.Boolean)
                .ReadOnlyField().WithWidth(100),
            new WcsFieldDefinition("Remark", WcsKeys.Field.Remark, WcsEditorKind.Multiline).WithWidth(220),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };

        ExtraActions.Add(new WcsToolAction
        {
            Key = "refreshCache",
            LabelKey = L(WcsKeys.Action.RefreshCache),
            Icon = "Cached",
            Command = RefreshCacheCommand,
        });
    }

    protected override string TitleKey => WcsKeys.Page.Param;

    protected override string? OrderBy => $"{Q("KeyName")} ASC";

    protected override string? VerifyDeletable(WcsParam entity)
        => entity.IsBuiltIn ? L(WcsKeys.Message.BuiltInNotDeletable) : null;

    /// <summary>参数同样有内存缓存，改完必须主动失效。</summary>
    [RelayCommand]
    private async Task RefreshCacheAsync()
    {
        Lookups?.Invalidate();
        StatusMessage = L(WcsKeys.Message.CacheRefreshed);
        await WriteLogAsync("Info", $"{L(TitleKey)} - {L(WcsKeys.Action.RefreshCache)}");
        await Task.CompletedTask;
    }
}

/// <summary>系统管理 → 通知公告。</summary>
public partial class NoticeViewModel : WcsCrudViewModel<WcsNotice>
{
    public NoticeViewModel(
        IRepository<WcsNotice> repository,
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
            new WcsFieldDefinition("Title", WcsKeys.Field.NoticeTitle).Required().WithWidth(240),
            new WcsFieldDefinition("NoticeType", WcsKeys.Field.NoticeType, WcsEditorKind.Combo)
                .WithOption("通知", "通知", WcsKeys.Value.Notice)
                .WithOption("公告", "公告", WcsKeys.Value.Announcement)
                .WithWidth(110),
            new WcsFieldDefinition("Content", WcsKeys.Field.NoticeContent, WcsEditorKind.Multiline).WithWidth(0),
            new WcsFieldDefinition("IsEnabled", WcsKeys.Field.Enabled, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("OperatorName", WcsKeys.Field.OperatorName, WcsEditorKind.ReadOnly)
                .HideInEditor().WithWidth(120),
            new WcsFieldDefinition("CreatedAt", WcsKeys.Field.CreatedAt, WcsEditorKind.ReadOnly)
                .HideInEditor().Format("yyyy-MM-dd HH:mm:ss").WithWidth(170),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Notice;

    protected override string? OrderBy => $"{Q("Id")} DESC";
}
