namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 使用者資料目錄的選項。
/// </summary>
public sealed class UserDataDirectoryOptions {
    /// <summary>
    /// 取得或設定最終資料目錄的路徑。有值時忽略應用程式名稱與 <see cref="Subdirectory" />。
    /// </summary>
    public string? RootOverride { get; set; }

    /// <summary>
    /// 取得或設定本機應用程式資料的根目錄，未設定時使用 <see cref="Environment.SpecialFolder.LocalApplicationData" />。
    /// </summary>
    /// <remarks>
    /// MSIX 套件對 <c>%LOCALAPPDATA%</c> 的寫入會被重新導向，此選項用來指向實際落點（例如套件的 <c>LocalCache\Local</c>）。
    /// 同時設定 <see cref="RootOverride" /> 時以 <see cref="RootOverride" /> 為準。必須是完整路徑。
    /// </remarks>
    public string? LocalApplicationDataRoot { get; set; }

    /// <summary>
    /// 取得或設定位於 App 資料夾（<c>&lt;appName&gt;.Data</c>）之下的相對子目錄，例如 <c>data</c>。
    /// </summary>
    public string? Subdirectory { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出是否只允許目前使用者存取資料目錄。
    /// </summary>
    /// <value>預設為 <see langword="false" />。</value>
    /// <remarks>
    /// 啟用後只支援 Windows，其他平台建立目錄時擲出 <see cref="PlatformNotSupportedException" />。
    /// 目錄的存取控制清單會改為受保護且只含目前使用者，一般存取只授權目前使用者，
    /// SYSTEM 與系統管理員群組因此無法存取。具備並啟用備份或還原權限的程序仍可存取，
    /// 具取得擁有權權限的管理員也可接管目錄並調整權限。設定權限失敗時例外原樣擲出，不會降級為未限制。
    /// 以此目錄建立 <see cref="AtomicFileStore" /> 時，每次寫入前會確認限制仍然成立，被放寬時重新套用；
    /// 建立暫存檔之後仍不成立時放棄寫入並擲出 <see cref="UnauthorizedAccessException" />。
    /// 存取控制清單的檢查以本機 NTFS 為前提；SMB 或重新導向資料夾等讀回的存取控制與寫入內容不同的檔案系統，
    /// 每次寫入都可能被拒絕。
    /// </remarks>
    public bool RestrictToCurrentUser { get; set; }
}
