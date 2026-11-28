using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// 系统管理 → 部门管理（树形货主结构）。
/// <para>
/// 用「左侧树 + 右侧当前节点详情」而不是树表：货主层级在现场通常只有 2~3 层，
/// 树表的横向滚动与列对齐反而更难读。筛选器用父级名称做前缀匹配，
/// 这样选中一个货主就能看到它下面全部子货主。
/// </para>
/// </summary>
public partial class DepartmentViewModel : WcsCrudViewModel<WcsDepartment>
{
    /// <summary>所有部门（用于左侧树）。</summary>
    public System.Collections.ObjectModel.ObservableCollection<DepartmentNode> Tree { get; } = new();

    [ObservableProperty] private DepartmentNode? _selectedNode;

    /// <summary>供「新增」时作为父级下拉的候选（含根）。</summary>
    public System.Collections.ObjectModel.ObservableCollection<WcsOption> ParentOptions { get; } = new();

    public DepartmentViewModel(
        IRepository<WcsDepartment> repository,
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
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(200),
            new WcsFieldDefinition("ParentId", WcsKeys.Field.ParentId, WcsEditorKind.Integer).WithWidth(110),
            new WcsFieldDefinition("Ancestors", WcsKeys.Field.Ancestors).WithWidth(200),
            new WcsFieldDefinition("Sort", WcsKeys.Field.Sort, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("IsEnabled", WcsKeys.Field.Enabled, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Department;

    protected override string? OrderBy => $"{Q("ParentId")} ASC, {Q("Sort")} ASC";

    public override async Task InitializeAsync()
    {
        await LoadTreeAsync();
        await base.InitializeAsync();
    }

    /// <summary>选中树节点时，右侧列表只看该节点及其子节点。</summary>
    private async Task LoadTreeAsync()
    {
        try
        {
            var all = (await Repository.GetAllAsync())
                .OrderBy(d => d.Sort)
                .ThenBy(d => d.Name)
                .ToList();

            var current = SelectedNode?.Id;

            Tree.Clear();
            ParentOptions.Clear();
            ParentOptions.Add(new WcsOption("0", L(WcsKeys.Message.RootNode)));

            foreach (var node in DepartmentNode.Build(all))
            {
                Tree.Add(node);
                ParentOptions.Add(new WcsOption(node.Id.ToString(), node.Name));
            }

            if (current is { } id)
                SelectedNode = FindNode(Tree, id);
        }
        catch (Exception ex)
        {
            StatusMessage = L(WcsKeys.Message.LoadFailed) + "：" + ex.Message;
        }
    }

    private static DepartmentNode? FindNode(IEnumerable<DepartmentNode> nodes, long id)
    {
        foreach (var node in nodes)
        {
            if (node.Id == id) return node;

            var hit = FindNode(node.Children, id);
            if (hit is not null) return hit;
        }

        return null;
    }

    partial void OnSelectedNodeChanged(DepartmentNode? value)
    {
        PageIndex = 1;
        _ = LoadAsync();
    }

    /// <summary>选中节点即按它的层级路径做前缀筛选。</summary>
    protected override string? BuildWhere(out object? parameters)
    {
        if (SelectedNode is not { } node)
        {
            parameters = null;
            return null;
        }

        // 用 Ancestors 前缀匹配可以把整棵子树一次捞出来（含自己）。
        // 前缀串在 C# 侧拼好再作为参数传入，避免依赖 CONCAT() 这类方言函数。
        var prefix = string.IsNullOrEmpty(node.Ancestors) ? node.Id.ToString() : $"{node.Ancestors},{node.Id}";

        parameters = new
        {
            Id = node.Id,
            Prefix = prefix,
            PrefixLike = $"{prefix},%",
        };

        return $"({Q("Id")} = @Id OR {Q("Ancestors")} = @Prefix OR {Q("Ancestors")} LIKE @PrefixLike)";
    }

    protected override void ApplyDefaults(WcsDepartment entity)
    {
        if (entity.ParentId == 0 && SelectedNode is { } parent)
            entity.ParentId = parent.Id;
    }

    protected override void OnLanguageChangedCore()
    {
        _ = LoadTreeAsync();
    }
}

/// <summary>部门树节点。</summary>
public partial class DepartmentNode : ObservableObject
{
    public long Id { get; set; }

    public long ParentId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Ancestors { get; set; }

    public int Sort { get; set; }

    public bool IsEnabled { get; set; } = true;

    [ObservableProperty] private bool _isExpanded = true;

    public System.Collections.ObjectModel.ObservableCollection<DepartmentNode> Children { get; } = new();

    /// <summary>把扁平列表组装成树。父节点缺失时降级为根节点，避免整棵子树在界面上消失。</summary>
    public static List<DepartmentNode> Build(IEnumerable<WcsDepartment> flat)
    {
        var nodes = flat.Select(d => new DepartmentNode
        {
            Id = d.Id,
            ParentId = d.ParentId,
            Name = d.Name,
            Ancestors = d.Ancestors,
            Sort = d.Sort,
            IsEnabled = d.IsEnabled,
        }).ToList();

        var byId = nodes.ToDictionary(n => n.Id);
        var roots = new List<DepartmentNode>();

        foreach (var node in nodes)
        {
            if (node.ParentId != 0 && byId.TryGetValue(node.ParentId, out var parent))
                parent.Children.Add(node);
            else
                roots.Add(node);
        }

        return roots;
    }
}

/// <summary>系统管理 → 岗位管理。</summary>
public partial class PostViewModel : WcsCrudViewModel<WcsPost>
{
    public PostViewModel(
        IRepository<WcsPost> repository,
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
            new WcsFieldDefinition("Code", WcsKeys.Field.PostCode).Required().WithWidth(140),
            new WcsFieldDefinition("Name", WcsKeys.Field.Name).Required().WithWidth(180),
            new WcsFieldDefinition("Sort", WcsKeys.Field.Sort, WcsEditorKind.Integer).WithWidth(90),
            new WcsFieldDefinition("IsEnabled", WcsKeys.Field.Enabled, WcsEditorKind.Boolean).WithWidth(100),
            new WcsFieldDefinition("CreatedBy", WcsKeys.Field.CreatedBy, WcsEditorKind.ReadOnly).HideInEditor().WithWidth(100),
        };
    }

    protected override string TitleKey => WcsKeys.Page.Post;

    protected override string? OrderBy => $"{Q("Sort")} ASC, {Q("Code")} ASC";
}
