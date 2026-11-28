using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Core;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common.Views;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// WCS 列表页 ViewModel 基类：把「搜索 / 重置 / 新增 / 修改 / 删除 / 复制新增 / 导出 / 导入 / 分页」
/// 这套 CRUD 范式固化下来，各页面只需声明字段与数据源。
/// <para>
/// 设计要点：
/// <list type="bullet">
/// <item>服务端分页——WCS 的任务、库位日志、设备回传表动辄百万行，绝不能全表加载。</item>
/// <item>关键字搜索走「内存二次过滤 + 行可见性」而不是重建集合：重建会丢掉选中行，
/// 用户在「搜索后想改选另一行」时体验会明显变差。</item>
/// <item>语言切换时重建所有非绑定文本（列头由 XAML 的 lex:Loc 自动刷新，这里只处理 VM 里的动态文案）。</item>
/// </list>
/// </para>
/// </summary>
public abstract partial class WcsCrudViewModel<T> : ObservableObject, IWcsLanguageAware where T : class, new()
{
    protected readonly IRepository<T> Repository;
    protected readonly IServiceProvider ServiceProvider;
    protected readonly ILogService? LogService;
    protected readonly IWcsLookupService? Lookups;

    /// <summary>
    /// 工作单元。子类生成自定义 SQL（查询条件、排序白名单）时需要它取方言，
    /// 避免在业务代码里硬编码反引号——那会让 SQL Server / SQLite 部署直接报语法错误。
    /// </summary>
    protected readonly IUnitOfWork UnitOfWork;

    /// <summary>
    /// 语言服务。必须是 public 属性——它同时要实现 <see cref="IWcsLanguageAware.LanguageService"/>，
    /// 让运行时生成的 DataGrid 列头拿到它去订阅语言切换事件。
    /// </summary>
    public ILanguageService? LanguageService { get; }

    /// <summary>当前页数据（已经是服务端分页后的结果）。</summary>
    public ObservableCollection<WcsRow<T>> Rows { get; } = new();

    /// <summary>字段定义（表格列 + 编辑表单的唯一来源）。</summary>
    public IReadOnlyList<WcsFieldDefinition> Fields { get; protected init; } = Array.Empty<WcsFieldDefinition>();

    /// <summary>表格中显示的字段。</summary>
    public IEnumerable<WcsFieldDefinition> GridFields => Fields.Where(f => f.ShowInGrid);

    /// <summary>编辑弹窗中显示的字段。</summary>
    public IEnumerable<WcsFieldDefinition> EditorFields => Fields.Where(f => f.ShowInEditor && f.Editor != WcsEditorKind.ReadOnly);

    [ObservableProperty] private WcsRow<T>? _selectedRow;

    [ObservableProperty] private string _searchText = string.Empty;

    [ObservableProperty] private WcsOption? _warehouseFilter;

    [ObservableProperty] private string _statusMessage = string.Empty;

    [ObservableProperty] private bool _isLoading;

    [ObservableProperty] private int _pageIndex = 1;

    [ObservableProperty] private int _pageSize = 50;

    [ObservableProperty] private int _pageCount;

    [ObservableProperty] private long _totalCount;

    // ---------------------------------------------------------------- 查询表单（对齐文档 1.1）

    /// <summary>
    /// 查询表单里的条件格（字段标签 + 输入控件）。
    /// <para>
    /// 默认由 <see cref="QueryFieldDefinitions"/> 从字段定义里自动挑（前 4 个可搜索字段），
    /// 子类可覆写以精确指定查询条件。值与匹配都在内存里做——37 个页面的
    /// <c>BuildWhere</c> 已经写好了各自的服务端过滤，不宜再插一层 SQL 拼装。
    /// </para>
    /// </summary>
    public ObservableCollection<WcsQueryField> QueryFields { get; } = new();

    /// <summary>
    /// 查询区实际渲染的条件格序列 = <see cref="QueryFields"/> + 仓库筛选格（若本页启用）。
    /// <para>
    /// 为什么不让 XAML 各渲染一段：条件区是一个 <c>WrapPanel</c>，分两段渲染时
    /// 仓库格永远另起一行，窄窗口下会白白多占一行高。
    /// </para>
    /// </summary>
    public ObservableCollection<WcsQueryField> QueryItems { get; } = new();

    /// <summary>是否有查询条件（无则可折叠区整块不渲染，避免留一条空白）。</summary>
    public bool HasQueryFields => QueryItems.Count > 0;

    /// <summary>查询表单是否展开。文档里的搜索区默认展开，可折叠收起。</summary>
    [ObservableProperty] private bool _isQueryExpanded = true;

    /// <summary>自动生成的查询条件最多几个（正好一行，不撑出第二行）。</summary>
    protected const int MaxQueryFields = 4;

    /// <summary>仓库筛选格在 <see cref="QueryItems"/> 里的占位属性名（不参与实体匹配）。</summary>
    private const string WarehouseFilterKey = "__warehouse__";

    private WcsQueryField? _warehouseField;
    private bool _queryFieldsBuilt;
    private bool _suppressCheckSync;

    /// <summary>
    /// 查询条件的来源字段（默认 = 前 4 个「可搜索 + 在表格中显示」的简单字段）。
    /// 覆写它可以精确控制某页显示哪几个查询条件。
    /// </summary>
    protected virtual IReadOnlyList<WcsFieldDefinition> QueryFieldDefinitions
        => Fields
            .Where(f => f.IsSearchable && f.ShowInGrid
                        && f.Editor is WcsEditorKind.Text or WcsEditorKind.Combo
                            or WcsEditorKind.Lookup or WcsEditorKind.Integer)
            .Take(MaxQueryFields)
            .ToList();

