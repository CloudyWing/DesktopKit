namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 檔案讀取結果，只含位元組內容，序列化由呼叫端處理。
/// </summary>
public sealed record FileReadResult {
    /// <summary>
    /// 取得一個值，用以指出檔案是否存在。
    /// </summary>
    /// <value>若檔案存在則為 <see langword="true" />；否則為 <see langword="false" />。</value>
    public required bool Exists { get; init; }

    /// <summary>
    /// 取得檔案內容。
    /// </summary>
    /// <value>檔案不存在時為空陣列。</value>
    public required byte[] Content { get; init; }

    /// <summary>
    /// 取得檔案內容的 SHA-256 雜湊（大寫十六進位）。
    /// </summary>
    /// <value>檔案不存在時為 <see langword="null" />。</value>
    public string? Sha256 { get; init; }

    /// <summary>
    /// 以呼叫端提供的反序列化函式解析內容，並區分檔案不存在與檔案損毀。
    /// </summary>
    /// <typeparam name="T">解析後的設定型別。</typeparam>
    /// <param name="deserialize">把位元組轉成設定的函式；內容無效時擲出例外。</param>
    /// <returns>
    /// 檔案不存在時為 <see cref="ConfigReadStatus.NotFound" />；
    /// 解析成功時為 <see cref="ConfigReadStatus.Loaded" />；
    /// <paramref name="deserialize" /> 擲出例外時為 <see cref="ConfigReadStatus.Corrupt" />，不改名、不刪除、不重建檔案。
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="deserialize" /> 為 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="deserialize" /> 擲出 <see cref="OperationCanceledException" />。取消不代表檔案損毀，
    /// 因此會原樣重新擲出，不會回報為 <see cref="ConfigReadStatus.Corrupt" />。
    /// </exception>
    public ConfigReadResult<T> Parse<T>(Func<byte[], T> deserialize) {
        ArgumentNullException.ThrowIfNull(deserialize);

        if (!Exists) {
            return new ConfigReadResult<T> { Status = ConfigReadStatus.NotFound };
        }

        try {
            T value = deserialize(Content);
            return new ConfigReadResult<T> {
                Status = ConfigReadStatus.Loaded,
                Value = value,
                Sha256 = Sha256
            };
        } catch (OperationCanceledException) {
            throw;
        } catch (Exception exception) {
            return new ConfigReadResult<T> {
                Status = ConfigReadStatus.Corrupt,
                Sha256 = Sha256,
                Error = exception
            };
        }
    }
}
