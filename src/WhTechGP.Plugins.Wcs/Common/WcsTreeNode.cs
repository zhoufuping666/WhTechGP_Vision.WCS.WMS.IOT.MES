using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// 树形数据的通用节点（菜单管理、部门管理、执行器分组等）。
/// <para>
/// Id / ParentId 用 long 保持与实体一致；Name 为显示名；Children 为子节点。
/// </para>
/// </summary>
public partial class WcsTreeNode : ObservableObject
{
    public long Id { get; set; }

    public long ParentId { get; set; }

    [ObservableProperty] private string _name = string.Empty;

    /// <summary>节点图标（MaterialDesign PackIconKind 名称）。</summary>
    [ObservableProperty] private string _icon = "CircleOutline";

    /// <summary>排序号。</summary>
    [ObservableProperty] private int _sort;

    /// <summary>是否启用。</summary>
    [ObservableProperty] private bool _isEnabled = true;

    /// <summary>是否展开（绑定到 TreeViewItem.IsExpanded）。</summary>
    [ObservableProperty] private bool _isExpanded = true;

    /// <summary>树上的附加信息（如权限标识、组件路径）。</summary>
    [ObservableProperty] private string _extra = string.Empty;

    /// <summary>原始实体引用（保存时用）。</summary>
    public object? Entity { get; set; }

    public ObservableCollection<WcsTreeNode> Children { get; } = new();

    /// <summary>父节点引用（删除后刷新树用）。</summary>
    public WcsTreeNode? Parent { get; set; }

    /// <summary>把扁平列表装配成树。</summary>
    public static ObservableCollection<WcsTreeNode> Build(
        IEnumerable<WcsTreeNode> flat,
        Func<WcsTreeNode, long> idSelector,
        Func<WcsTreeNode, long> parentSelector)
    {
        var list = flat.ToList();
        var map = list.ToDictionary(n => idSelector(n));

        var roots = new ObservableCollection<WcsTreeNode>();

        foreach (var node in list)
        {
            var parentId = parentSelector(node);

            // 父节点不存在（被权限过滤掉了 / 数据脏了）时降级为根节点，
            // 否则整个子树会在界面上凭空消失——这类「数据看不见」的问题现场最难定位。
            if (parentId != 0 && map.TryGetValue(parentId, out var parent) && !ReferenceEquals(parent, node))
            {
                parent.Children.Add(node);
                node.Parent = parent;
            }
            else
            {
                roots.Add(node);
            }
        }

        SortRecursive(roots);
        return roots;
    }

    private static void SortRecursive(IEnumerable<WcsTreeNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.Children.Count > 0) SortRecursive(node.Children);
        }
    }

    /// <summary>递归遍历自身与所有后代。</summary>
    public IEnumerable<WcsTreeNode> Flatten()
    {
        yield return this;

        foreach (var child in Children)
        {
            foreach (var descendant in child.Flatten())
                yield return descendant;
        }
    }
}
