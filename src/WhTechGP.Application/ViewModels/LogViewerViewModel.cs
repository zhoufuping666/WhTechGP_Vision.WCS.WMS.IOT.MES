using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;
using WhTechGP.Core;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Win32;

namespace WhTechGP.Application.ViewModels;

/// <summary>
/// 日志管理页 ViewModel：多条件分页查询 + 级别统计 + 导出 + 清理 + 自动刷新。
/// <para>
/// 注意实现了 <see cref="IDisposable"/>：页面关闭后必须停掉刷新定时器，
/// 否则定时器持有 VM 引用，长期运行的客户端会一点点泄漏内存。
/// </para>
/// </summary>
public partial class LogViewerViewModel : ObservableObject, IDisposable
{
    private readonly ILogService _logService;
    private readonly ILanguageService _languageService;
    private readonly DispatcherTimer? _refreshTimer;
    private bool _disposed;

    public ObservableCollection<LogEntry> Logs { get; } = new();

    /// <summary>级别筛选开关（界面用 CheckBox 双向绑定）。</summary>
    public ObservableCollection<LevelFilterItem> LevelFilters { get; } = new();

    [ObservableProperty] private string? _keyword;

    [ObservableProperty] private string? _source;

    [ObservableProperty] private DateTime? _from;

    [ObservableProperty] private DateTime? _to;

    [ObservableProperty] private long _totalCount;

    [ObservableProperty] private int _pageIndex = 1;

    [ObservableProperty] private int _pageSize = 50;

    /// <summary>每页条数下拉索引（避免 ComboBox 直接绑定 int 的转换陷阱）。</summary>
    public int PageSizeIndex
    {
        get => PageSize switch
        {
            100 => 1,
            200 => 2,
            500 => 3,
            _ => 0,
        };
        set
        {
            PageSize = value switch
            {
                1 => 100,
                2 => 200,
                3 => 500,
                _ => 50,
            };
            _ = SearchAsync();
        }
    }

    [ObservableProperty] private int _pageCount;

    [ObservableProperty] private bool _isBusy;

    [ObservableProperty] private string _statusMessage = "";

    [ObservableProperty] private bool _autoRefresh;

    [ObservableProperty] private int _retentionDays = 30;

    /// <summary>级别统计文本（如「错误 12 · 警告 30」）。</summary>
    [ObservableProperty] private string _statisticsText = "";

    /// <summary>库内日志总容量提示。</summary>
    [ObservableProperty] private string _capacityText = "";

    public LogViewerViewModel(ILogService logService, ILanguageService languageService)
    {
        _logService = logService;
        _languageService = languageService;

        _languageService.LanguageChanged += OnLanguageChanged;
        StatusMessage = L("StatusReady");

        foreach (var level in LogLevels.All)
            LevelFilters.Add(new LevelFilterItem { Level = level, IsSelected = true });

        From = DateTime.Today.AddDays(-7);

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _refreshTimer.Tick += async (_, _) =>
        {
            if (AutoRefresh && !IsBusy) await SearchAsync();
        };

        _ = LoadRetentionAsync();
        _ = SearchAsync();
    }

    partial void OnAutoRefreshChanged(bool value)
    {
        if (_refreshTimer is null) return;

        if (value) _refreshTimer.Start();
        else _refreshTimer.Stop();
    }

    // ---------------------------------------------------------------- 查询