    // ---------------------------------------------------------------- 分页器

    /// <summary>每页条数候选（与文档的分页器一致：10 / 20 / 30 / 50 / 100）。</summary>
    public IReadOnlyList<int> PageSizeOptions { get; } = new[] { 10, 20, 30, 50, 100 };

    /// <summary>
    /// 每页条数（下拉框双向绑定）。
    /// <para>
    /// 是 <see cref="PageSize"/> 的别名：保留 PageSize 是为了不破坏既有绑定与自检，
    /// 这里只负责在下拉切换时重置页码并重新取数。
    /// </para>
    /// </summary>
    public int SelectedPageSize
    {
        get => PageSize;
        set
        {
            if (value <= 0 || value == PageSize) return;

            PageSize = value;
            PageIndex = 1;
            OnPropertyChanged();
            _ = LoadAsync();
        }
    }

    /// <summary>
    /// 分页器要显示的页码序列。<c>-1</c> 表示省略号（不可点）。
    /// 最多 7 个位置：1 … 当前-1 当前 当前+1 … 末页。
    /// </summary>
    public ObservableCollection<int> PageNumbers { get; } = new();

    /// <summary>「前往 N 页」输入框的文本。</summary>
    [ObservableProperty] private string _goToPageText = string.Empty;

    // ---------------------------------------------------------------- 勾选与批量删除

    /// <summary>当前页被勾选的行数。</summary>
    public int CheckedCount => Rows.Count(r => r.IsChecked);

    /// <summary>是否有勾选（工具栏的「批量删除」据此高亮）。</summary>
    public bool HasChecked => CheckedCount > 0;

    /// <summary>表头全选框的三态：全选 / 全不选 / 部分选中。</summary>
    [ObservableProperty] private bool? _isAllChecked;

    private bool _suppressReload;

    protected WcsCrudViewModel(
        IRepository<T> repository,
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        ILogService? logService = null,
        IWcsLookupService? lookups = null)
    {
        Repository = repository;
        ServiceProvider = serviceProvider;
        UnitOfWork = unitOfWork;
        LanguageService = languageService;
        LogService = logService;
        Lookups = lookups;

        if (languageService is not null)
            languageService.LanguageChanged += OnLanguageChanged;
    }

    /// <summary>方言化引用标识符（反引号 / 方括号 / 双引号 由方言决定）。</summary>
    protected string Q(string identifier) => UnitOfWork.Dialect.Quote(identifier);

    // ---------------------------------------------------------------- 可由子类定制

    /// <summary>页面标题资源键。</summary>
    protected abstract string TitleKey { get; }

    /// <summary>页面标题（已本地化）。XAML 直接绑定它，语言切换时由 <see cref="OnLanguageChanged"/> 刷新。</summary>
    public string PageTitle => L(TitleKey);

    /// <summary>本页是否显示「新增」按钮。</summary>
    public bool CanAddVisible => CanAdd;

    /// <summary>本页是否显示「修改」按钮。</summary>
    public bool CanEditVisible => CanEdit;

    /// <summary>本页是否显示「删除」按钮。</summary>
    public bool CanDeleteVisible => CanDelete;

    /// <summary>本页是否显示「复制新增」按钮。</summary>
    public bool CanCopyVisible => CanCopy;

    /// <summary>本页是否显示「导出」按钮。</summary>
    public bool CanExportVisible => CanExport;

    /// <summary>本页是否显示「导入」按钮。</summary>
    public bool CanImportVisible => CanImport;

    /// <summary>本页是否显示仓库筛选下拉。</summary>
    public bool HasWarehouseFilterVisible => HasWarehouseFilter;

    /// <summary>取本地化文本（找不到返回资源键）。</summary>
    public string Localize(string key) => L(key);

    /// <summary>仓储层排序子句（必须白名单式给出，例如 <c>`Code` ASC</c>）。</summary>
    protected virtual string? OrderBy => null;

    /// <summary>查询条件（纯条件表达式，不带 WHERE；仓储会自动补 WHERE）。</summary>
    protected virtual string? BuildWhere(out object? parameters)
    {
        parameters = null;
        return null;
    }

    /// <summary>是否需要仓库筛选下拉（列表页顶部）。</summary>
    protected virtual bool HasWarehouseFilter => false;

    /// <summary>
    /// 与 <see cref="HasWarehouseFilter"/> 对应的「仓库」字段属性名。
    /// <para>
    /// 启用仓库筛选栏的页面，查询区必须跳过这些字段：库位日志页的 <c>WarehouseCode</c>
    /// 是 <see cref="WcsEditorKind.Lookup"/> 字段，本身就会被自动挑成条件格，
    /// 于是「仓库」会同时以「字段条件格（请选择）」和「筛选栏（全部仓库）」出现两次，
    /// 用户面对两个同名框根本不知道该填哪个。
    /// </para>
    /// </summary>
    protected virtual IReadOnlyList<string> WarehouseFieldNames => new[] { "WarehouseCode", "WarehouseName" };

    /// <summary>是否允许新增（日志类页面关掉）。</summary>
    protected virtual bool CanAdd => true;

    protected virtual bool CanEdit => true;

