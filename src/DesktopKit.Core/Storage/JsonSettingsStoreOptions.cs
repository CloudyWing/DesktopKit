using System.Text.Json;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// <see cref="JsonSettingsStore{T}" /> 的選用設定。選項值在建立儲存體時複製，之後再修改此物件不影響已建立的儲存體。
/// </summary>
/// <typeparam name="T">設定型別。</typeparam>
public sealed class JsonSettingsStoreOptions<T> where T : class {
    /// <summary>
    /// 取得或設定序列化與反序列化使用的選項。預設為縮排輸出；不可為 <see langword="null" />。
    /// </summary>
    public JsonSerializerOptions SerializerOptions { get; set; } = new() { WriteIndented = true };

    /// <summary>
    /// 取得或設定內容驗證函式。載入與存檔時都會呼叫，回傳 <see langword="false" /> 代表內容無效。預設為 <see langword="null" />。
    /// </summary>
    /// <remarks>
    /// 載入時驗證失敗視為損毀，存檔時驗證失敗不寫入。函式在讀寫閘門之外同步呼叫。
    /// </remarks>
    public Func<T, bool>? Validate { get; set; }

    /// <summary>
    /// 取得或設定備份檔相對於儲存根目錄的路徑。設定後，取代既有檔案時保留寫入前的檔案，備份只有前一版。預設為 <see langword="null" />。
    /// </summary>
    /// <remarks>
    /// 不可與設定檔本身的路徑相同。首次建立檔案時不產生備份。
    /// </remarks>
    public string? BackupRelativePath { get; set; }

    /// <summary>
    /// 取得或設定衝突時「讀取、套用、存檔」的總嘗試次數上限，必須至少為 1。1 代表不重試。預設為 3。
    /// </summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>
    /// 取得或設定提供出廠範本位元組的函式。檔案不存在時才呼叫，回傳 <see langword="null" /> 代表沒有範本。預設為 <see langword="null" />。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 範本位於儲存根目錄之外時（例如隨程式部署的檔案或內嵌資源），由呼叫端決定來源。函式同步呼叫，應快速完成。
    /// 範本的內容必須有效（可解析並通過驗證），否則載入時擲出 <see cref="InvalidDataException" /> 且不寫入。
    /// </para>
    /// <para>
    /// 範本以「只在檔案不存在時建立」的方式落地，不會覆寫其他程式剛建立的檔案。範本版本較舊時先升級再寫入。
    /// 未設定時，檔案不存在只回傳預設值，不建立檔案。
    /// </para>
    /// </remarks>
    public Func<byte[]?>? FactoryTemplate { get; set; }

    /// <summary>
    /// 取得或設定版本欄位與升級步驟。預設為 <see langword="null" />，代表不使用版本欄位。
    /// </summary>
    public JsonSettingsVersioning? Versioning { get; set; }
}
