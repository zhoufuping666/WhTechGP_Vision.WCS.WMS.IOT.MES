using WhTechGP.Domain.Common;

namespace WhTechGP.Domain.Entities;

/// <summary>
/// 数据库备份设置（单行配置，Id 固定为 1）。
/// </summary>
[Table("backup_settings")]
public class BackupSetting
{
    [Key]
    [IgnoreInsert]
    public long Id { get; set; }

    /// <summary>是否开启自动备份。</summary>
    public bool AutoBackup { get; set; }

    /// <summary>自动备份时间，格式 HH:mm（24 小时制）。</summary>
    public string BackupTime { get; set; } = "02:00";

    /// <summary>备份保留天数（超期备份文件自动清理）。</summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>备份文件保存目录（为空则使用程序 Backups 子目录）。</summary>
    public string? BackupDirectory { get; set; }

    /// <summary>最近一次备份时间。</summary>
    public DateTime? LastBackupTime { get; set; }

    /// <summary>最近一次备份文件完整路径。</summary>
    public string? LastBackupFile { get; set; }
}
