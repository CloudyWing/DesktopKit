using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 把記錄寫入單一檔案的最小 <see cref="ILoggerProvider" />，檔案超過大小上限時輪替。
/// </summary>
/// <remarks>
/// <para>
/// 每筆記錄起於一行標頭，格式為「UTC 時間、等級、類別[事件識別]、訊息」，以單一空格分隔；訊息內的換行會取代為空格。
/// 有例外時，標頭之後逐行附加例外全文，每一行以 4 個空格開頭，因此不以時間戳開頭的行屬於前一筆記錄。
/// 例外全文含訊息與堆疊，可能包含檔案路徑；本 provider 預設不另行過濾，需要時以 <see cref="FileLoggerOptions.ExceptionFormatter" /> 決定例外寫入的內容。
/// </para>
/// <para>
/// 寫入在呼叫端的執行緒同步進行，磁碟緩慢時會短暫阻塞呼叫端。寫入失敗（I/O 或權限錯誤）時略過該筆記錄，不影響程式。
/// 單一 provider 內以鎖序列化；多個 provider 或處理序寫入同一個檔案時，輪替可能互相干擾，不提供保證。
/// provider 不處理 <see cref="ILogger.BeginScope{TState}(TState)" />，範圍資料不會寫入記錄。
/// </para>
/// <para>
/// provider 以 <see cref="Directory.CreateDirectory(string)" /> 建立父目錄，不套用 <see cref="UserDataDirectoryOptions.RestrictToCurrentUser" />。
/// 需要存取限制時，先呼叫 <see cref="UserDataDirectory.EnsureCreated" />。
/// </para>
/// </remarks>
public sealed class FileLoggerProvider : ILoggerProvider {
    private readonly Lock gate = new();
    private readonly RotatingFileWriter writer;
    private readonly LogLevel minimumLevel;
    private readonly TimeProvider timeProvider;
    private readonly Func<Exception, string?>? exceptionFormatter;
    private volatile bool disposed;

    /// <summary>
    /// 初始化 provider。驗證並複製選項值，不做任何 I/O；檔案與目錄在第一筆記錄寫入時才建立。
    /// </summary>
    /// <param name="options">選項。</param>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />，或 <see cref="FileLoggerOptions.Encoding" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><see cref="FileLoggerOptions.FilePath" /> 為空白或不是完整路徑。</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="FileLoggerOptions.MaxFileBytes" /> 不大於 0，或 <see cref="FileLoggerOptions.RetainedFileCount" /> 為負數。
    /// </exception>
    public FileLoggerProvider(FileLoggerOptions options)
        : this(options, TimeProvider.System) {
    }

    internal FileLoggerProvider(FileLoggerOptions options, TimeProvider timeProvider) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        FileLoggerOptions copy = options.ValidateAndCopy();
        writer = new RotatingFileWriter(copy);
        minimumLevel = copy.MinimumLevel;
        exceptionFormatter = copy.ExceptionFormatter;
        this.timeProvider = timeProvider;
    }

    /// <summary>
    /// 建立指定類別的記錄器。
    /// </summary>
    /// <param name="categoryName">類別名稱。</param>
    /// <returns>寫入同一個檔案的記錄器。</returns>
    public ILogger CreateLogger(string categoryName) {
        return new FileLogger(categoryName, this);
    }

    /// <summary>
    /// 停止寫入。之後的記錄為無動作；provider 不持有開啟中的檔案，不做 I/O。
    /// </summary>
    public void Dispose() {
        lock (gate) {
            disposed = true;
        }
    }

    internal bool IsEnabled(LogLevel logLevel) {
        return !disposed && logLevel != LogLevel.None && logLevel >= minimumLevel;
    }

    internal void Write(LogLevel logLevel, string categoryName, EventId eventId, string message, Exception? exception) {
        // 委派是呼叫端的程式碼，在鎖之外執行，避免拖住其他執行緒的寫入。
        string? exceptionText = exception is null ? null : FormatException(exception);

        lock (gate) {
            if (disposed) {
                return;
            }

            string timestamp = timeProvider.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            StringBuilder record = new();
            record.Append(timestamp)
                .Append(' ')
                .Append(LevelName(logLevel))
                .Append(' ')
                .Append(categoryName)
                .Append('[')
                .Append(eventId.Id.ToString(CultureInfo.InvariantCulture))
                .Append("] ")
                .Append(message.ReplaceLineEndings(" "))
                .Append(Environment.NewLine);

            if (exceptionText is not null) {
                foreach (string line in exceptionText.ReplaceLineEndings("\n").Split('\n')) {
                    record.Append("    ").Append(line).Append(Environment.NewLine);
                }
            }

            writer.Append(record.ToString());
        }
    }

    private string? FormatException(Exception exception) {
        // 回傳 null 代表不寫任何例外行。
        if (exceptionFormatter is null) {
            return exception.ToString();
        }

        try {
            string? text = exceptionFormatter(exception);
            if (text is not null) {
                return text.Length == 0 ? null : text;
            }
        } catch (Exception) {
            // 委派用於遮蔽敏感內容，失敗時不可退回原文，也不可讓記錄呼叫擲出例外。
        }

        Type type = exception.GetType();
        return type.FullName ?? type.Name;
    }

    private static string LevelName(LogLevel logLevel) {
        return logLevel switch {
            LogLevel.Trace => "Trace",
            LogLevel.Debug => "Debug",
            LogLevel.Information => "Information",
            LogLevel.Warning => "Warning",
            LogLevel.Error => "Error",
            LogLevel.Critical => "Critical",
            _ => "None"
        };
    }
}
