namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 解析並建立 App 的使用者資料目錄，可選擇只允許目前使用者存取。
/// </summary>
public sealed class UserDataDirectory {
    private const string DataFolderSuffix = ".Data";

    private readonly bool restrictToCurrentUser;
    private readonly Action<string, bool>? applyRestriction;
    private readonly Func<string, bool>? verifyRestriction;
    private readonly StringComparison pathComparison;

    /// <summary>
    /// 初始化使用者資料目錄，只解析路徑，不做任何 I/O。
    /// </summary>
    /// <param name="appName">App 名稱；預設資料夾為本機應用程式資料目錄之下的 <c>&lt;appName&gt;.Data</c>。</param>
    /// <param name="options">選項；未傳入時使用預設值。</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="appName" /> 為空白、含檔名不允許的字元、為 <c>.</c> 或 <c>..</c>、在 Windows 以 <c>.</c> 或空白結尾，
    /// 或無法解析為本機應用程式資料目錄之下的單一資料夾（<c>&lt;appName&gt;.Data</c>）；
    /// <see cref="UserDataDirectoryOptions.Subdirectory" /> 為絕對路徑、含 <c>.</c> 或 <c>..</c> 區段，
    /// 或解析後不在 App 資料夾（<c>&lt;appName&gt;.Data</c>）之內。
    /// </exception>
    /// <exception cref="InvalidOperationException">無法取得本機應用程式資料目錄。</exception>
    /// <remarks>
    /// 根目錄的優先序為 <see cref="UserDataDirectoryOptions.RootOverride" />、<see cref="UserDataDirectoryOptions.LocalApplicationDataRoot" />、本機應用程式資料目錄。
    /// </remarks>
    public UserDataDirectory(string appName, UserDataDirectoryOptions? options = null)
        : this(appName, options, null) {
    }

    // 測試接縫：applyRestriction 取代實際套用存取限制，verifyRestriction 取代實際檢查；
    // 只有前者而沒有後者時，視為限制仍然成立，不讀取實際的存取控制。
    internal UserDataDirectory(
        string appName,
        UserDataDirectoryOptions? options,
        Action<string, bool>? applyRestriction,
        Func<string, bool>? verifyRestriction = null
    ) {
        ValidateAppName(appName);
        options ??= new UserDataDirectoryOptions();
        string? subdirectory = string.IsNullOrWhiteSpace(options.Subdirectory) ? null : options.Subdirectory;
        if (subdirectory is not null) {
            ValidateSubdirectory(subdirectory);
        }

        restrictToCurrentUser = options.RestrictToCurrentUser;
        this.applyRestriction = applyRestriction;
        this.verifyRestriction = verifyRestriction;
        pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (!string.IsNullOrWhiteSpace(options.RootOverride)) {
            FullPath = Path.GetFullPath(options.RootOverride);
            return;
        }

        string localAppData = string.IsNullOrWhiteSpace(options.LocalApplicationDataRoot)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : options.LocalApplicationDataRoot;
        if (string.IsNullOrEmpty(localAppData)) {
            throw new InvalidOperationException("無法取得本機應用程式資料目錄。");
        }

        if (!Path.IsPathFullyQualified(localAppData)) {
            throw new ArgumentException("本機應用程式資料根目錄必須是完整路徑。", nameof(options));
        }

        string baseRoot = Path.GetFullPath(localAppData);
        // 資料夾名稱附加 .Data，避免與安裝程式預設以 App 名稱命名的安裝目錄重疊，解除安裝或再次執行安裝程式時資料不會被一併清空。
        string appRoot = Path.GetFullPath(Path.Combine(baseRoot, appName + DataFolderSuffix));
        if (!IsStrictlyInside(baseRoot, appRoot) || !IsDirectChild(baseRoot, appRoot)) {
            throw new ArgumentException("App 名稱必須能解析為本機應用程式資料目錄之下的單一資料夾。", nameof(appName));
        }

        FullPath = subdirectory is null ? appRoot : Path.GetFullPath(Path.Combine(appRoot, subdirectory));
        if (subdirectory is not null && !IsStrictlyInside(appRoot, FullPath)) {
            throw new ArgumentException("子目錄必須解析為 App 資料夾之內的路徑。", nameof(options));
        }
    }

