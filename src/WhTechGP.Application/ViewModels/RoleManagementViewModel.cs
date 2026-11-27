using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities;

namespace WhTechGP.Application.ViewModels;

/// <summary>角色列表行。</summary>
public partial class RoleRowItem : ObservableObject
{
    public long Id { get; set; }

    [ObservableProperty] private string _roleCode = "";
    [ObservableProperty] private string _roleName = "";

    /// <summary>界面显示名：内置角色走资源键，自定义角色用数据库原名。</summary>
    [ObservableProperty] private string _displayName = "";

    [ObservableProperty] private string? _description;
    [ObservableProperty] private int _userCount;
    [ObservableProperty] private int _menuCount;
    [ObservableProperty] private int _permissionCount;

    public bool IsBuiltIn => string.Equals(RoleCode, "admin", StringComparison.OrdinalIgnoreCase);
}

/// <summary>权限码勾选项。</summary>
public partial class PermissionItem : ObservableObject
{
    public string Code { get; set; } = string.Empty;

    public string Group { get; set; } = "General";

    public string? Description { get; set; }

    [ObservableProperty] private bool _isChecked;

    public bool IsDangerous { get; set; }
}

/// <summary>
/// 角色与权限管理页 ViewModel：角色 CRUD + 菜单权限树 + 操作权限码。
/// <para>
/// 「菜单权限」和「操作权限」是两件事：前者控制能不能看见页面，
/// 后者控制能不能点「强制完工」「删除单据」这类高危按钮。
/// 只做前者，工业软件里该拦的操作一个都拦不住。
/// </para>
/// </summary>
public partial class RoleManagementViewModel : ObservableObject
{
    private readonly IRoleService _roleService;
    private readonly IUserManagementService _userService;
    private readonly ILanguageService? _languageService;

    public ObservableCollection<RoleRowItem> Roles { get; } = new();

    /// <summary>菜单权限树（当前选中角色）。</summary>
    public ObservableCollection<MenuPermissionNode> MenuTree { get; } = new();

    public ObservableCollection<PermissionItem> Permissions { get; } = new();

    [ObservableProperty] private RoleRowItem? _selectedRole;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _isEditing;

    // —— 编辑中的角色字段 ——
    [ObservableProperty] private string _editRoleCode = "";
    [ObservableProperty] private string _editRoleName = "";
    [ObservableProperty] private string? _editDescription;

    public RoleManagementViewModel(
        IRoleService roleService,
        IUserManagementService userService,
        ILanguageService? languageService = null)
    {
        _roleService = roleService;
        _userService = userService;
        _languageService = languageService;

        StatusMessage = L("StatusReady");

        if (languageService is not null)
            languageService.LanguageChanged += OnLanguageChanged;
    }

