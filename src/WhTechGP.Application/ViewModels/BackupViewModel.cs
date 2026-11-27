using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WhTechGP.Application.Services;

namespace WhTechGP.Application.ViewModels;

/// <summary>
/// 数据库备份与恢复页 ViewModel。
/// <para>
/// 恢复是不可逆操作，因此这里强制二次确认，并明确告知「恢复前会自动先备份当前库」，
/// 让操作者知道出了事还有退路。
/// </para>
/// </summary>
public partial class BackupViewModel : ObservableObject, IDisposable
{
    private readonly IBackupService _backupService;
    private readonly ILanguageService _languageService;
    private bool _disposed;

    public ObservableCollection<BackupFileInfo> Backups { get; } = new();

    [ObservableProperty] private bool _autoBackup;
    [ObservableProperty] private string _backupTime = "02:00";
    [ObservableProperty] private int _retentionDays = 30;
    [ObservableProperty] private string _backupDirectory = "";
    [ObservableProperty] private string? _lastBackupDisplay;
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private BackupFileInfo? _selectedBackup;

    /// <summary>进度文本（备份/恢复阶段）。</summary>
    [ObservableProperty] private string _progressText = "";

    [ObservableProperty] private int _progressPercent;

    /// <summary>当前数据库类型说明。</summary>
    [ObservableProperty] private string _providerText = "";

    /// <summary>备份工具是否可用。</summary>
    [ObservableProperty] private bool _toolAvailable = true;

    [ObservableProperty] private string _toolRequirement = "";

    public BackupViewModel(IBackupService backupService, ILanguageService languageService)
    {
        _backupService = backupService;
        _languageService = languageService;

        _languageService.LanguageChanged += OnLanguageChanged;

        ToolAvailable = backupService.IsToolAvailable;
        ToolRequirement = LocalizeToolRequirement();

        RefreshStaticText();
    }

    /// <summary>取本地化文本。</summary>
    private string L(string key) => _languageService.GetString(key);

    /// <summary>
    /// 备份工具提示（含 mysqldump 路径等运行时信息）。
    /// 提供程序只给资源键与占位参数，这里按当前语言拼装。
    /// </summary>
    private string LocalizeToolRequirement()
    {
        var provider = _backupService.Provider;
        var fallback = provider.ToolRequirement ?? string.Empty;
        var key = provider.ToolRequirementKey;

        if (string.IsNullOrWhiteSpace(key)) return fallback;

        var format = _languageService.GetStringOrNull(key!) ?? fallback;
        var args = provider.ToolRequirementArgs;

        try
        {
            return args is null || args.Length == 0 ? format : string.Format(format, args);
        }
        catch (FormatException)
        {
            return format;
        }
    }

    /// <summary>与数据无关的固定文案（语言切换时刷新）。</summary>
    private void RefreshStaticText()
    {
        ProviderText = string.Format(L("Backup.ProviderFormat"), _backupService.Provider.Provider);
        ToolRequirement = LocalizeToolRequirement();
        StatusMessage = L("StatusReady");
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RefreshStaticText();
        StatusMessage = Backups.Count == 0 ? L("Backup.NoFiles") : string.Format(L("Backup.FileCount"), Backups.Count);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _languageService.LanguageChanged -= OnLanguageChanged;
    }

    [RelayCommand]
    private async Task InitializeAsync()
    {
        IsBusy = true;
        try
        {
            var settings = await _backupService.LoadSettingsAsync();

            AutoBackup = settings.AutoBackup;
            BackupTime = settings.BackupTime;
            RetentionDays = settings.RetentionDays;
            BackupDirectory = settings.BackupDirectory ?? "";

            LastBackupDisplay = settings.LastBackupTime is { } t
                ? t.ToString("yyyy-MM-dd HH:mm:ss")
                : L("Backup.Never");

            await RefreshBackupsAsync();
            StatusMessage = Backups.Count == 0 ? L("Backup.NoFiles") : string.Format(L("Backup.FileCount"), Backups.Count);
        }
        catch (Exception ex)
        {
            StatusMessage = L("Backup.LoadFailed") + "：" + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var result = await _backupService.SaveSettingsAsync(
            AutoBackup, BackupTime, RetentionDays,
            string.IsNullOrWhiteSpace(BackupDirectory) ? null : BackupDirectory.Trim());

        StatusMessage = result.Message;
    }

    [RelayCommand]
    private async Task BackupNowAsync()
    {
        if (!_backupService.IsToolAvailable)
        {
            StatusMessage = _backupService.ToolRequirement;
            return;
        }

        IsBusy = true;
        ProgressPercent = 0;
        ProgressText = L("Backup.Preparing");

        var progress = new Progress<BackupProgress>(p =>
        {
            ProgressText = p.Stage;
            ProgressPercent = p.Percent;
        });

        try
        {
            var result = await _backupService.BackupNowAsync(progress);
            StatusMessage = result.Message;

            if (result.IsSuccess)
            {
                var settings = await _backupService.LoadSettingsAsync();
                LastBackupDisplay = settings.LastBackupTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? L("Backup.Never");
                await RefreshBackupsAsync();
            }
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
            ProgressPercent = 0;
        }
    }

    [RelayCommand]
    private async Task RestoreAsync()
    {
        if (SelectedBackup is null)
        {
            StatusMessage = L("Backup.SelectRestoreFile");
            return;
        }

        var confirm = MessageBox.Show(
            string.Format(L("Backup.RestoreConfirmBody"), SelectedBackup.FileName),
            L("Backup.RestoreConfirmTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (confirm != MessageBoxResult.Yes) return;

        IsBusy = true;
        ProgressPercent = 0;

        var progress = new Progress<BackupProgress>(p =>
        {
            ProgressText = p.Stage;
            ProgressPercent = p.Percent;
        });

        try
        {
            var result = await _backupService.RestoreAsync(SelectedBackup.FilePath, progress);
            StatusMessage = result.Message;
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
            ProgressPercent = 0;
        }
    }

    [RelayCommand]
    private async Task DeleteBackupAsync()
    {
        if (SelectedBackup is null)
        {
            StatusMessage = L("Backup.SelectFile");
            return;
        }

        var confirm = MessageBox.Show(
            string.Format(L("Backup.DeleteConfirmBody"), SelectedBackup.FileName),
            L("Backup.DeleteConfirmTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);

        if (confirm != MessageBoxResult.Yes) return;

        var result = await _backupService.DeleteBackupAsync(SelectedBackup.FilePath);
        StatusMessage = result.Message;

        if (result.IsSuccess) await RefreshBackupsAsync();
    }

    [RelayCommand]
    private async Task RefreshBackupsAsync()
    {
        var list = await _backupService.ListBackupsAsync();

        Backups.Clear();
        foreach (var f in list) Backups.Add(f);
    }

    /// <summary>在资源管理器中打开备份目录。</summary>
    [RelayCommand]
    private void OpenBackupFolder()
    {
        try
        {
            var dir = Backups.FirstOrDefault() is { } first
                ? Path.GetDirectoryName(first.FilePath)
                : null;

            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                StatusMessage = L("Backup.FolderNotExist");
                return;
            }

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = dir,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            StatusMessage = L("Backup.OpenFolderFailed") + "：" + ex.Message;
        }
    }
}
