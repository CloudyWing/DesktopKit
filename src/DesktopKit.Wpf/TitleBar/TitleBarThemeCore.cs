namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 標題列深淺色的時序邏輯：何時套用、相同結果不重複套用、失敗後重試，與視窗和原生呼叫分離，供單元測試驗證。
/// </summary>
internal sealed class TitleBarThemeCore {
    private readonly Func<bool> readSystemIsDark;
    private readonly Func<bool, bool> tryApply;
    private TitleBarTheme theme = TitleBarTheme.System;
    private bool hasHandle;
    private bool isDisposed;
    private bool? lastApplied;

    /// <param name="readSystemIsDark">讀取系統目前是否為深色。</param>
    /// <param name="tryApply">套用深淺色，回傳是否成功。</param>
    internal TitleBarThemeCore(Func<bool> readSystemIsDark, Func<bool, bool> tryApply) {
        ArgumentNullException.ThrowIfNull(readSystemIsDark);
        ArgumentNullException.ThrowIfNull(tryApply);

        this.readSystemIsDark = readSystemIsDark;
        this.tryApply = tryApply;
        IsDark = Resolve();
    }

    internal TitleBarTheme Theme => theme;

    /// <summary>
    /// 取得目前解析的結果是否為深色。
    /// </summary>
    internal bool IsDark { get; private set; }

    /// <summary>
    /// 取得目前是否需要訂閱系統深淺色變更：只有跟隨系統且尚未釋放時才需要。
    /// </summary>
    internal bool NeedsSystemSubscription => !isDisposed && theme == TitleBarTheme.System;

    internal void SetTheme(TitleBarTheme newTheme) {
        if (!Enum.IsDefined(newTheme)) {
            throw new ArgumentOutOfRangeException(nameof(newTheme), newTheme, "未定義的 TitleBarTheme 值。");
        }

        if (isDisposed) {
            return;
        }

        theme = newTheme;
        Refresh();
    }

    /// <summary>
    /// 視窗控制代碼可用之後呼叫，套用目前解析的結果。
    /// </summary>
    internal void OnHandleAvailable() {
        if (isDisposed) {
            return;
        }

        hasHandle = true;
        Refresh();
    }

    /// <summary>
    /// 系統深淺色設定可能改變時呼叫，只有跟隨系統時才重新套用。
    /// </summary>
    internal void OnSystemThemeChanged() {
        if (isDisposed || theme != TitleBarTheme.System) {
            return;
        }

        Refresh();
    }

    internal void Dispose() {
        isDisposed = true;
    }

    private bool Resolve() {
        return TitleBarThemeResolver.Resolve(theme, theme == TitleBarTheme.System && readSystemIsDark());
    }

    private void Refresh() {
        IsDark = Resolve();
        if (!hasHandle || lastApplied == IsDark) {
            return;
        }

        // 失敗時清除上次的結果，使下一次設定即使結果相同也會重試。
        lastApplied = tryApply(IsDark) ? IsDark : null;
    }
}