    protected virtual bool CanDelete => true;

    /// <summary>是否支持「复制新增」。</summary>
    protected virtual bool CanCopy => false;

    /// <summary>是否支持导出。</summary>
    protected virtual bool CanExport => true;

    /// <summary>是否支持导入。</summary>
    protected virtual bool CanImport => false;

    /// <summary>额外工具栏命令（由 XAML 单独绑定的业务动作，如「批量新增库位」「流程设计」）。</summary>
    public ObservableCollection<WcsToolAction> ExtraActions { get; } = new();

    /// <summary>数据落地前的最终校验（返回错误文案，null 表示通过）。</summary>
    protected virtual string? ValidateBeforeSave(T entity, bool isNew) => null;

    /// <summary>新增时的默认值填充。</summary>
    protected virtual void ApplyDefaults(T entity)
    {
    }

    /// <summary>是否允许删除该行（内置数据保护）。</summary>
    protected virtual string? VerifyDeletable(T entity) => null;

    /// <summary>取实体的业务编号（用于删除确认与日志文案）。</summary>
    protected virtual string DescribeEntity(T entity)
        => WcsReflection.GetText(entity, "Code") is { Length: > 0 } code
            ? code
            : WcsReflection.GetText(entity, "Name");

    // ---------------------------------------------------------------- 生命周期

    /// <summary>
    /// 页面首次加载（由 View 的 Loaded 调用）。
    /// <para>
    /// 声明为 virtual：部分页面（如执行器页）需要先加载自己的辅助数据（分组树）
    /// 再拉列表，覆写时记得调 <c>base.InitializeAsync()</c>。
    /// </para>
    /// </summary>
    [RelayCommand]
    public virtual async Task InitializeAsync()
    {
        EnsureQueryFields();
        await LoadWarehouseFilterAsync();
        await LoadAsync();
    }

    /// <summary>
    /// 惰性构建查询条件。
    /// <para>
    /// 不能在构造函数里做：<see cref="Fields"/> 由子类构造函数赋值，
    /// 而基类构造函数先于子类体执行，那时 Fields 还是空的。
    /// </para>
    /// </summary>
    private void EnsureQueryFields()
    {
        if (_queryFieldsBuilt) return;
        _queryFieldsBuilt = true;
        RebuildQueryFields();
    }

    /// <summary>重建查询条件格，尽量保留用户已填的值（语言切换时会走到这里）。</summary>
    protected void RebuildQueryFields()
    {
        var previous = QueryItems.ToDictionary(
            f => f.Property,
            f => (f.Value, f.SelectedOption?.Value));

        if (_warehouseField is not null)
            _warehouseField.PropertyChanged -= OnWarehouseFieldChanged;

        QueryFields.Clear();
        QueryItems.Clear();

        foreach (var definition in QueryFieldDefinitions)
        {
            // 仓库筛选栏会单独渲染一格，这里跳过同名字段，避免「仓库」出现两次
            if (HasWarehouseFilter && WarehouseFieldNames.Contains(definition.Property)) continue;

            var isCombo = definition.Editor is WcsEditorKind.Combo or WcsEditorKind.Lookup;

            var field = new WcsQueryField(definition.Property, L(definition.HeaderKey), definition.Editor)
            {
                PlaceholderText = L(isCombo ? "Common.PleaseSelect" : WcsKeys.Message.SearchHint),
                Options = isCombo ? new ObservableCollection<WcsOption>() : new ObservableCollection<WcsOption>(),
            };

            foreach (var option in definition.Options)
            {
                field.Options.Add(new WcsOption(
                    option.Value,
                    option.TextKey is { Length: > 0 } key ? L(key) : option.Text));
            }

            if (previous.TryGetValue(definition.Property, out var old))
            {
                field.Value = old.Item1 ?? string.Empty;
                if (!string.IsNullOrEmpty(old.Item2))
                    field.SelectedOption = field.Options.FirstOrDefault(o => o.Value == old.Item2);
            }

            QueryFields.Add(field);
            QueryItems.Add(field);

            // 查询条件「输入即过滤」：与 SearchText 的行为保持一致（都只过滤当前页），
            // 需要跨页搜索时按「查询」按钮走服务端。
            field.PropertyChanged += OnQueryFieldChanged;
        }

        // 仓库筛选是 WCS 特有的：值写给 WarehouseFilter，各页 BuildWhere 读它做服务端过滤，
        // 因此它不能混进 QueryFields 的内存匹配逻辑，但必须和条件格并排渲染。
        if (HasWarehouseFilter)
        {
            _warehouseField = new WcsQueryField(WarehouseFilterKey, L(WcsKeys.Field.Warehouse), WcsEditorKind.Combo)
            {
                Options = WarehouseOptions,
                PlaceholderText = L(WcsKeys.Message.FilterWarehouse),
            };

            if (previous.TryGetValue(WarehouseFilterKey, out var oldWarehouse)
                && !string.IsNullOrEmpty(oldWarehouse.Item2))
            {
                _warehouseField.SelectedOption =
                    WarehouseOptions.FirstOrDefault(o => o.Value == oldWarehouse.Item2);
            }

            _warehouseField.PropertyChanged += OnWarehouseFieldChanged;
            QueryItems.Add(_warehouseField);
        }

        OnPropertyChanged(nameof(HasQueryFields));
        OnPropertyChanged(nameof(HasWarehouseFilterVisible));
    }

