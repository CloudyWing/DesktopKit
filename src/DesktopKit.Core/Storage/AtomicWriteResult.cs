namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 原子寫入的結果類別。
/// </summary>
public enum AtomicWriteStatus {
    /// <summary>
    /// 已寫入。
    /// </summary>
    Saved,

    /// <summary>
    /// 預期的雜湊與目前檔案不符、預期的檔案不存在，或設定 <see cref="AtomicWriteOptions.CreateOnly" /> 時目標檔已存在，未寫入。
    /// </summary>
    Conflict,

    /// <summary>
    /// 驗證函式判定內容無效，未寫入。
    /// </summary>
    ValidationFailed
}

/// <summary>
/// 原子寫入的結果。
/// </summary>
public sealed record AtomicWriteResult {
    /// <summary>
    /// 取得結果類別。
    /// </summary>
    public required AtomicWriteStatus Status { get; init; }

    /// <summary>
    /// 取得檔案內容的 SHA-256 雜湊。
    /// </summary>
    /// <value>
    /// <see cref="AtomicWriteStatus.Saved" /> 時為寫入內容的雜湊；
    /// <see cref="AtomicWriteStatus.Conflict" /> 時為目前檔案的雜湊（檔案不存在時為 <see langword="null" />）；
    /// <see cref="AtomicWriteStatus.ValidationFailed" /> 時為 <see langword="null" />。
    /// </value>
    public string? Sha256 { get; init; }
}