    [RelayCommand]
    private async Task SearchAsync()
    {
        if (IsBusy) return;

        IsBusy = true;
        try
        {
            var query = BuildQuery();
            var page = await _logService.QueryAsync(query);

            Logs.Clear();
            foreach (var item in page.Items) Logs.Add(item);

            TotalCount = page.TotalCount;
            PageCount = page.PageCount;
            if (PageIndex > PageCount && PageCount > 0) PageIndex = PageCount;

            StatusMessage = string.Format(L("Log.StatusFormat"), page.TotalCount, page.PageIndex, page.PageCount);

            await LoadStatisticsAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = L("Log.LoadFailed") + "：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RefreshAsync() => await SearchAsync();

    [RelayCommand]
    private async Task FirstPageAsync()
    {
        if (PageIndex == 1) return;
        PageIndex = 1;
        await SearchAsync();
    }

    [RelayCommand]
    private async Task PreviousPageAsync()
    {
        if (PageIndex <= 1) return;
        PageIndex--;
        await SearchAsync();
    }

    [RelayCommand]
    private async Task NextPageAsync()
    {
        if (PageIndex >= PageCount) return;
        PageIndex++;
        await SearchAsync();
    }

    [RelayCommand]
    private async Task LastPageAsync()
    {
        if (PageCount == 0 || PageIndex == PageCount) return;
        PageIndex = PageCount;
        await SearchAsync();
    }

    /// <summary>快捷时间范围：0=今天 7=近7天 30=近30天 -1=全部。</summary>
    [RelayCommand]
    private async Task QuickRangeAsync(string days)
    {
        if (!int.TryParse(days, out var d)) return;

        From = d < 0 ? null : DateTime.Today.AddDays(-d);
        To = null;
        PageIndex = 1;

        await SearchAsync();
    }

    [RelayCommand]
    private void ClearFilters()
    {
        Keyword = null;
        Source = null;
        From = null;
        To = null;

        foreach (var f in LevelFilters) f.IsSelected = true;

        StatusMessage = L("Log.FiltersCleared");
    }

    // ---------------------------------------------------------------- 导出 / 清理

    [RelayCommand]
    private async Task ExportAsync()
    {
        try
        {
            var dialog = new SaveFileDialog
            {
                Title = L("Log.ExportDialogTitle"),
                Filter = L("Log.CsvFilter"),
                FileName = $"logs_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
            };

            if (dialog.ShowDialog() != true) return;

            IsBusy = true;
            var result = await _logService.ExportCsvAsync(BuildQuery(), dialog.FileName);

            StatusMessage = result.IsSuccess ? result.Message : L("Log.ExportFailed") + "：" + result.Message;
        }
        catch (Exception ex)
        {
            StatusMessage = L("Log.ExportFailed") + "：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>按保留天数清理超期日志。</summary>
    [RelayCommand]
    private async Task PurgeAsync()
    {
        try
        {
            if (RetentionDays < 1)
            {
                StatusMessage = L("Log.RetentionMustPositive");
                return;
            }

            IsBusy = true;

            var cutoff = DateTime.Now.AddDays(-RetentionDays);
            var removed = await _logService.CleanupAsync(cutoff);

            StatusMessage = string.Format(L("Log.CleanedFormat"), removed, cutoff);
            PageIndex = 1;
            await SearchAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = L("Log.CleanupFailed") + "：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveRetentionAsync()
    {
        try
        {
            await _logService.SetRetentionDaysAsync(RetentionDays);
            StatusMessage = string.Format(L("Log.RetentionSaved"), RetentionDays);
        }
        catch (Exception ex)
        {
            StatusMessage = L("Log.RetentionSaveFailed") + "：" + ex.Message;
        }
    }

    // ---------------------------------------------------------------- 内部

    private LogQuery BuildQuery()
    {
        var selected = LevelFilters.Where(f => f.IsSelected).Select(f => f.Level).ToList();

        return new LogQuery
        {
            Levels = selected.Count == LevelFilters.Count ? null : selected,
            Keyword = string.IsNullOrWhiteSpace(Keyword) ? null : Keyword.Trim(),
            Source = string.IsNullOrWhiteSpace(Source) ? null : Source.Trim(),
            From = From,
            To = To,
            Page = new PagedRequest { PageIndex = PageIndex < 1 ? 1 : PageIndex, PageSize = PageSize },
        };
    }

    private async Task LoadStatisticsAsync()
    {
        try
        {
            var counts = await _logService.CountByLevelAsync(From, To);
            StatisticsText = counts.Count == 0
                ? L("Log.NoData")
                : string.Join(" · ", counts.Select(c => $"{c.Level} {c.Count}"));

            var (total, oldest) = await _logService.GetStatsAsync();
            CapacityText = oldest is null
                ? string.Format(L("Log.TotalFormat"), total)
                : string.Format(L("Log.TotalWithOldest"), total, oldest);
        }
        catch
        {
            StatisticsText = string.Empty;
        }
    }

    private async Task LoadRetentionAsync()
    {
        try
        {
            RetentionDays = await _logService.GetRetentionDaysAsync();
        }
        catch
        {
            RetentionDays = 30;
        }
    }

    /// <summary>取本地化文本。</summary>
    private string L(string key) => _languageService.GetString(key);

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        StatusMessage = L("StatusReady");
        _ = SearchAsync();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _refreshTimer?.Stop();
        _languageService.LanguageChanged -= OnLanguageChanged;
    }
}

/// <summary>级别筛选项（供界面 CheckBox 绑定）。</summary>
public partial class LevelFilterItem : ObservableObject
{
    [ObservableProperty] private string _level = LogLevels.Info;

    [ObservableProperty] private bool _isSelected = true;
}
