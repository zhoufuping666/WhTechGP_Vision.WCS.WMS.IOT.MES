using Dapper;
using WhTechGP.Domain.Entities;
using WhTechGP.Infrastructure.Data;

namespace WhTechGP.Infrastructure.Repositories;

/// <summary>
/// 备份设置仓储：单行配置表的读写。
/// </summary>
public interface IBackupRepository : IRepository<BackupSetting>
{
    /// <summary>获取备份设置（Id=1），不存在返回 null。</summary>
    Task<BackupSetting?> GetSettingsAsync();

    /// <summary>写入备份设置（存在则更新，否则插入）。</summary>
    Task UpsertSettingsAsync(BackupSetting settings);
}

public class BackupRepository : Repository<BackupSetting>, IBackupRepository
{
    public BackupRepository(IUnitOfWork uow) : base(uow)
    {
    }

    public async Task<BackupSetting?> GetSettingsAsync()
    {
        return await _uow.Connection.QueryFirstOrDefaultAsync<BackupSetting>(
            $"SELECT * FROM backup_settings WHERE Id = 1 {_uow.Dialect.Limit(1)}",
            transaction: _uow.Transaction);
    }

    public async Task UpsertSettingsAsync(BackupSetting settings)
    {
        settings.Id = 1;
        var exists = await _uow.Connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM backup_settings WHERE Id = 1",
            transaction: _uow.Transaction);

        if (exists == 0)
        {
            await _uow.Connection.ExecuteAsync(
                @"INSERT INTO backup_settings
                  (Id, AutoBackup, BackupTime, RetentionDays, BackupDirectory, LastBackupTime, LastBackupFile)
                  VALUES (1, @AutoBackup, @BackupTime, @RetentionDays, @BackupDirectory, @LastBackupTime, @LastBackupFile)",
                settings, _uow.Transaction);
        }
        else
        {
            await _uow.Connection.ExecuteAsync(
                @"UPDATE backup_settings SET
                    AutoBackup = @AutoBackup,
                    BackupTime = @BackupTime,
                    RetentionDays = @RetentionDays,
                    BackupDirectory = @BackupDirectory,
                    LastBackupTime = @LastBackupTime,
                    LastBackupFile = @LastBackupFile
                  WHERE Id = 1",
                settings, _uow.Transaction);
        }
    }
}
