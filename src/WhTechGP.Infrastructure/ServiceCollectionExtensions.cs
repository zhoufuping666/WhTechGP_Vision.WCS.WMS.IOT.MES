using System.Data.Common;
using WhTechGP.Core.Identity;
using WhTechGP.Infrastructure.Communication;
using WhTechGP.Infrastructure.Data;
using WhTechGP.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace WhTechGP.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// 注册基础设施层服务：SQL 方言、连接工厂、工作单元、仓储、设备通信。
    /// </summary>
    /// <param name="services">服务容器。</param>
    /// <param name="configuration">
    /// 配置。读取 <c>ConnectionStrings:Default</c> 与可选的 <c>Database:Provider</c>
    /// （MySql / SqlServer / Sqlite，缺省时按连接串特征推断）。
    /// </param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("未在配置中找到连接字符串 Default。");

        var providerName = configuration["Database:Provider"];
        var dialect = string.IsNullOrWhiteSpace(providerName)
            ? SqlDialectFactory.Create(SqlDialectFactory.Infer(connectionString))
            : SqlDialectFactory.Create(providerName);

        // SQLite 是文件库：Data Source 的相对路径会按「进程当前工作目录」解析，
        // 从不同目录启动就会在不同位置建库（项目根目录曾残留一个 0 字节空库）。
        // 统一锁定到 exe 同级目录 AppContext.BaseDirectory，初始化/仓储/备份都走同一份。
        if (dialect.Provider == DatabaseProvider.Sqlite)
            connectionString = NormalizeSqliteDataSource(connectionString);

        services.AddSingleton<ISqlDialect>(dialect);
        services.AddSingleton<IConnectionFactory>(new DbConnectionFactory(connectionString, dialect));

        // 工作单元按作用域注册（每次业务操作一个实例）
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // 仓储（泛型仓储供插件直接注入使用）
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IMenuRepository, MenuRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<ILogRepository, LogRepository>();
        services.AddScoped<IBackupRepository, BackupRepository>();
        services.AddScoped<IPlatformRepository, PlatformRepository>();

        // 设备通信：通道工厂（插件/业务按需创建 TCP / 串口通道）
        services.AddSingleton<IChannelFactory, ChannelFactory>();

        // 默认用户上下文（登录后会由应用层覆盖为真实会话上下文）
        services.AddSingleton<ICurrentUserContext>(SystemUserContext.Instance);

        return services;
    }

    /// <summary>
    /// 把 SQLite 连接串里的相对 Data Source 解析为 exe 同级目录的绝对路径。
    /// <para>
    /// 相对路径交给 SQLite 时按当前工作目录解析，导致从快捷方式/计划任务/项目根目录
    /// 启动时在错误位置建库。这里统一锚定到 <see cref="AppContext.BaseDirectory"/>。
    /// 已是绝对路径、内存库（:memory:）、URI 形式（file:）原样返回。
    /// </para>
    /// </summary>
    internal static string NormalizeSqliteDataSource(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return connectionString;

        try
        {
            var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
            if (!builder.TryGetValue("Data Source", out var value) || value is null)
                return connectionString;

            var dataSource = value.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(dataSource)
                || Path.IsPathRooted(dataSource)
                || dataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
                return connectionString;

            var fullPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, dataSource));
            builder["Data Source"] = fullPath;
            return builder.ConnectionString;
        }
        catch
        {
            // 连接串格式异常时原样返回，交由下游连接时自然报错，不在启动阶段吞掉路径问题
            return connectionString;
        }
    }
}
