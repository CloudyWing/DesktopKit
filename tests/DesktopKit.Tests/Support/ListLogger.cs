using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Tests.Support;

/// <summary>
/// 把收到的記錄保存在清單中的測試用記錄器，供測試驗證記錄等級、次數與例外。
/// </summary>
/// <typeparam name="T">記錄器的類別。</typeparam>
public sealed class ListLogger<T> : ILogger<T> {
    private readonly object syncRoot = new();
    private readonly List<LogEntry> entries = [];

    /// <summary>
    /// 取得目前已收到的記錄快照。
    /// </summary>
    public IReadOnlyList<LogEntry> Entries {
        get {
            lock (syncRoot) {
                return [.. entries];
            }
        }
    }

    /// <summary>
    /// 取得指定等級的記錄。
    /// </summary>
    /// <param name="level">記錄等級。</param>
    /// <returns>符合等級的記錄。</returns>
    public IReadOnlyList<LogEntry> Of(LogLevel level) {
        return [.. Entries.Where(entry => entry.Level == level)];
    }

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull {
        return null;
    }

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) {
        return true;
    }

    /// <inheritdoc />
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    ) {
        LogEntry entry = new(logLevel, eventId, exception, formatter(state, exception));
        lock (syncRoot) {
            entries.Add(entry);
        }
    }

    /// <summary>
    /// 一筆收到的記錄。
    /// </summary>
    /// <param name="Level">記錄等級。</param>
    /// <param name="EventId">事件識別。</param>
    /// <param name="Exception">附帶的例外。</param>
    /// <param name="Message">格式化後的訊息。</param>
    public sealed record LogEntry(LogLevel Level, EventId EventId, Exception? Exception, string Message);
}
