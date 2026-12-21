using System.Reflection;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 讀取組件的版本字串。
/// </summary>
public static class ApplicationVersion {
    /// <summary>
    /// 取得組件的版本字串。優先採用資訊版本並去除「+」之後的建置中繼資料，沒有資訊版本（含去除中繼資料後為空白）時採用組件版本的前三段；
    /// 組件版本不足三段時採用其全部區段。
    /// </summary>
    /// <param name="assembly">要讀取版本的組件，應用程式通常傳入自己的主組件。</param>
    /// <returns>版本字串；組件沒有版本資訊時為「0.0.0」。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="assembly" /> 為 <see langword="null" />。</exception>
    public static string FromAssembly(Assembly assembly) {
        ArgumentNullException.ThrowIfNull(assembly);

        string? informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (!string.IsNullOrWhiteSpace(informational)) {
            int metadataIndex = informational.IndexOf('+', StringComparison.Ordinal);
            string version = metadataIndex >= 0 ? informational[..metadataIndex] : informational;
            if (!string.IsNullOrWhiteSpace(version)) {
                return version;
            }
        }

        Version? assemblyVersion = assembly.GetName().Version;
        if (assemblyVersion is null) {
            return "0.0.0";
        }

        // Version.ToString(3) 在組件版本只有兩段時會擲出例外。
        return assemblyVersion.Build >= 0 ? assemblyVersion.ToString(3) : assemblyVersion.ToString();
    }
}
