using System.Globalization;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 在執行期切換並保存 UI 語言。
/// </summary>
public interface IUICultureService {
    /// <summary>
    /// 在語言成功切換之後觸發。事件可能在任何執行緒觸發，更新畫面的訂閱者須自行切回 UI 執行緒。
    /// </summary>
    event EventHandler? CultureChanged;

    /// <summary>
    /// 取得使用者選擇的語言；為 <see langword="null" /> 時代表跟隨系統，或使用者尚未做過選擇。
    /// </summary>
    CultureInfo? SelectedCulture { get; }

    /// <summary>
    /// 取得目前實際使用的語言。
    /// </summary>
    CultureInfo EffectiveCulture { get; }

    /// <summary>
    /// 取得作業系統的顯示語言，即使用者選擇跟隨系統時使用的語言。
    /// </summary>
    /// <remarks>
    /// <see cref="SelectedCulture" /> 為 <see langword="null" /> 且 <see cref="EffectiveCulture" /> 與本屬性不同時，
    /// 代表使用者從未做過選擇，目前使用的是 App 指定的預設語言，並非跟隨系統。
    /// 語言選擇介面可據此以實際生效的語言作為選取項。
    /// </remarks>
    CultureInfo SystemCulture { get; }

    /// <summary>
    /// 保存並套用語言。
    /// </summary>
    /// <param name="culture">要使用的語言；<see langword="null" /> 代表跟隨系統，即使用作業系統的顯示語言。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>切換結果。</returns>
    /// <exception cref="ArgumentException"><paramref name="culture" /> 是沒有名稱的語言，例如 <see cref="CultureInfo.InvariantCulture" />；以失敗的工作傳遞。</exception>
    Task<UICultureChangeResult> SetCultureAsync(CultureInfo? culture, CancellationToken cancellationToken = default);
}
