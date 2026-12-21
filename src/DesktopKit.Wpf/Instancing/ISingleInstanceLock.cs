namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 代表主要執行個體持有的鎖，釋放時交還。
/// </summary>
internal interface ISingleInstanceLock : IDisposable {
}
