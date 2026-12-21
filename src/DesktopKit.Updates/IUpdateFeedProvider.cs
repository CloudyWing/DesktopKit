namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 提供選用的自訂更新 feed 網址。App 未註冊時預設不使用自訂 feed。
/// </summary>
public interface IUpdateFeedProvider {
    /// <summary>
    /// 取得自訂 feed 網址，沒有自訂來源時回傳 <see langword="null" />。
    /// </summary>
    /// <returns>自訂 feed 網址或 <see langword="null" />。</returns>
    string? GetCustomFeedUrl();
}
