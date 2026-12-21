namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 讀寫系統剪貼簿文字的服務介面。本套件只定義介面，實作與註冊由 App 或其他套件提供。
/// </summary>
/// <remarks>
/// 所有方法可由任何執行緒呼叫，實作負責切到 UI 執行緒。剪貼簿被其他程式占用等失敗情形不擲例外，以回傳值表示。
/// <c>cancellationToken</c> 在嘗試之前或重試等待期間取消時擲出 <see cref="OperationCanceledException" />，
/// 取消不以回傳值表示。
/// </remarks>
public interface IClipboardService {
    /// <summary>
    /// 把文字放進剪貼簿。
    /// </summary>
    /// <param name="text">要放進剪貼簿的文字。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>若成功則為 <see langword="true" />；剪貼簿被其他程式占用等失敗時為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text" /> 為 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">權杖在嘗試之前或重試等待期間已取消。</exception>
    Task<bool> TrySetTextAsync(string text, CancellationToken cancellationToken = default);

    /// <summary>
    /// 讀取剪貼簿的文字。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>剪貼簿的文字；沒有文字內容或無法讀取時為 <see langword="null" />。</returns>
    /// <exception cref="OperationCanceledException">權杖在嘗試之前或重試等待期間已取消。</exception>
    Task<string?> TryGetTextAsync(CancellationToken cancellationToken = default);
}
