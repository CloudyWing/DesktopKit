using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 視窗關閉流程的選項。
/// </summary>
public sealed class WindowCloseOptions {
    /// <summary>
    /// 取得或設定按下關閉鈕時的固定行為，預設為 <see cref="CloseBehavior.Exit" />。設定 <see cref="BehaviorProvider" /> 時不使用。
    /// </summary>
    public CloseBehavior Behavior { get; set; } = CloseBehavior.Exit;

    /// <summary>
    /// 取得或設定於執行期決定行為的委派，每次關閉都會呼叫，非 <see langword="null" /> 時取代 <see cref="Behavior" />。
    /// 委派擲出例外或回傳未定義的值時視為 <see cref="CloseBehavior.Exit" />，避免使用者關不掉視窗。
    /// </summary>
    public Func<CloseBehavior>? BehaviorProvider { get; set; }

    /// <summary>
    /// 取得或設定真正結束前要執行的非同步關閉作業，例如停止接受新作業、等待進行中的作業與停止背景服務。
    /// 作業應配合傳入的 <see cref="CancellationToken" />，逾時時會取消。
    /// </summary>
    /// <remarks>
    /// 一般關閉時，作業不配合取消，逾時後視窗仍會還原，但該次作業可能仍在背景執行。使用者再次關閉視窗時會再呼叫一次，
    /// 兩次作業可能同時進行，因此作業必須可重入，或自行以旗標略過重複進入。逾時之後才發生的失敗不會顯示提示。
    /// 登出或關機時的逾時見 <see cref="SessionEndingShutdownTimeout" />。
    /// </remarks>
    public Func<CancellationToken, Task>? ShutdownAsync { get; set; }

    /// <summary>
    /// 取得或設定忙碌狀態協調器。非 <see langword="null" /> 時，關閉前先停止接受新作業並等待進行中的作業結束，之後才執行
    /// <see cref="ShutdownAsync" />（若有設定）。
    /// </summary>
    /// <remarks>
    /// 停止接受、等待與 <see cref="ShutdownAsync" /> 整段共用同一個 <see cref="ShutdownTimeout" />，登出或關機時改用
    /// <see cref="SessionEndingShutdownTimeout" />，逾時或失敗只記錄。
    /// 一般關閉逾時或失敗時先恢復接受新作業，再還原視窗並顯示提示，使用者可以再試一次；成功時不恢復，因為程式即將結束。
    /// <see cref="ShutdownAsync" /> 內不可再登記新作業，因為已停止接受；獨佔租約（例如更新套用中）不會被等待。
    /// 關閉失敗後，已被取消的作業租約不會還原，由 App 決定是否重新啟動作業。
    /// </remarks>
    public IBusyCoordinator? BusyCoordinator { get; set; }

    /// <summary>
    /// 取得或設定停止接受新作業時，是否同時取消進行中作業租約的權杖，預設為 <see langword="true" />。
    /// 為 <see langword="false" /> 時只等待作業自然結束。只在設定 <see cref="BusyCoordinator" /> 時使用。
    /// </summary>
    public bool CancelActiveOperationsOnClose { get; set; } = true;

    /// <summary>
    /// 取得或設定一般關閉時，關閉作業的時間上限，預設為 30 秒。必須大於零。
    /// </summary>
    public TimeSpan ShutdownTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// 取得或設定 Windows 登出或關機時，等待關閉作業的時間上限。
    /// </summary>
    /// <value>
    /// 預設為 <see langword="null" />，不處理 <c>Application.SessionEnding</c>，登出或關機時不等待關閉作業。
    /// 有值時必須大於零；<see cref="WindowCloseController" /> 依建構當下是否有值決定是否訂閱事件。
    /// </value>
    /// <remarks>
    /// Windows 要求 App 在約 5 秒內回應工作階段結束，超過時顯示阻擋關機的畫面，沒有可見視窗的程式會直接被終止，
    /// 建議設在 5 秒以內。逾時或失敗只記錄，不還原視窗、不顯示提示，也不恢復接受新作業，
    /// 工作階段照常結束。超過約 49.7 天時以該上限計。這段等待不含視窗關閉之後的 <c>Application.OnExit</c>，重要資料仍應隨時儲存。
    /// </remarks>
    public TimeSpan? SessionEndingShutdownTimeout { get; set; }

    /// <summary>
    /// 取得或設定關閉作業逾時時，顯示給使用者的提示文字。
    /// </summary>
    public string? ShutdownTimedOutMessage { get; set; }

    /// <summary>
    /// 取得或設定關閉作業失敗時，顯示給使用者的提示文字。
    /// </summary>
    public string? ShutdownFailedMessage { get; set; }

    /// <summary>
    /// 取得或設定行為為縮到系統匣但無法顯示圖示時，顯示給使用者的提示文字。
    /// </summary>
    public string? TrayUnavailableMessage { get; set; }

    /// <summary>
    /// 取得或設定提示框的標題，逾時、失敗與系統匣圖示無法顯示三種提示共用。
    /// </summary>
    /// <value>
    /// 預設為 <see langword="null" />，提示框沒有標題。不可為空白，不要標題時設為 <see langword="null" />。使用 <c>DesktopApp</c> 時，入口預先帶入 App 的顯示名稱。
    /// </value>
    public string? NoticeTitle { get; set; }

    private static void ValidateOptional(string? value, string name) {
        if (value is not null) {
            ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        }
    }

    internal void Validate() {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ShutdownTimeout, TimeSpan.Zero);
        if (SessionEndingShutdownTimeout is { } sessionEndingTimeout) {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
                sessionEndingTimeout,
                TimeSpan.Zero,
                nameof(SessionEndingShutdownTimeout)
            );
        }

        ValidateOptional(ShutdownTimedOutMessage, nameof(ShutdownTimedOutMessage));
        ValidateOptional(ShutdownFailedMessage, nameof(ShutdownFailedMessage));
        ValidateOptional(TrayUnavailableMessage, nameof(TrayUnavailableMessage));
        ValidateOptional(NoticeTitle, nameof(NoticeTitle));
    }
}
