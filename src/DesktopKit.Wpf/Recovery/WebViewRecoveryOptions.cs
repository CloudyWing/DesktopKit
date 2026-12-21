using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// WebView 重建的選項。
/// </summary>
public sealed class WebViewRecoveryOptions {
    /// <summary>
    /// 取得或設定會排程重建的觸發來源，預設為 <see cref="RecoveryTriggers.Default" />。
    /// </summary>
    public RecoveryTriggers Triggers { get; set; } = RecoveryTriggers.Default;

    /// <summary>
    /// 取得或設定防抖時間，預設為 3 秒。每次觸發都會重新計時，連續觸發合併為一次重建。必須大於零，且不得超過約 49.7 天。
    /// </summary>
    public TimeSpan DebounceDelay { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// 取得或設定 <see cref="IsBusy" /> 回傳 <see langword="true" /> 時再次檢查的間隔，預設為 3 秒。必須大於零，且不得超過約 49.7 天。
    /// </summary>
    public TimeSpan BusyRecheckDelay { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// 取得或設定忙碌狀態協調器。非 <see langword="null" /> 時，協調器忙碌（有進行中的作業或獨佔保留）就延後重建。
    /// </summary>
    /// <remarks>
    /// 與 <see cref="IsBusy" /> 以 OR 併用，任一為忙碌就延後。每次判斷時讀取，因此可以在宿主建立之後才設定。
    /// 協調器變為閒置後，重建最多再延遲一個 <see cref="BusyRecheckDelay" />，因為重建以輪詢重新檢查，不訂閱事件。
    /// </remarks>
    public IBusyCoordinator? BusyCoordinator { get; set; }

    /// <summary>
    /// 取得或設定判斷 App 目前是否忙碌的委派。回傳 <see langword="true" /> 時延後重建；為 <see langword="null" /> 時視為永不忙碌。
    /// 適合表達 <see cref="BusyCoordinator" /> 以外的條件，兩者以 OR 併用。
    /// </summary>
    public Func<bool>? IsBusy { get; set; }

    /// <summary>
    /// 取得或設定等待舊控制項釋放的時間上限，預設為 5 秒。逾時後強制釋放。必須大於零，且不得超過約 49.7 天。
    /// </summary>
    public TimeSpan ReleaseTimeout { get; set; } = TimeSpan.FromSeconds(5);
}
