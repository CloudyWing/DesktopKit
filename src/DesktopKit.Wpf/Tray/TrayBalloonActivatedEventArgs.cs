namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 提供 <see cref="TrayIconService.BalloonActivated" /> 事件的資料。
/// </summary>
public sealed class TrayBalloonActivatedEventArgs : EventArgs {
    internal TrayBalloonActivatedEventArgs(string? data, bool isTagged) {
        Data = data;
        IsTagged = isTagged;
    }

    /// <summary>
    /// 取得被點擊氣泡的識別資料；氣泡不帶資料或資料為 <see langword="null" /> 時為 <see langword="null" />。
    /// </summary>
    public string? Data { get; }

    /// <summary>
    /// 取得一個值，用以指出被點擊的氣泡是否由帶資料的多載顯示。
    /// </summary>
    public bool IsTagged { get; }
}
