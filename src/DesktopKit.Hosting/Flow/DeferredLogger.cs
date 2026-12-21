using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 服務容器建立之前就會被使用的記錄器：容器建立之前的記錄先暫存，<see cref="Connect" /> 之後補送並轉送後續記錄。
/// </summary>
/// <remarks>
/// 暫存的記錄在建立時就格式化成字串，補送時不再保留結構化屬性。暫存筆數有上限，超過時丟棄較新的記錄。
/// 永遠沒有呼叫 <see cref="Connect" />（例如容器建立失敗）時，暫存的記錄不會輸出。
/// </remarks>
/// <typeparam name="T">使用這個記錄器的型別。</typeparam>
internal sealed class DeferredLogger<T> : ILogger<T> {
    internal const int MaxPendingEntries = 32;

    private readonly object syncRoot = new();
    private readonly List<PendingEntry> pending = [];
    private ILogger? target;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel) {
        ILogger? current = Volatile.Read(ref target);
        return current?.IsEnabled(logLevel) ?? logLevel != LogLevel.None;
    }

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    ) {
        ILogger? current;
        lock (syncRoot) {
            current = target;
            if (current is null) {
                if (pending.Count < MaxPendingEntries) {
                    pending.Add(new PendingEntry(logLevel, eventId, exception, formatter(state, exception)));
                }

                return;
            }
        }

        current.Log(logLevel, eventId, state, exception, formatter);
    }

    /// <summary>
    /// 連接目標記錄器，補送暫存的記錄，之後的記錄直接轉送。
    /// </summary>
    /// <param name="logger">目標記錄器。</param>
    /// <exception cref="ArgumentNullException"><paramref name="logger" /> 為 <see langword="null" />。</exception>
    internal void Connect(ILogger logger) {
        ArgumentNullException.ThrowIfNull(logger);

        PendingEntry[] replay;
        lock (syncRoot) {
            replay = [.. pending];
            pending.Clear();
            target = logger;
        }

        foreach (PendingEntry entry in replay) {
            logger.Log(entry.Level, entry.EventId, entry.Message, entry.Exception, static (message, _) => message);
        }
    }

    private sealed record PendingEntry(LogLevel Level, EventId EventId, Exception? Exception, string Message);
}