    /// <summary>取本地化文本；未注入语言服务时回退到资源键本身。</summary>
    private string L(string key) => _languageService?.GetString(key) ?? key;

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        StatusMessage = L("StatusReady");
        _ = LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            await LoadRolesAsync();
            await LoadPermissionsAsync();
            StatusMessage = string.Format(L("Role.CountFormat"), Roles.Count);
        }
        catch (Exception ex)
        {
            StatusMessage = L("Role.LoadFailed") + "：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadRolesAsync()
    {
        var roles = await _roleService.GetAllRolesAsync();

        Roles.Clear();

        foreach (var r in roles)
        {
            var menuIds = await _roleService.GetRoleMenuIdsAsync(r.Id);
            var permissionCodes = await _roleService.GetRolePermissionsAsync(r.Id);

            Roles.Add(new RoleRowItem
            {
                Id = r.Id,
                RoleCode = r.RoleCode,
                RoleName = r.RoleName,
                DisplayName = LocalizeRole(r.RoleCode, r.RoleName),
                Description = r.Description,
                UserCount = await _roleService.CountUsersAsync(r.Id),
                MenuCount = menuIds.Count,
                PermissionCount = permissionCodes.Count,
            });
        }
    }

    /// <summary>内置角色（admin / user）名走资源键，其余保持数据库中的名字。</summary>
    private string LocalizeRole(string? roleCode, string fallback)
        => string.IsNullOrWhiteSpace(roleCode)
            ? fallback
            : _languageService?.GetStringOrNull("Role.BuiltIn." + roleCode) ?? fallback;

    private async Task LoadPermissionsAsync()
    {
        var all = await _roleService.GetAvailablePermissionsAsync();

        Permissions.Clear();
        foreach (var p in all)
        {
            Permissions.Add(new PermissionItem
            {
                Code = p.Code,
                Group = LocalizeGroup(p.Group),
                Description = LocalizePermission(p.Code, p.Description, p.DescriptionEn),
                IsDangerous = p.IsDangerous,
            });
        }
    }

    /// <summary>权限分组名走资源键（System / Data / Report）。</summary>
    private string LocalizeGroup(string group)
        => _languageService?.GetStringOrNull("Permission.Group." + group) ?? group;

    /// <summary>权限说明优先用资源键，未收录时退回内置的中英文描述。</summary>
    private string? LocalizePermission(string code, string? desc, string? descEn)
    {
        var localized = _languageService?.GetStringOrNull("Permission." + code);
        if (!string.IsNullOrEmpty(localized)) return localized;

        var isChinese = _languageService?.CurrentLanguage.Code.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ?? true;
        return isChinese ? desc : descEn ?? desc;
    }

    partial void OnSelectedRoleChanged(RoleRowItem? value)
    {
        _ = LoadRoleDetailAsync();
    }

    private async Task LoadRoleDetailAsync()
    {
        if (SelectedRole is null)
        {
            MenuTree.Clear();
            foreach (var p in Permissions) p.IsChecked = false;
            return;
        }

        try
        {
            IsBusy = true;

            EditRoleCode = SelectedRole.RoleCode;
            EditRoleName = SelectedRole.RoleName;
            EditDescription = SelectedRole.Description;

            var menus = await _userService.GetAllMenusAsync();
            var granted = (await _roleService.GetRoleMenuIdsAsync(SelectedRole.Id)).ToHashSet();

            MenuTree.Clear();
            foreach (var node in BuildMenuTree(menus, granted))
                MenuTree.Add(node);

            var codes = (await _roleService.GetRolePermissionsAsync(SelectedRole.Id))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // 超级权限 * 视为拥有全部
            var hasAll = codes.Contains("*");

            foreach (var p in Permissions)
                p.IsChecked = hasAll || codes.Contains(p.Code);

            StatusMessage = string.Format(L("Role.PermLoaded"), SelectedRole.RoleName);
        }
        catch (Exception ex)
        {
            StatusMessage = L("Role.PermLoadFailed") + "：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---------------------------------------------------------------- 角色 CRUD

    [RelayCommand]
    private void BeginAdd()
    {
        SelectedRole = null;
        EditRoleCode = string.Empty;
        EditRoleName = string.Empty;
        EditDescription = null;
        IsEditing = true;

        foreach (var p in Permissions) p.IsChecked = false;
        MenuTree.Clear();

        StatusMessage = L("Role.FillNewHint");
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(EditRoleCode) || string.IsNullOrWhiteSpace(EditRoleName))
        {
            StatusMessage = L("Role.CodeNameRequired");
            return;
        }

        IsBusy = true;
        try
        {
            long roleId;

            if (SelectedRole is null)
            {
                var created = await _roleService.CreateRoleAsync(EditRoleCode, EditRoleName, EditDescription);
                if (!created.Success || created.Data is null)
                {
                    StatusMessage = created.Message;
                    return;
                }

                roleId = created.Data.Id;
            }
            else
            {
                roleId = SelectedRole.Id;

                var role = new Role
                {
                    Id = roleId,
                    RoleCode = EditRoleCode.Trim(),
                    RoleName = EditRoleName.Trim(),
                    Description = EditDescription,
                };

                var updated = await _roleService.UpdateRoleAsync(role);
                if (!updated.Success)
                {
                    StatusMessage = updated.Message;
                    return;
                }
            }

            await SavePermissionsAsync(roleId);

            IsEditing = false;
            await LoadRolesAsync();

            SelectedRole = Roles.FirstOrDefault(r => r.Id == roleId);
            StatusMessage = L("Role.Saved");
        }
        catch (Exception ex)
        {
            StatusMessage = L("Role.SaveFailed") + "：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SavePermissionsAsync(long roleId)
    {
        var menuIds = CollectCheckedMenuIds(MenuTree);
        var menuResult = await _roleService.SetRoleMenusAsync(roleId, menuIds);
        if (!menuResult.Success) throw new InvalidOperationException(menuResult.Message);

        var codes = Permissions.Where(p => p.IsChecked).Select(p => p.Code).ToList();
        var permissionResult = await _roleService.SetRolePermissionsAsync(roleId, codes);
        if (!permissionResult.Success) throw new InvalidOperationException(permissionResult.Message);
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (SelectedRole is null)
        {
            StatusMessage = L("Role.SelectFirst");
            return;
        }

        if (SelectedRole.UserCount > 0)
        {
            StatusMessage = string.Format(L("Role.HasUsers"), SelectedRole.UserCount);
            return;
        }

        var confirm = MessageBox.Show(
            string.Format(L("Role.DeleteConfirmBody"), SelectedRole.RoleName),
            L("Role.DeleteConfirmTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (confirm != MessageBoxResult.Yes) return;

        var result = await _roleService.DeleteRoleAsync(SelectedRole.Id);
        StatusMessage = result.Message;

        if (result.Success)
        {
            SelectedRole = null;
            await LoadRolesAsync();
        }
    }

    [RelayCommand]
    private async Task CopyAsync()
    {
        if (SelectedRole is null)
        {
            StatusMessage = L("Role.SelectFirst");
            return;
        }

        var newCode = SelectedRole.RoleCode + "_copy";
        var result = await _roleService.CopyRoleAsync(
            SelectedRole.Id, newCode, SelectedRole.RoleName + " " + L("Role.CopySuffix"));

        StatusMessage = result.Message;

        if (result.Success) await LoadRolesAsync();
    }

    [RelayCommand]
    private void SelectAllPermissions()
    {
        foreach (var p in Permissions) p.IsChecked = true;
    }

    [RelayCommand]
    private void ClearPermissions()
    {
        foreach (var p in Permissions) p.IsChecked = false;
    }

    [RelayCommand]
    private void SelectAllMenus()
    {
        foreach (var node in MenuTree) node.IsChecked = true;
    }

    [RelayCommand]
    private void ClearMenus()
    {
        foreach (var node in MenuTree) node.IsChecked = false;
    }

    // ---------------------------------------------------------------- 菜单树

    private IEnumerable<MenuPermissionNode> BuildMenuTree(IEnumerable<Menu> menus, HashSet<long> granted)
    {
        var all = menus.OrderBy(m => m.Sort).ThenBy(m => m.Id).ToList();

        var map = new Dictionary<long, MenuPermissionNode>();
        foreach (var m in all)
        {
            map[m.Id] = new MenuPermissionNode
            {
                Id = m.Id,
                Name = ResolveName(m),
                IsGroup = string.IsNullOrWhiteSpace(m.WpfTypeName),
            };
        }

        var roots = new List<MenuPermissionNode>();

        foreach (var m in all)
        {
            var node = map[m.Id];

            if (m.ParentId != 0 && map.TryGetValue(m.ParentId, out var parent))
            {
                node.Parent = parent;
                parent.Children.Add(node);
            }
            else
            {
                roots.Add(node);
            }
        }

        foreach (var m in all)
        {
            var node = map[m.Id];
            if (node.Children.Count == 0)
                node.SetCheckedSilently(granted.Contains(m.Id));
        }

        foreach (var root in roots) root.RefreshTriState();

        return roots;
    }

    private string ResolveName(Menu menu)
    {
        if (!string.IsNullOrWhiteSpace(menu.ResourceKey) && _languageService is not null)
        {
            var localized = _languageService.GetStringOrNull(menu.ResourceKey!);
            if (!string.IsNullOrEmpty(localized)) return localized!;
        }

        var isChinese = _languageService?.CurrentLanguage.Code.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ?? true;
        var name = isChinese ? menu.Name : menu.NameEn;

        return string.IsNullOrWhiteSpace(name) ? menu.Name : name;
    }

    private static List<long> CollectCheckedMenuIds(IEnumerable<MenuPermissionNode> nodes)
    {
        var ids = new List<long>();

        foreach (var node in nodes)
        {
            if (node.IsChecked == true) ids.Add(node.Id);
            ids.AddRange(CollectCheckedMenuIds(node.Children));
        }

        return ids;
    }
}

/// <summary>菜单权限树节点（三态）。</summary>
public partial class MenuPermissionNode : ObservableObject
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsGroup { get; set; }

    public MenuPermissionNode? Parent { get; set; }

    private bool? _isChecked = false;

    public bool? IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked == value) return;

            _isChecked = value;
            OnPropertyChanged();

            if (value is not null)
            {
                foreach (var child in Children)
                    child.SetCheckedSilently(value.Value);
            }

            Parent?.Recalculate();
        }
    }

    public ObservableCollection<MenuPermissionNode> Children { get; } = new();

    internal void SetCheckedSilently(bool value)
    {
        _isChecked = value;
        OnPropertyChanged(nameof(IsChecked));

        foreach (var child in Children)
            child.SetCheckedSilently(value);
    }

    internal void Recalculate()
    {
        if (Children.Count == 0) return;

        var hasChecked = Children.Any(c => c._isChecked == true);
        var hasUnchecked = Children.Any(c => c._isChecked == false);
        var hasPartial = Children.Any(c => c._isChecked == null);

        var computed = (hasPartial || (hasChecked && hasUnchecked)) ? (bool?)null : hasChecked;

        if (_isChecked == computed) return;

        _isChecked = computed;
        OnPropertyChanged(nameof(IsChecked));

        Parent?.Recalculate();
    }

    public void RefreshTriState()
    {
        foreach (var child in Children) child.RefreshTriState();
        Recalculate();
    }
}
