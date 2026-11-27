using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Extensions.Logging;

namespace WhTechGP.Presentation.Logging;

/// <summary>
/// 轻量滚动文件日志提供器。
/// <para>
/// 日志原先只写数据库：数据库一断，现场排障就没有任何线索了。
/// 这里补上「按天滚动 + 单文件大小上限 + 异步队列」的本地文件日志作为兜底，
/// 且不引入 Serilog 等额外依赖。
/// </para>
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _logDirectory;
    private readonly long _maxFileSizeBytes;
    private readonly int _maxFiles;
    private readonly BlockingCollection<string> _queue = new(10_000);
    private readonly Task _worker;
    private readonly CancellationTokenSource _cts = new();
    private StreamWriter? _writer;
    private string _currentFile = string.Empty;
    private bool _disposed;

    public FileLoggerProvider(string logDirectory, long maxFileSizeBytes = 10 * 1024 * 1024, int maxFiles = 30)
    {
        _logDirectory = logDirectory;
        _maxFileSizeBytes = maxFileSizeBytes;
        _maxFiles = maxFiles;

        Directory.CreateDirectory(_logDirectory);

        _worker = Task.Run(WriteLoopAsync);
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    internal void Enqueue(string line)
    {
        if (_disposed) return;

        try
        {
            _queue.TryAdd(line);
        }
        catch
        {
            // 队列满或已释放时丢弃，绝不阻塞业务线程
        }
    }

    private async Task WriteLoopAsync()
    {
        foreach (var line in _queue.GetConsumingEnumerable(_cts.Token))
        {
            try
            {
                EnsureWriter();
                _writer?.WriteLine(line);
                _writer?.Flush();
            }
            catch
            {
                // 写文件失败不应抛到业务线程
            }
        }

        await Task.CompletedTask;
    }

    private void EnsureWriter()
    {
        var file = Path.Combine(_logDirectory, $"app-{DateTime.Now:yyyyMMdd}.log");

        var needRotate = !string.Equals(file, _currentFile, StringComparison.Ordinal);
        if (!needRotate && _writer is not null)
        {
            try
            {
                if (new FileInfo(file).Length > _maxFileSizeBytes) needRotate = true;
            }
            catch
            {
                needRotate = true;
            }
        }

        if (needRotate || _writer is null)
        {
            _writer?.Flush();
            _writer?.Dispose();

            if (needRotate) file = Rotate(file);

            _currentFile = file;
            _writer = new StreamWriter(new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8);
            CleanupOldFiles();
        }
    }

    private string Rotate(string baseFile)
    {
        for (var i = 1; i < 100; i++)
        {
            var candidate = Path.Combine(_logDirectory, $"app-{DateTime.Now:yyyyMMdd}.{i}.log");
            if (!File.Exists(candidate) || new FileInfo(candidate).Length < _maxFileSizeBytes) return candidate;
        }

        return baseFile;
    }

    private void CleanupOldFiles()
    {
        try
        {
            var files = new DirectoryInfo(_logDirectory)
                .GetFiles("app-*.log")
                .OrderByDescending(f => f.CreationTimeUtc)
                .Skip(_maxFiles)
                .ToList();

            foreach (var file in files)
            {
                try
                {
                    file.Delete();
                }
                catch
                {
                    // 忽略删除失败
                }
            }
        }
        catch
        {
            // 忽略清理失败
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _queue.CompleteAdding();
        _cts.Cancel();

        try
        {
            _worker.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
            // 忽略
        }

        _writer?.Flush();
        _writer?.Dispose();
        _cts.Dispose();
        _queue.Dispose();
    }

    private sealed class FileLogger : ILogger
    {
        private readonly FileLoggerProvider _provider;
        private readonly string _category;

        public FileLogger(FileLoggerProvider provider, string category)
        {
            _provider = provider;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;

            var message = formatter(state, exception);
            var line = string.Format(
                CultureInfo.InvariantCulture,
                "{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}: {3}{4}",
                DateTime.Now,
                ShortLevel(logLevel),
                ShortCategory(_category),
                message,
                exception is null ? string.Empty : Environment.NewLine + exception);

            _provider.Enqueue(line);
        }

        private static string ShortLevel(LogLevel level) => level switch
        {
            LogLevel.Trace => "TRC",
            LogLevel.Debug => "DBG",
            LogLevel.Information => "INF",
            LogLevel.Warning => "WRN",
            LogLevel.Error => "ERR",
            LogLevel.Critical => "CRT",
            _ => "LOG",
        };

        private static string ShortCategory(string category)
        {
            var index = category.LastIndexOf('.');
            return index >= 0 && index < category.Length - 1 ? category[(index + 1)..] : category;
        }
    }
}
