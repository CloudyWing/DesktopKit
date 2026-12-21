using System.Globalization;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 登錄 App 提供的語系資源來源，使 DesktopKit 介面文字採用 App 自己的語系資源。
/// </summary>
/// <remarks>
/// 資源來源是一個型別，其所在組件須在型別的同一資料夾放置與型別同名的 resx（例如型別 <c>MyApp.Resources.TextOverrides</c> 對應
/// <c>TextOverrides.resx</c> 與 <c>TextOverrides.ja.resx</c>），資源 key 與 DesktopKit 內建 key 相同。須在建立任何 DesktopKit 選項物件與元件之前
/// 呼叫 <see cref="AddResourceSource(Type)" />。查詢時較具體的文化優先；同一文化內，App 資源來源優先於 DesktopKit 內建資源。
/// </remarks>
public static class DesktopKitLocalization {
    private static readonly Lock SyncLock = new();
    private static volatile IReadOnlyList<Type> resourceSources = [];
    private static volatile CultureInfo? uiCulture;

    /// <summary>
    /// 取得已登錄的資源來源，依加入順序排列。
    /// </summary>
    /// <value>登錄當下的快照，之後加入的來源不會出現在已取得的清單。</value>
    public static IReadOnlyList<Type> ResourceSources => resourceSources;

    /// <summary>
    /// 取得或設定 DesktopKit 查詢文字時使用的 UI 語系；為 <see langword="null" /> 時沿用 <see cref="CultureInfo.CurrentUICulture" />。
    /// </summary>
    /// <remarks>
    /// <see cref="CultureInfo.CurrentUICulture" /> 隨 <see cref="ExecutionContext" /> 流動，在非同步方法或事件處理常式內設定的值會在方法結束時還原，
    /// 因此執行期切換語言改以這個程序層級的值為準；<see cref="IUICultureService" /> 在切換語言時設定它。
    /// </remarks>
    public static CultureInfo? UICulture {
        get => uiCulture;
        set => uiCulture = value;
    }

    /// <summary>
    /// 加入一個 App 語系資源來源；同一型別重複加入時忽略。
    /// </summary>
    /// <param name="resourceSource">資源來源型別，其所在組件須含與型別完整名稱同名的 resx。</param>
    /// <exception cref="ArgumentNullException"><paramref name="resourceSource" /> 為 <see langword="null" />。</exception>
    public static void AddResourceSource(Type resourceSource) {
        ArgumentNullException.ThrowIfNull(resourceSource);

        lock (SyncLock) {
            if (resourceSources.Contains(resourceSource)) {
                return;
            }

            // 以新陣列取代快照，讀取端不需加鎖。
            resourceSources = [.. resourceSources, resourceSource];
        }
    }

    internal static void ResetResourceSourcesForTesting() {
        lock (SyncLock) {
            resourceSources = [];
        }
    }
}
