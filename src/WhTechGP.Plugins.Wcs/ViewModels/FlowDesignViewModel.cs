using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Domain.Entities.Wcs;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Plugins.Wcs.Common;

namespace WhTechGP.Plugins.Wcs.ViewModels;

/// <summary>
/// 仓库「流程设计」弹窗。
/// <para>
/// 原型上这是一个可拖拽的流程图编辑器。这里刻意做成**只读的链路展示**：
/// 流程节点最终会决定任务下发顺序（上架策略 → 执行器序列），
/// 做一个能改但不是真在执行的可视化编辑器，现场配出来的流程与实际运行不一致时极难排查，
/// 风险远大于便利。因此只把「当前配置实际长什么样」直观地摆出来，改配置仍走字段表单。
/// </para>
/// </summary>
public partial class FlowDesignViewModel : ObservableObject, IWcsLanguageAware
{
    private readonly IUnitOfWork _unitOfWork;

    public FlowDesignViewModel(
        WcsWarehouse warehouse,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null)
    {
        Warehouse = warehouse;
        _unitOfWork = unitOfWork;
        LanguageService = languageService;
    }

    public WcsWarehouse Warehouse { get; }

    public ILanguageService? LanguageService { get; }

    public string Localize(string key) => L(key);

    public string Title => $"{L(WcsKeys.Action.FlowDesign)} - {Warehouse.Name}";

    /// <summary>流程节点（按执行顺序排列）。</summary>
    public ObservableCollection<FlowNode> Nodes { get; } = new();

    /// <summary>展示用摘要（仓库类型 / 上架策略 / 测试模式）。</summary>
    public ObservableCollection<FlowProperty> Properties { get; } = new();

    [ObservableProperty] private string _emptyText = string.Empty;

    [ObservableProperty] private bool _isLoading;

    [RelayCommand]
    public async Task InitializeAsync()
    {
        IsLoading = true;
        try
        {
            Properties.Clear();
            Properties.Add(new FlowProperty(L(WcsKeys.Field.Warehouse), Warehouse.Code));
            Properties.Add(new FlowProperty(L(WcsKeys.Field.Type), LocalizeWarehouseType(Warehouse.WarehouseType)));
            Properties.Add(new FlowProperty(L(WcsKeys.Field.PutawayStrategy), Warehouse.PutawayStrategy ?? "-"));
            Properties.Add(new FlowProperty(L(WcsKeys.Field.TestMode), Warehouse.TestMode ? L(WcsKeys.Value.Yes) : L(WcsKeys.Value.No)));

            Nodes.Clear();

            // 1) 入口节点：WMS 下发任务。库上没地方记录接口是否接通，
            //    这里用配置的底座路径（BasePath）作为可核对的凭据，为空即视为未配置。
            Nodes.Add(new FlowNode
            {
                Index = Nodes.Count + 1,
                Title = L("Wcs.V.FlowWmsTask"),
                Detail = string.IsNullOrWhiteSpace(Warehouse.BasePath) ? L(WcsKeys.Value.Disabled) : Warehouse.BasePath,
                IsTerminal = false,
            });

            // 2) 策略节点：该仓库配置的上架策略
            Nodes.Add(new FlowNode
            {
                Index = Nodes.Count + 1,
                Title = L("Wcs.V.FlowStrategy"),
                Detail = string.IsNullOrWhiteSpace(Warehouse.PutawayStrategy) ? "-" : Warehouse.PutawayStrategy,
                IsTerminal = false,
            });

            // 3) 执行器节点：读库区→全局的启用执行器，按分组与排序展开
            var executors = await QueryExecutorsAsync();
            foreach (var executor in executors)
            {
                Nodes.Add(new FlowNode
                {
                    Index = Nodes.Count + 1,
                    Title = executor.Title,
                    Detail = executor.Detail,
                    IsTerminal = false,
                });
            }

            // 4) 终止节点：设备执行
            Nodes.Add(new FlowNode
            {
                Index = Nodes.Count + 1,
                Title = L("Wcs.V.FlowDeviceExec"),
                Detail = L(WcsKeys.Value.Running),
                IsTerminal = true,
            });

            EmptyText = L(WcsKeys.Message.NoData);
        }
        catch
        {
            // 流程展示失败不应阻断弹窗（现场常在没有正式数据的库上看配置）
            EmptyText = L(WcsKeys.Message.NoData);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task<List<FlowNode>> QueryExecutorsAsync()
    {
        var result = new List<FlowNode>();

        try
        {
            var table = _unitOfWork.Dialect.Quote("wcs_executor");

            var sql = $@"SELECT {Quote("Name")} AS Name,
                                {Quote("GroupName")} AS GroupName,
                                {Quote("ClassName")} AS ClassName,
                                {Quote("MethodName")} AS MethodName
                         FROM {table}
                         WHERE {Quote("IsDeleted")} = 0
                         ORDER BY {Quote("GroupName")}, {Quote("Sort")}, {Quote("Id")}";

            var rows = await Dapper.SqlMapper.QueryAsync<ExecutorLite>(
                _unitOfWork.Connection,
                new Dapper.CommandDefinition(sql, null, _unitOfWork.Transaction));

            foreach (var row in rows)
            {
                var detail = string.IsNullOrWhiteSpace(row.ClassName)
                    ? row.GroupName ?? string.Empty
                    : $"{row.GroupName} · {row.ClassName}.{row.MethodName}";

                result.Add(new FlowNode { Title = row.Name ?? string.Empty, Detail = detail });
            }
        }
        catch
        {
            // 执行器表可能尚为空表
        }

        return result;
    }

    private string Quote(string identifier) => _unitOfWork.Dialect.Quote(identifier);

    /// <summary>仓库类型取值在库里可能是编码或中文描述，两种都兼容。</summary>
    private string LocalizeWarehouseType(string? type)
    {
        if (string.IsNullOrWhiteSpace(type)) return "-";

        return type switch
        {
            "stacker" or "拆垛机仓库" => L("Wcs.V.WarehouseStacker"),
            "fourway" or "四向车仓库" => L("Wcs.V.WarehouseFourWay"),
            _ => type,
        };
    }

    [RelayCommand]
    private void Close() => RequestClose?.Invoke(this, EventArgs.Empty);

    public event EventHandler? RequestClose;

    private string L(string key) => LanguageService?.GetString(key) ?? key;

    private sealed class ExecutorLite
    {
        public string? Name { get; set; }
        public string? GroupName { get; set; }
        public string? ClassName { get; set; }
        public string? MethodName { get; set; }
    }
}

/// <summary>流程图上的一个节点。</summary>
public sealed class FlowNode
{
    /// <summary>序号（第几步）。</summary>
    public int Index { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Detail { get; set; }

    /// <summary>是否终止节点（视觉上加粗底色）。</summary>
    public bool IsTerminal { get; set; }

    /// <summary>序号文本。</summary>
    public string IndexText => Index.ToString();
}

/// <summary>弹窗顶部的只读属性行。</summary>
public sealed class FlowProperty
{
    public FlowProperty(string label, string value)
    {
        Label = label;
        Value = value;
    }

    public string Label { get; }

    public string Value { get; }
}
