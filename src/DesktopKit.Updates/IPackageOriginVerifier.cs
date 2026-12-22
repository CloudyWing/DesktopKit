namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 能確認已下載套件下載來源的更新引擎。只有內建引擎實作，App 自訂的引擎沒有實作時，服務只核對更新來源本身。
/// </summary>
internal interface IPackageOriginVerifier {
    /// <summary>
    /// 尋找確認由指定來源下載、等待套用的更新。
    /// </summary>
    /// <param name="source">目前的更新來源。</param>
    /// <returns>可交給 <see cref="IUpdateEngine.ApplyOnExit" /> 的更新，沒有可確認的套件時為 <see langword="null" />。</returns>
    UpdateOffer? FindPendingOffer(UpdateSourceSelection source);
}
