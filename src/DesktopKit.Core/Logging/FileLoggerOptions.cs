using System.Text;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// <see cref="FileLoggerProvider" /> 的設定。選項值在建立 provider 時複製並驗證，之後再修改此物件不影響已建立的 provider。
/// </summary>
public sealed class FileLoggerOptions {
    /// <summary>
    /// 取得或設定記錄檔的完整路徑。父目錄在寫入第一筆記錄時才建立。
    /// </summary>
    public required string FilePath { get; set; }

    /// <summary>
    /// 取得或設定單一記錄檔的大小上限（位元組），必須大於 0。預設為 1 MB。
    /// </summary>
    /// <remarks>
    /// 寫入下一筆記錄後會超過上限時，先輪替再寫入；剛好等於上限不輪替。單筆記錄大於上限時照常寫入空檔，下一筆才輪替。
    /// </remarks>
    public long MaxFileBytes { get; set; } = 1024 * 1024;

    /// <summary>
    /// 取得或設定輪替時保留的舊檔份數，必須至少為 0。預設為 1。
    /// </summary>
    /// <remarks>
    /// 舊檔命名為「檔名.1」至「檔名.N」，數字越小越新。0 代表輪替時直接刪除原檔，不保留舊檔。
    /// </remarks>
    public int RetainedFileCount { get; set; } = 1;

    /// <summary>
    /// 取得或設定寫入記錄檔使用的編碼，不可為 <see langword="null" />。預設為不含位元組順序標記的 UTF-8。
    /// </summary>
    public Encoding Encoding { get; set; } = new UTF8Encoding(false);

    /// <summary>
    /// 取得或設定 provider 自帶的最低記錄等級，低於此等級的記錄不寫入。預設為 <see cref="LogLevel.Trace" />。
    /// </summary>
    /// <remarks>
    /// 設為 <see cref="LogLevel.None" /> 代表全部不寫入。這個等級獨立於記錄器工廠自身的篩選規則。
    /// </remarks>
    public LogLevel MinimumLevel { get; set; } = LogLevel.Trace;

    /// <summary>
    /// 取得或設定把例外轉為記錄文字的委派。
    /// </summary>
    /// <value>預設為 <see langword="null" />，寫入 <see cref="Exception.ToString" /> 的全文。</value>
    /// <remarks>
    /// <para>
    /// 回傳值取代例外全文，同樣逐行縮排寫入；回傳空字串時不寫任何例外行。
    /// 委派擲出例外或回傳 <see langword="null" /> 時只寫例外型別全名，不寫原文，也不向呼叫端擲出。
    /// </para>
    /// <para>
    /// 只處理例外，不處理記錄訊息本身。委派可能由多個執行緒同時呼叫。
    /// </para>
    /// </remarks>
    public Func<Exception, string?>? ExceptionFormatter { get; set; }

    internal FileLoggerOptions ValidateAndCopy() {
        ArgumentException.ThrowIfNullOrWhiteSpace(FilePath);
        if (!Path.IsPathFullyQualified(FilePath)) {
            throw new ArgumentException("記錄檔路徑必須是完整路徑。", nameof(FilePath));
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(MaxFileBytes, 0, nameof(MaxFileBytes));
        ArgumentOutOfRangeException.ThrowIfNegative(RetainedFileCount, nameof(RetainedFileCount));
        ArgumentNullException.ThrowIfNull(Encoding, nameof(Encoding));

        return new FileLoggerOptions {
            FilePath = FilePath,
            MaxFileBytes = MaxFileBytes,
            RetainedFileCount = RetainedFileCount,
            Encoding = Encoding,
            MinimumLevel = MinimumLevel,
            ExceptionFormatter = ExceptionFormatter
        };
    }
}
