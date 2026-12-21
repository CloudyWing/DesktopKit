namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 原子寫入的選用設定。
/// </summary>
public sealed record AtomicWriteOptions {
    /// <summary>
    /// 取得預期的目前檔案雜湊（SHA-256，十六進位，不分大小寫）。傳入時才檢查衝突，未傳入時不檢查。
    /// </summary>
    public string? ExpectedSha256 { get; init; }

    /// <summary>
    /// 取得寫入前的驗證函式。回傳 <see langword="false" /> 代表內容無效，不會寫入。
    /// </summary>
    /// <remarks>
    /// 驗證函式在 <see cref="AtomicFileStore" /> 持有讀寫閘門時執行，函式內不可呼叫同一個 <see cref="AtomicFileStore" />
    /// 的 <c>Read</c>、<c>ReadAsync</c> 或 <c>WriteAsync</c>（含由函式啟動的工作呼叫），這類重入會立即擲出
    /// <see cref="InvalidOperationException" />，不會等待閘門。函式內使用其他 <see cref="AtomicFileStore" /> 執行個體不受此限。
    /// 需要比對其他設定檔時，請在呼叫 <c>WriteAsync</c> 之前先讀取，再以閉包帶入驗證函式。
    /// </remarks>
    public Func<byte[], bool>? Validate { get; init; }

    /// <summary>
    /// 取得或設定一個值，用以指出是否只在目標檔不存在時寫入。
    /// </summary>
    /// <remarks>
    /// 若要只在檔案不存在時建立則為 <see langword="true" />；目標檔已存在時回傳 <see cref="AtomicWriteStatus.Conflict" />，
    /// 不呼叫 <see cref="Validate" />，也不寫入。預設為 <see langword="false" />。
    /// 與 <see cref="ExpectedSha256" /> 的「未傳入時不檢查」語意不同，兩者不能同時設定，
    /// 也不能與 <see cref="BackupRelativePath" /> 同時設定（建立時沒有前一版可備份）。
    /// </remarks>
    public bool CreateOnly { get; init; }

    /// <summary>
    /// 取得備份檔相對於根目錄的路徑。設定後，取代既有目標檔時會把寫入前的檔案保留為備份；未設定時不保留備份。
    /// </summary>
    /// <remarks>
    /// 備份檔已存在時會被覆蓋，因此備份永遠只有前一版。目標檔不存在（首次寫入）時不產生備份，既有的備份檔維持原樣。
    /// 備份檔的父目錄只在確定要取代既有目標檔時才建立。路徑須位於根目錄內，且不可等於目標檔。
    /// </remarks>
    public string? BackupRelativePath { get; init; }
}
