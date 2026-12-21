using System.Text.Json.Nodes;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 設定檔的版本欄位與逐版升級步驟，由 <see cref="JsonSettingsStoreOptions{T}.Versioning" /> 傳入。
/// </summary>
/// <remarks>
/// <para>
/// 遷移在 JSON 的 <see cref="JsonObject" /> 層進行，因此舊版檔案的形狀不需要對應設定型別。
/// 引擎在每個步驟之後把版本欄位設為該步驟的目標版本，步驟本身不需要處理版本欄位。
/// </para>
/// <para>
/// 存檔時引擎會把目前版本寫進版本欄位，設定型別不需要含版本屬性。
/// </para>
/// </remarks>
public sealed class JsonSettingsVersioning {
    private readonly List<(int From, int To, Action<JsonObject> Migrate)> steps = [];

    /// <summary>
    /// 初始化版本設定。
    /// </summary>
    /// <param name="currentVersion">目前程式碼認得的最新版本，必須至少為 1。</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="currentVersion" /> 小於 1。</exception>
    public JsonSettingsVersioning(int currentVersion) {
        ArgumentOutOfRangeException.ThrowIfLessThan(currentVersion, 1);
        CurrentVersion = currentVersion;
    }

    /// <summary>
    /// 取得目前程式碼認得的最新版本。
    /// </summary>
    public int CurrentVersion { get; }

    /// <summary>
    /// 取得或設定版本欄位在根物件下的屬性路徑，可為巢狀路徑（例如 <c>["meta", "version"]</c>）。預設為 <c>["schemaVersion"]</c>。
    /// </summary>
    public IReadOnlyList<string> VersionPath { get; set; } = ["schemaVersion"];

    /// <summary>
    /// 取得或設定檔案沒有版本欄位時視為的版本。預設為 <see langword="null" />，此時缺少版本欄位的檔案視為損毀。
    /// </summary>
    /// <remarks>
    /// 沿用沒有版本欄位的舊檔案時，設為該舊檔案的版本（例如 1），使它能依序遷移到目前版本。
    /// </remarks>
    public int? MissingVersionAs { get; set; }

    internal IReadOnlyList<(int From, int To, Action<JsonObject> Migrate)> Steps => steps;

    /// <summary>
    /// 註冊一個升級步驟。步驟可跳版（例如 <c>1</c> 到 <c>3</c>）。
    /// </summary>
    /// <param name="fromVersion">此步驟適用的檔案版本，不可小於 0，且同一個版本只能註冊一次。</param>
    /// <param name="toVersion">此步驟完成後的版本，必須大於 <paramref name="fromVersion" />。</param>
    /// <param name="migrate">就地修改根物件的函式；不需也不應修改版本欄位。</param>
    /// <returns>同一個版本設定，供串接呼叫。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="migrate" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="fromVersion" /> 小於 0，或 <paramref name="toVersion" /> 不大於 <paramref name="fromVersion" />。
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="fromVersion" /> 已註冊過步驟。</exception>
    public JsonSettingsVersioning AddStep(int fromVersion, int toVersion, Action<JsonObject> migrate) {
        ArgumentNullException.ThrowIfNull(migrate);
        ArgumentOutOfRangeException.ThrowIfLessThan(fromVersion, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(toVersion, fromVersion);
        if (steps.Exists(step => step.From == fromVersion)) {
            throw new ArgumentException($"版本 {fromVersion} 已註冊過升級步驟。", nameof(fromVersion));
        }

        steps.Add((fromVersion, toVersion, migrate));
        return this;
    }
}
