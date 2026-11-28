using CommunityToolkit.Mvvm.ComponentModel;
using WhTechGP.Application.Services;
using WhTechGP.Infrastructure.Data;

namespace WhTechGP.Plugins.Wcs.Common;

/// <summary>
/// 非 CRUD 页面（首页看板、2D 站台监控、设备控制中心）的 ViewModel 基类。
/// <para>
/// 与 <see cref="WcsCrudViewModel{T}"/> 的分工：那种是「表格 + 增删改查」，
/// 这种是「统计卡片 / 画布 / 定时刷新」。共同点只有语言服务与状态栏，所以单独抽一层。
/// </para>
/// </summary>
public abstract partial class WcsPageViewModel : ObservableObject, IWcsLanguageAware
{
    protected readonly IServiceProvider ServiceProvider;
    protected readonly IUnitOfWork UnitOfWork;
    protected readonly IWcsLookupService? Lookups;

    public ILanguageService? LanguageService { get; }

    protected WcsPageViewModel(
        IServiceProvider serviceProvider,
        IUnitOfWork unitOfWork,
        ILanguageService? languageService = null,
        IWcsLookupService? lookups = null)
    {
        ServiceProvider = serviceProvider;
        UnitOfWork = unitOfWork;
        LanguageService = languageService;
        Lookups = lookups;

        if (languageService is not null)
            languageService.LanguageChanged += OnLanguageChanged;
    }

    [ObservableProperty] private string _statusMessage = string.Empty;

    [ObservableProperty] private bool _isLoading;

    /// <summary>页面标题（子类覆写）。</summary>
    public virtual string PageTitle => string.Empty;

    public string Localize(string key) => L(key);

    protected string L(string key) => LanguageService?.GetString(key) ?? key;

    /// <summary>刷新页面数据（子类实现）。</summary>
    public abstract Task RefreshAsync();

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(PageTitle));
        LocalizeStrings();
        _ = RefreshAsync();
    }

    /// <summary>语言切换时刷新子类的动态文案（如「共 N 个任务」这类拼好的句子）。</summary>
    protected virtual void LocalizeStrings()
    {
    }

    protected async Task<T?> ScalarAsync<T>(string sql, object? parameters = null)
    {
        var (connection, owns) = UnitOfWork.AcquireReadConnection();

        try
        {
            var result = await Dapper.SqlMapper.ExecuteScalarAsync<T>(
                connection, new Dapper.CommandDefinition(sql, parameters, UnitOfWork.Transaction));

            return result;
        }
        catch (Exception ex)
        {
            // 看板类页面的统计值取不到时应显示占位，但不能静默——状态栏要给出原因
            LastQueryError = ex.Message;
            return default;
        }
        finally
        {
            if (owns) connection.Dispose();
        }
    }

    protected async Task<List<T>> QueryAsync<T>(string sql, object? parameters = null)
    {
        var (connection, owns) = UnitOfWork.AcquireReadConnection();

        try
        {
            var rows = await Dapper.SqlMapper.QueryAsync<T>(
                connection, new Dapper.CommandDefinition(sql, parameters, UnitOfWork.Transaction));

            return rows.ToList();
        }
        catch (Exception ex)
        {
            // 统计类页面在数据库暂时不可达时应显示占位而不是整页报错，
            // 但必须把错误暴露到状态栏——否则界面上只看到一排 0，无法判断是真的没有数据还是查询失败
            LastQueryError = ex.Message;
            StatusMessage = ex.Message;
            return new List<T>();
        }
        finally
        {
            if (owns) connection.Dispose();
        }
    }

    /// <summary>最近一次查询失败的原因（供状态栏展示与自检断言）。</summary>
    public string? LastQueryError { get; protected set; }

    /// <summary>用方言引用表名（避免 SQL 里硬编码反引号，SQL Server/SQLite 也能跑）。</summary>
    protected string Table(string name) => UnitOfWork.Dialect.Quote(name);
}
