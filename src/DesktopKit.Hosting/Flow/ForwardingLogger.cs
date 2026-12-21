using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 轉送到目前目標記錄器的記錄器。服務容器建立之前就必須交給下游的記錄器參數（例如啟動失敗守衛）使用它，
/// 容器建立之後把 <see cref="Target" /> 換成容器的記錄器，下游不需要重新取得參考。
/// </summary>
/// <remarks>
/// 目標尚未設定時不記錄。<see cref="Target" /> 的讀寫以 <see langword="volatile" /> 欄位保證可見性，不需要鎖。
/// </remarks>
internal sealed class ForwardingLogger : ILogger {
    private volatile ILogger target = NullLogger.Instance;

    /// <summary>
    /// 取得或設定轉送的目標記錄器。
    /// </summary>
    internal ILogger Target {
        get => target;
        set => target = value ?? throw new ArgumentNullException(nameof(value));
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull {
        return target.BeginScope(state);
    }

    public bool IsEnabled(LogLevel logLevel) {
        return target.IsEnabled(logLevel);
    }

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    ) {
        target.Log(logLevel, eventId, state, exception, formatter);
    }
}