    /// <summary>
    /// 取得資料目錄的完整路徑。取得時不做任何 I/O。
    /// </summary>
    public string FullPath { get; }

    /// <summary>
    /// 建立資料目錄；已存在時不修改內容。可重複呼叫。
    /// </summary>
    /// <returns>資料目錄的完整路徑。</returns>
    /// <exception cref="PlatformNotSupportedException">要求只允許目前使用者存取，但目前平台不是 Windows。</exception>
    /// <exception cref="InvalidOperationException">無法取得目前使用者的 SID。</exception>
    /// <exception cref="UnauthorizedAccessException">建立目錄或設定權限時被拒絕。</exception>
    /// <exception cref="IOException">建立目錄或設定權限時發生 I/O 錯誤。</exception>
    public string EnsureCreated() {
        if (!restrictToCurrentUser) {
            Directory.CreateDirectory(FullPath);
            return FullPath;
        }

        bool directoryIsNew = !Directory.Exists(FullPath);
        if (applyRestriction is not null) {
            applyRestriction(FullPath, directoryIsNew);
        } else if (OperatingSystem.IsWindows()) {
            CurrentUserAcl.Apply(FullPath, directoryIsNew);
        } else {
            throw new PlatformNotSupportedException("只允許目前使用者存取的資料目錄只支援 Windows。");
        }

        Directory.CreateDirectory(FullPath);
        return FullPath;
    }

    /// <summary>
    /// 確認資料目錄的存取控制仍符合選項：未要求只允許目前使用者時恆為成立；要求時，目錄必須存在，
    /// 且存取控制為受保護、只含目前使用者的允許規則。
    /// </summary>
    /// <returns>限制仍然成立則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    internal bool IsRestrictionIntact() {
        if (!restrictToCurrentUser) {
            return true;
        }

        if (verifyRestriction is not null) {
            return verifyRestriction(FullPath);
        }

        if (applyRestriction is not null) {
            return true;
        }

        // 非 Windows 要求限制時，EnsureCreated 已擲出 PlatformNotSupportedException，不會走到這裡。
        return !OperatingSystem.IsWindows() || CurrentUserAcl.IsRestricted(FullPath);
    }

    private static void ValidateAppName(string appName) {
        ArgumentException.ThrowIfNullOrWhiteSpace(appName);
        if (appName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) {
            throw new ArgumentException("App 名稱不可含檔名不允許的字元。", nameof(appName));
        }

        if (appName is "." or "..") {
            throw new ArgumentException("App 名稱不可為 . 或 ..。", nameof(appName));
        }

        // Windows 會去除資料夾名稱結尾的點與空白，使 "..."、"MyApp." 等名稱解析為目前、上層或其他資料夾；
        // 其他平台的檔案系統不做這項正規化，結尾為點或空白的名稱是合法的單一資料夾名稱。
        if (OperatingSystem.IsWindows() && (appName.EndsWith('.') || appName.EndsWith(' '))) {
            throw new ArgumentException("App 名稱在 Windows 不可以點或空白結尾。", nameof(appName));
        }
    }

    private static void ValidateSubdirectory(string subdirectory) {
        if (Path.IsPathRooted(subdirectory)) {
            throw new ArgumentException("子目錄必須是相對路徑。", nameof(subdirectory));
        }

        string[] segments = subdirectory.Split(['/', '\\']);
        if (segments.Any(segment => segment is "." or "..")) {
            throw new ArgumentException("子目錄不可含 . 或 .. 區段。", nameof(subdirectory));
        }
    }

    private bool IsStrictlyInside(string root, string path) {
        string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        return path.Length > prefix.Length && path.StartsWith(prefix, pathComparison);
    }

    private bool IsDirectChild(string root, string path) {
        string? parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(path));
        return parent is not null
            && string.Equals(
                Path.TrimEndingDirectorySeparator(parent),
                Path.TrimEndingDirectorySeparator(root),
                pathComparison
            );
    }
}