    private void OnWarehouseFieldChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WcsQueryField.SelectedOption))
            WarehouseFilter = _warehouseField?.SelectedOption;
    }

    private void OnQueryFieldChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(WcsQueryField.FilterValue)) return;
        if (_suppressReload) return;

        ApplyFilter();
        SyncCheckSummary();
    }

    /// <summary>展开 / 收起查询表单。</summary>
    [RelayCommand]
    private void ToggleQueryPanel() => IsQueryExpanded = !IsQueryExpanded;

    // ---------------------------------------------------------------- 查询

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        try
        {
            EnsureQueryFields();

            var where = BuildWhere(out var parameters);
            var request = new PagedRequest
            {
                PageIndex = PageIndex < 1 ? 1 : PageIndex,
                PageSize = PageSize,
            };

            var page = await Repository.PagedAsync(request, where, parameters, OrderBy);

            ClearRows();
            foreach (var entity in page.Items)
            {
                var row = new WcsRow<T>(entity);
                // 订阅勾选变化：工具栏的「批量删除」要实时反映已勾选条数
                row.PropertyChanged += OnRowPropertyChanged;
                Rows.Add(row);
            }

            TotalCount = page.TotalCount;
            PageCount = page.PageCount;
            if (PageIndex > PageCount && PageCount > 0)
            {
                // 删除最后一页的最后一行后页码会越界，回退一页重新拉
                PageIndex = PageCount;
                IsLoading = false;
                await LoadAsync();
                return;
            }

            ApplyFilter();
            SyncCheckSummary();
            RebuildPageNumbers();
            StatusMessage = string.Format(L(WcsKeys.Message.CountFormat), TotalCount);
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.LoadFailed) + "：" + ex.Message;
            ClearRows();
            TotalCount = 0;
            PageCount = 0;
            SyncCheckSummary();
            RebuildPageNumbers();
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public async Task SearchAsync()
    {
        PageIndex = 1;
        await LoadAsync();
    }

    [RelayCommand]
    public async Task ResetAsync()
    {
        _suppressReload = true;
        SearchText = string.Empty;
        WarehouseFilter = null;
        foreach (var field in QueryItems) field.Clear();
        _suppressReload = false;

        PageIndex = 1;
        await LoadAsync();
    }

    [RelayCommand]
    public async Task RefreshAsync() => await LoadAsync();

    [RelayCommand]
    private async Task FirstPageAsync()
    {
        if (PageIndex <= 1) return;
        PageIndex = 1;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task PreviousPageAsync()
    {
        if (PageIndex <= 1) return;
        PageIndex--;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task NextPageAsync()
    {
        if (PageIndex >= PageCount) return;
        PageIndex++;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LastPageAsync()
    {
        if (PageCount == 0 || PageIndex >= PageCount) return;
        PageIndex = PageCount;
        await LoadAsync();
    }

    /// <summary>每页条数下拉索引（避免 ComboBox 直接绑 int 的类型转换陷阱）。</summary>
    public int PageSizeIndex
    {
        get => PageSize switch { 20 => 0, 50 => 1, 100 => 2, 200 => 3, 500 => 4, _ => 1 };
        set
        {
            PageSize = value switch { 0 => 20, 2 => 100, 3 => 200, 4 => 500, _ => 50 };
            PageIndex = 1;
            _ = LoadAsync();
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        if (_suppressReload) return;

        // 关键字在已加载的当前页内实时过滤，避免每敲一个字母就打一次库；
        // 需要跨页搜索时按「搜索」按钮走服务端查询。
        ApplyFilter();
    }

    /// <summary>
    /// 应用查询条件过滤。
    /// <para>
    /// 默认实现只在当前页内过滤（改行的可见性），子类可覆写为服务端查询。
    /// 为什么不重建集合：重建会丢掉选中行，用户在「搜索后想改选另一行」时体验会明显变差。
    /// </para>
    /// <para>
    /// 过滤顺序：先按查询表单的字段条件（AND），再叠加关键字模糊匹配（OR 全字段）。
    /// </para>
    /// </summary>
    protected virtual void ApplyFilter()
    {
        var keyword = SearchText?.Trim();
        var conditions = QueryFields.Where(f => f.FilterValue.Length > 0).ToList();

        foreach (var row in Rows)
        {
            var match = true;

            foreach (var condition in conditions)
            {
                var text = WcsReflection.GetText(row.Entity, condition.Property);
                if (text.Contains(condition.FilterValue, StringComparison.OrdinalIgnoreCase)) continue;

                match = false;
                break;
            }

            if (match && !string.IsNullOrEmpty(keyword))
                match = MatchesKeyword(row.Entity, keyword);

            row.IsMatch = match;
        }
    }

    private void ClearRows()
    {
        foreach (var row in Rows) row.PropertyChanged -= OnRowPropertyChanged;
        Rows.Clear();
    }

    private void OnRowPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(WcsRow<T>.IsChecked)) return;
        SyncCheckSummary();
    }

    /// <summary>把勾选状态的汇总（条数 / 表头全选框三态）同步到界面。</summary>
    private void SyncCheckSummary()
    {
        var total = Rows.Count;
        var checkedCount = Rows.Count(r => r.IsChecked);

        _suppressCheckSync = true;
        IsAllChecked = checkedCount == 0 ? false : checkedCount == total ? true : null;
        _suppressCheckSync = false;

        OnPropertyChanged(nameof(CheckedCount));
        OnPropertyChanged(nameof(HasChecked));
    }

    partial void OnIsAllCheckedChanged(bool? value)
    {
        // null 是「部分选中」的中间态，由 SyncCheckSummary 写入，不能再反向刷给所有行
        if (_suppressCheckSync || value is null) return;

        var target = value == true;
        foreach (var row in Rows) row.IsChecked = target;
    }

    /// <summary>重建分页器页码：最多 7 个位置，中间用 -1 表示省略号。</summary>
    private void RebuildPageNumbers()
    {
        PageNumbers.Clear();

        if (PageCount <= 1) return;

        const int window = 7;

        if (PageCount <= window)
        {
            for (var i = 1; i <= PageCount; i++) PageNumbers.Add(i);
            return;
        }

        var current = Math.Clamp(PageIndex, 1, PageCount);

        if (current <= 4)
        {
            for (var i = 1; i <= 5; i++) PageNumbers.Add(i);
            PageNumbers.Add(-1);
            PageNumbers.Add(PageCount);
            return;
        }

        if (current >= PageCount - 3)
        {
            PageNumbers.Add(1);
            PageNumbers.Add(-1);
            for (var i = PageCount - 4; i <= PageCount; i++) PageNumbers.Add(i);
            return;
        }

        PageNumbers.Add(1);
        PageNumbers.Add(-1);
        for (var i = current - 1; i <= current + 1; i++) PageNumbers.Add(i);
        PageNumbers.Add(-1);
        PageNumbers.Add(PageCount);
    }

    /// <summary>点页码直接跳页。</summary>
    [RelayCommand]
    private async Task GoToPageNumberAsync(int page)
    {
        if (page < 1 || page > PageCount || page == PageIndex) return;

        PageIndex = page;
        await LoadAsync();
    }

    /// <summary>「前往 N 页」输入框的回车/按钮。</summary>
    [RelayCommand]
    private async Task GoToPageAsync()
    {
        var text = GoToPageText?.Trim();
        if (!int.TryParse(text, out var page))
        {
            GoToPageText = string.Empty;
            return;
        }

        var target = Math.Clamp(page, 1, Math.Max(1, PageCount));
        GoToPageText = string.Empty;

        if (target == PageIndex) return;

        PageIndex = target;
        await LoadAsync();
    }

    partial void OnPageCountChanged(int value) => RebuildPageNumbers();

    partial void OnPageIndexChanged(int value) => RebuildPageNumbers();

    partial void OnPageSizeChanged(int value) => OnPropertyChanged(nameof(SelectedPageSize));

    private bool MatchesKeyword(T entity, string keyword)
    {
        foreach (var field in Fields.Where(f => f.IsSearchable))
        {
            var text = WcsReflection.GetText(entity, field.Property);
            if (text.Contains(keyword, StringComparison.OrdinalIgnoreCase)) return true;
        }

        return false;
    }

    // ---------------------------------------------------------------- 增删改

    [RelayCommand]
    public async Task AddAsync()
    {
        if (!CanAdd) return;

        var entity = new T();
        ApplyDefaults(entity);

        if (await ShowEditorAsync(entity, isNew: true))
        {
            StatusMessage = L(WcsKeys.Message.Added);
            await WriteLogAsync("Info", $"{L(TitleKey)} - {L(WcsKeys.Message.Added)}");
            await LoadAsync();
        }
    }

    [RelayCommand]
    public async Task EditAsync()
    {
        if (!CanEdit) return;

        if (SelectedRow is null)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        // 编辑的是实体的副本：用户点「取消」时不会污染列表里的原始对象
        var entity = await ReloadEntityAsync(SelectedRow.Entity);
        ApplyDefaults(entity);

        if (await ShowEditorAsync(entity, isNew: false))
        {
            StatusMessage = L(WcsKeys.Message.Updated);
            await WriteLogAsync("Info", $"{L(TitleKey)} - {L(WcsKeys.Message.Updated)} {DescribeEntity(entity)}");
            await LoadAsync();
        }
    }

    [RelayCommand]
    public async Task CopyNewAsync()
    {
        if (SelectedRow is null)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        var entity = WcsReflection.Clone(SelectedRow.Entity);
        ApplyDefaults(entity);

        if (await ShowEditorAsync(entity, isNew: true))
        {
            StatusMessage = L(WcsKeys.Message.Added);
            await LoadAsync();
        }
    }

    [RelayCommand]
    public async Task DeleteAsync()
    {
        if (!CanDelete) return;

        if (SelectedRow is null)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        if (!await DeleteEntityAsync(SelectedRow.Entity)) return;

        // 删掉本页最后一行时回退一页
        if (Rows.Count == 1 && PageIndex > 1) PageIndex--;
        await LoadAsync();
    }

    /// <summary>表格行内「删除」：先同步选中行，再走与工具栏「删除」完全相同的流程。</summary>
    [RelayCommand]
    private async Task DeleteRowAsync(WcsRow<T>? row)
    {
        if (row is null || !CanDelete) return;

        SelectedRow = row;
        await DeleteAsync();
    }

    /// <summary>表格行内「修改」：先同步选中行，再走与工具栏「修改」完全相同的流程。</summary>
    [RelayCommand]
    private async Task EditRowAsync(WcsRow<T>? row)
    {
        if (row is null || !CanEdit) return;

        SelectedRow = row;
        await EditAsync();
    }

    /// <summary>
    /// 删除单条实体（二次确认 + 内置数据保护 + 写日志）。
    /// <para>
    /// 抽出来给工具栏「删除」、行内「删除」、批量删除三处共用——
    /// 三份各自实现的话，「内置数据不可删」这条规则迟早会在某一份里漏掉。
    /// </para>
    /// </summary>
    private async Task<bool> DeleteEntityAsync(T entity)
    {
        if (VerifyDeletable(entity) is { } blocked)
        {
            StatusMessage = blocked;
            WcsWindowHelper.ShowMessage(blocked, L(TitleKey), MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        var name = DescribeEntity(entity);
        var confirm = WcsWindowHelper.ShowMessage(
            string.Format(L(WcsKeys.Message.DeleteConfirmBody), name),
            L(WcsKeys.Message.DeleteConfirmTitle),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return false;

        try
        {
            var id = WcsReflection.Get(entity, "Id");
            if (id is null)
            {
                StatusMessage = L(WcsKeys.Message.DeleteFailed);
                return false;
            }

            var ok = await Repository.DeleteAsync(id);

            if (!ok)
            {
                StatusMessage = L(WcsKeys.Message.DeleteFailed);
                return false;
            }

            StatusMessage = string.Format(L(WcsKeys.Message.Deleted), name);
            await WriteLogAsync("Warn", $"{L(TitleKey)} - {L(WcsKeys.Message.Deleted)} {name}");
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.DeleteFailed) + "：" + ex.Message;
            return false;
        }
    }

    /// <summary>
    /// 批量删除（工具栏的红色按钮）。只删勾选的行，逐条过二次确认与内置数据保护。
    /// </summary>
    [RelayCommand]
    public async Task BatchDeleteAsync()
    {
        if (!CanDelete) return;

        var targets = Rows.Where(r => r.IsChecked).ToList();

        if (targets.Count == 0)
        {
            StatusMessage = L(WcsKeys.Message.BatchDeleteNone);
            WcsWindowHelper.ShowMessage(StatusMessage, L(TitleKey), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // 一次确认覆盖整批（逐条弹框在 50 条时会变成不可用的交互）
        var confirm = WcsWindowHelper.ShowMessage(
            string.Format(L(WcsKeys.Message.BatchDeleteConfirm), targets.Count),
            L(WcsKeys.Message.DeleteConfirmTitle),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        var deleted = 0;
        var blocked = 0;

        try
        {
            IsLoading = true;

            foreach (var row in targets)
            {
                if (VerifyDeletable(row.Entity) is not null)
                {
                    blocked++;
                    continue;
                }

                var id = WcsReflection.Get(row.Entity, "Id");
                if (id is null) continue;

                if (await Repository.DeleteAsync(id)) deleted++;
            }

            StatusMessage = string.Format(L(WcsKeys.Message.BatchDeleted), deleted);
            if (blocked > 0)
                StatusMessage += $"（{blocked} 条受内置数据保护，已跳过）";

            await WriteLogAsync("Warn", $"{L(TitleKey)} - {StatusMessage}");
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.DeleteFailed) + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }

        PageIndex = 1;
        await LoadAsync();
    }

    /// <summary>弹出编辑窗并保存。返回是否真正保存成功。</summary>
    protected async Task<bool> ShowEditorAsync(T entity, bool isNew)
    {
        var editorVm = ActivatorUtilities.CreateInstance<WcsEditViewModel<T>>(ServiceProvider, entity, isNew, Fields);
        editorVm.Validate = e => ValidateBeforeSave(e, isNew);

        var window = ActivatorUtilities.CreateInstance<WcsEditWindow>(ServiceProvider, editorVm);

        // Owner 赋值有「窗口必须已显示」的硬性前提，统一走辅助方法，避免抛异常卡死界面
        WcsWindowHelper.SafeSetOwner(window);

        if (WcsWindowHelper.ShowDialogSafe(window) != true) return false;

        try
        {
            IsLoading = true;

            if (isNew)
            {
                await Repository.InsertAsync(entity);
            }
            else
            {
                await Repository.UpdateAsync(entity);
            }

            // 主数据变了，下拉候选缓存跟着失效（否则新建的仓库在下拉里看不到）
            Lookups?.Invalidate();
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.SaveFailed) + "：" + ex.Message;
            WcsWindowHelper.ShowMessage(StatusMessage, L(TitleKey), MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>从库里重新取一份实体（防止列表里的对象已被别处改动）。</summary>
    private async Task<T> ReloadEntityAsync(T current)
    {
        try
        {
            var id = WcsReflection.Get(current, "Id");
            if (id is null) return current;

            return await Repository.GetByIdAsync(id) ?? current;
        }
        catch
        {
            return current;
        }
    }

    // ---------------------------------------------------------------- 导出 / 导入

    [RelayCommand]
    public async Task ExportAsync()
    {
        if (!CanExport) return;

        try
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = L(WcsKeys.Action.Export),
                Filter = "CSV (*.csv)|*.csv",
                FileName = $"{TitleKey.Split('.').Last()}_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
            };

            // 自检模式下不弹文件选择框（模态框会挂住自动化流程），直接返回
            if (WcsWindowHelper.SuppressDialogs) return;
            if (dialog.ShowDialog() != true) return;

            IsLoading = true;

            var headers = Fields.Where(f => f.ShowInGrid)
                .Select(f => L(f.HeaderKey))
                .ToList();

            var lines = new List<string> { string.Join(",", headers.Select(WcsCsv.Escape)) };

            foreach (var row in Rows.Where(r => r.IsMatch))
            {
                var values = Fields.Where(f => f.ShowInGrid)
                    .Select(f => WcsCsv.Escape(WcsReflection.GetText(row.Entity, f.Property)));
                lines.Add(string.Join(",", values));
            }

            // 导出也走 UTF-8 BOM：Excel 双击打开不乱码
            await System.IO.File.WriteAllTextAsync(dialog.FileName, string.Join(Environment.NewLine, lines), WcsCsv.Encoding);

            StatusMessage = string.Format(L(WcsKeys.Message.ExportDone), dialog.FileName);
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.ExportFailed) + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public async Task ImportAsync()
    {
        if (!CanImport) return;

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = L(WcsKeys.Action.Import),
            Filter = "CSV (*.csv)|*.csv|All files (*.*)|*.*",
            CheckFileExists = true,
        };

        if (WcsWindowHelper.SuppressDialogs) return;
        if (dialog.ShowDialog() != true) return;

        try
        {
            IsLoading = true;

            var lines = await System.IO.File.ReadAllLinesAsync(dialog.FileName);
            if (lines.Length <= 1)
            {
                StatusMessage = L(WcsKeys.Message.ImportFormatError);
                return;
            }

            var columns = Fields.Where(f => f.ShowInGrid && f.Editor != WcsEditorKind.ReadOnly).ToList();
            var imported = 0;
            var skipped = 0;

            // 注意：这里按列序解析而不是按表头名匹配——现场导出的文件常被 Excel 重排/改名，
            // 按表头匹配会静默丢列，属于最难排查的一类数据错误。
            for (var i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;

                var cells = WcsCsv.Split(lines[i]);
                if (cells.Count == 0) continue;

                var entity = new T();
                ApplyDefaults(entity);

                for (var c = 0; c < columns.Count && c < cells.Count; c++)
                    WcsReflection.Set(entity, columns[c].Property, cells[c]);

                if (ValidateBeforeSave(entity, isNew: true) is { } error)
                {
                    skipped++;
                    continue;
                }

                await Repository.InsertAsync(entity);
                imported++;
            }

            Lookups?.Invalidate();
            StatusMessage = string.Format(L(WcsKeys.Message.ImportDone), imported, skipped);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.ImportFailed) + "：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    // ---------------------------------------------------------------- 弹窗

    /// <summary>展示一条记录的只读详情（日志类页面的行内「详细」按钮）。</summary>
    [RelayCommand]
    public void Detail() => ShowDetailCore();

    /// <summary>
    /// 历史命令名。多个页面的 ExtraActions 直接引用了 <c>ShowDetailCommand</c>，
    /// 保留这个名字以免破坏它们；新代码请用 <c>DetailCommand</c>。
    /// </summary>
    [RelayCommand]
    public void ShowDetail() => ShowDetailCore();

    /// <summary>表格行内「详细」。</summary>
    [RelayCommand]
    private void DetailRow(WcsRow<T>? row)
    {
        if (row is null) return;

        SelectedRow = row;
        ShowDetailCore();
    }

    private void ShowDetailCore()
    {
        if (SelectedRow is null)
        {
            StatusMessage = L(WcsKeys.Message.SelectFirst);
            return;
        }

        var vm = ActivatorUtilities.CreateInstance<WcsDetailViewModel<T>>(
            ServiceProvider, SelectedRow.Entity, Fields, L(WcsKeys.Message.DetailTitle));

        var window = ActivatorUtilities.CreateInstance<WcsDetailWindow>(ServiceProvider, vm);
        WcsWindowHelper.SafeSetOwner(window);
        WcsWindowHelper.ShowDialogSafe(window);
    }

    // ---------------------------------------------------------------- 子类可调用的工具

    protected string L(string key) => LanguageService?.GetString(key) ?? key;

    protected string? LOrNull(string key) => LanguageService?.GetStringOrNull(key);

    protected async Task WriteLogAsync(string level, string message)
    {
        if (LogService is null) return;

        try
        {
            await LogService.WriteAsync(level, message, "Wcs");
        }
        catch
        {
            // 写日志失败不应影响业务操作
        }
    }

    private async Task LoadWarehouseFilterAsync()
    {
        if (!HasWarehouseFilter || Lookups is null) return;

        try
        {
            var options = await Lookups.GetOptionsAsync(WcsLookupKind.Warehouse);
            WarehouseOptions.Clear();
            WarehouseOptions.Add(new WcsOption(string.Empty, L(WcsKeys.Message.FilterWarehouse)));
            foreach (var option in options) WarehouseOptions.Add(option);
        }
        catch
        {
            // 候选加载失败不阻断页面
        }
    }

    /// <summary>仓库筛选下拉的候选集合。</summary>
    public ObservableCollection<WcsOption> WarehouseOptions { get; } = new();

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        // 列头由运行时生成、走的是 WcsCrudView 自己的订阅；这里负责 VM 侧的所有动态文案
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(StatusMessage));

        // 查询条件的字段标签也是 VM 侧生成的动态文案，必须跟着语言重刷
        RebuildQueryFields();

        OnLanguageChangedCore();
        _ = ReloadForLanguageAsync();
    }

    /// <summary>语言切换时刷新子类自己的动态文案。</summary>
    protected virtual void OnLanguageChangedCore()
    {
    }

    private async Task ReloadForLanguageAsync()
    {
        await LoadWarehouseFilterAsync();
        await LoadAsync();
    }
}

/// <summary>
/// 列表行包装：业务实体 + 本地搜索命中标记。
/// <para>
/// 为什么不直接绑实体：搜索时要临时标记「行是否命中」，而实体上没有这个属性；
/// 直接改实体又会在保存时把无关字段写回库。
/// </para>
/// </summary>
public sealed partial class WcsRow<T> : ObservableObject where T : class
{
    public WcsRow(T entity) => Entity = entity;

    public T Entity { get; }

    [ObservableProperty] private bool _isMatch = true;

    /// <summary>
    /// 表格复选框列的勾选状态（批量删除用）。
    /// <para>
    /// 放在行包装上而不是实体上：实体字段是 ORM 映射的，多一个 <c>IsChecked</c>
    /// 会连带到 upsert 的列清单里去。
    /// </para>
    /// </summary>
    [ObservableProperty] private bool _isChecked;

    /// <summary>从包装里直接取字段文本，方便 XAML 用 <c>{Binding Data.Code}</c> 这类写法。</summary>
    public string? Data => null;
}

/// <summary>
/// 查询表单里的一个条件格（字段标签 + 输入控件 + 可选候选）。
/// <para>
/// 值留在 VM 侧而不是回写到 <see cref="WcsFieldDefinition"/>：字段定义是 39 个页面共享的
/// 静态描述，一旦被写入就再也清不干净（切页面回来还是上次的查询值）。
/// </para>
/// </summary>
public sealed partial class WcsQueryField : ObservableObject
{
    public WcsQueryField(string property, string label, WcsEditorKind editor)
    {
        Property = property;
        Label = label;
        Editor = editor;
    }

    /// <summary>实体属性名（匹配用）。</summary>
    public string Property { get; }

    /// <summary>已本地化的字段标签。</summary>
    public string Label { get; }

    /// <summary>控件类型。</summary>
    public WcsEditorKind Editor { get; }

    /// <summary>是否用下拉框（固定候选或业务表字典）。</summary>
    public bool IsCombo => Editor is WcsEditorKind.Combo or WcsEditorKind.Lookup;

    /// <summary>
    /// 下拉候选。默认是自有集合；仓库筛选格会把它指向 VM 的 <c>WarehouseOptions</c>，
    /// 这样候选异步加载完成后下拉自动刷新，不需要额外同步一步。
    /// </summary>
    public ObservableCollection<WcsOption> Options { get; init; } = new();

    [ObservableProperty] private string _value = string.Empty;

    [ObservableProperty] private WcsOption? _selectedOption;

    /// <summary>已本地化的占位提示（空则按控件类型取默认值）。</summary>
    public string PlaceholderText { get; init; } = string.Empty;

    /// <summary>界面上的占位提示。</summary>
    public string Placeholder => PlaceholderText;

    /// <summary>
    /// 下拉框的占位提示是否显示。
    /// <para>
    /// WPF 的 ComboBox 没有原生占位符，未选中时是一片空白，用户分不清
    /// 「这是个下拉」还是「这是个坏掉的输入框」，所以叠一层提示文本。
    /// </para>
    /// </summary>
    public System.Windows.Visibility PlaceholderVisibility
        => IsCombo && SelectedOption is null
            ? System.Windows.Visibility.Visible
            : System.Windows.Visibility.Collapsed;

    /// <summary>参与匹配的当前取值（下拉取 Value，输入框取 Text）。</summary>
    public string FilterValue => IsCombo ? SelectedOption?.Value ?? string.Empty : Value ?? string.Empty;

    /// <summary>清空本条件（「重置」按钮）。</summary>
    public void Clear()
    {
        Value = string.Empty;
        SelectedOption = null;
    }

    partial void OnValueChanged(string value) => OnPropertyChanged(nameof(FilterValue));

    partial void OnSelectedOptionChanged(WcsOption? value)
    {
        OnPropertyChanged(nameof(FilterValue));
        OnPropertyChanged(nameof(PlaceholderVisibility));
    }
}

/// <summary>工具栏上的自定义动作按钮（页面自己的业务操作）。</summary>
public sealed class WcsToolAction
{
    public string Key { get; set; } = string.Empty;

    public string LabelKey { get; set; } = string.Empty;

    public string Icon { get; set; } = "CircleOutline";

    public bool IsPrimary { get; set; }

    /// <summary>业务动作（由绑定命令提供）。</summary>
    public System.Windows.Input.ICommand? Command { get; set; }

    /// <summary>是否需要先选中一行。</summary>
    public bool RequiresSelection { get; set; }
}

/// <summary>CSV 读写辅助（Excel 兼容）。</summary>
internal static class WcsCsv
{
    /// <summary>带 BOM 的 UTF-8：不写 BOM 的话 Excel 打开中文全是乱码。</summary>
    public static readonly System.Text.Encoding Encoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public static string Escape(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Contains(',') || text.Contains('"') || text.Contains('\n') || text.Contains('\r'))
            return "\"" + text.Replace("\"", "\"\"") + "\"";

        return text;
    }

    /// <summary>按 CSV 规则切分一行（支持引号包裹与转义引号）。</summary>
    public static List<string> Split(string line)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(line)) return result;

        var current = new System.Text.StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];

            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(ch);
                }
            }
            else if (ch == '"')
            {
                inQuotes = true;
            }
            else if (ch == ',')
            {
                result.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        result.Add(current.ToString().Trim());
        return result;
    }
}
