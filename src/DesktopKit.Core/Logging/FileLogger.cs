using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Core;

internal sealed class FileLogger : ILogger {
    private readonly string categoryName;
    private readonly FileLoggerProvider provider;

    public FileLogger(string categoryName, FileLoggerProvider provider) {
        this.categoryName = categoryName;
        this.provider = provider;
    }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel) {
        return provider.IsEnabled(logLevel);
    }

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    ) {
        if (!IsEnabled(logLevel)) {
            return;
        }

        ArgumentNullException.ThrowIfNull(formatter);
        // formatter 可能回傳 null（違反簽章但實務上會發生），以空字串寫入而不是讓寫入擲出例外。
        provider.Write(logLevel, categoryName, eventId, formatter(state, exception) ?? "", exception);
    }
}
