namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 單一執行個體的選項。
/// </summary>
public sealed class SingleInstanceOptions {
    /// <summary>
    /// 取得或設定 App 識別名稱，必須設定，只能包含英數字、點、連字號與底線。
    /// </summary>
    public string AppId { get; set; } = "";

    /// <summary>
    /// 取得或設定顯示給使用者的 App 名稱，用於逾時提示。空白時使用 <see cref="AppId" />。
    /// </summary>
    public string DisplayName { get; set; } = "";

    /// <summary>
    /// 取得或設定 Mutex 名稱的格式，<see langword="null" /> 時使用預設格式。
    /// </summary>
    /// <remarks>
    /// 可用佔位符為 <c>{AppId}</c>、<c>{Sid}</c> 與 <c>{SessionId}</c>，區分大小寫，使用其他大括號內容會擲出 <see cref="ArgumentException" />。
    /// 預設格式為 <c>Local\CloudyWing.DesktopKit.{AppId}-{Sid}</c>。
    /// 展開後的名稱含反斜線時，只能以 <c>Local\</c> 或 <c>Global\</c> 開頭，前綴之後不可再有反斜線，長度不可超過 259 個字元。
    /// 格式不含 <c>{Sid}</c> 時，名稱在整台機器共用，其他使用者的第二個執行個體無法通知既有執行個體，會顯示逾時。
    /// <see cref="AppId" /> 仍必須設定，因為通知命令字串含 <see cref="AppId" />，命令字串不開放覆寫。
    /// </remarks>
    public string? MutexNameFormat { get; set; }

    /// <summary>
    /// 取得或設定通知用 Named Pipe 名稱的格式，<see langword="null" /> 時使用預設格式。
    /// </summary>
    /// <remarks>
    /// 可用佔位符與規則同 <see cref="MutexNameFormat" />。預設格式為
    /// <c>CloudyWing.DesktopKit.{AppId}-{Sid}-{SessionId}</c>。展開後的名稱不可含反斜線或斜線、不可為 <c>anonymous</c>，
    /// 加上 Windows 前綴 <c>\\.\pipe\</c> 後的完整路徑不可超過 256 個字元，因此名稱最多 247 個字元。格式不含 <c>{SessionId}</c> 時，同一使用者在兩個工作階段的 Pipe 可能互相衝突。
    /// </remarks>
    public string? PipeNameFormat { get; set; }

    /// <summary>
    /// 取得或設定第二個執行個體要交給主要執行個體的命令列參數，預設為 <see langword="null" />，通常設為 <c>e.Args</c>。
    /// </summary>
    /// <remarks>
    /// 內容不含執行檔路徑，也不傳遞工作目錄，因此相對路徑會在主要執行個體以其工作目錄解析，
    /// 建議傳遞前先轉成絕對路徑。參數最多保留 32 個、UTF-8 位元組總和最多 8192 個，超過時只在參數邊界截斷，
    /// 不會切斷單一參數，截斷時寫入記錄，主要執行個體以 <see cref="ActivationRequestedEventArgs.IsTruncated" /> 得知。
    /// 使用 <c>DesktopApp</c> 時第二個執行個體的記錄不會輸出，截斷由主要執行個體記錄，只含保留的參數個數，
    /// 原始個數只有第二個執行個體知道。
    /// 參數會經由本機通知管道送出，同一使用者的其他處理序也可以送出任意參數，主要執行個體使用前必須驗證。
    /// 清單含 <see langword="null" /> 元素時，<see cref="SingleInstanceCoordinator.Create" /> 擲出 <see cref="ArgumentException" />。
    /// </remarks>
    public IReadOnlyList<string>? ActivationArguments { get; set; }

    /// <summary>
    /// 取得或設定協商的總時間上限，預設為 5 秒。必須大於零，且不得超過約 49.7 天。
    /// </summary>
    public TimeSpan NegotiationTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// 取得或設定單次通知既有執行個體的等待時間，預設為 1 秒。必須大於零，且不得超過約 49.7 天。
    /// </summary>
    public TimeSpan AttemptTimeout { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// 取得或設定協商失敗後重試的間隔，預設為 250 毫秒。必須大於零，且不得超過約 24.8 天。
    /// </summary>
    public TimeSpan RetryInterval { get; set; } = TimeSpan.FromMilliseconds(250);
}
