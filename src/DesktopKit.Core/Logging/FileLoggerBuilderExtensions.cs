using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 註冊 <see cref="FileLoggerProvider" /> 的擴充方法。
/// </summary>
public static class FileLoggerBuilderExtensions {
    /// <summary>
    /// 加入把記錄寫入指定檔案並依大小輪替的記錄 provider。
    /// </summary>
    /// <remarks>
    /// 選項在呼叫當下建立並驗證，註冊與建構不做 I/O，檔案與目錄在第一筆記錄寫入時才建立。
    /// 重複呼叫只會註冊一個 provider，後呼叫的 <paramref name="configure" /> 不生效。
    /// </remarks>
    /// <param name="builder">記錄建構器。</param>
    /// <param name="filePath">記錄檔的完整路徑。</param>
    /// <param name="configure">調整其他選項的委派。</param>
    /// <returns>記錄建構器。</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="builder" /> 為 <see langword="null" />，或 <see cref="FileLoggerOptions.Encoding" /> 被設為 <see langword="null" />。
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="filePath" /> 為空白或不是完整路徑。</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="FileLoggerOptions.MaxFileBytes" /> 不大於 0，或 <see cref="FileLoggerOptions.RetainedFileCount" /> 為負數。
    /// </exception>
    public static ILoggingBuilder AddDesktopKitFileLogger(
        this ILoggingBuilder builder,
        string filePath,
        Action<FileLoggerOptions>? configure = null
    ) {
        ArgumentNullException.ThrowIfNull(builder);

        FileLoggerOptions options = new() { FilePath = filePath };
        configure?.Invoke(options);
        FileLoggerOptions validated = options.ValidateAndCopy();

        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<ILoggerProvider, FileLoggerProvider>(_ => new FileLoggerProvider(validated))
        );

        return builder;
    }
}
