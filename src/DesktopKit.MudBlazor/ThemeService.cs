namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 保存目前的主題模式並通知畫面更新，偏好的讀寫交給 <see cref="IThemePreferenceStore" />。
/// </summary>
public sealed class ThemeService {
    private readonly IThemePreferenceStore store;
    private volatile ThemeMode mode;
    private volatile string? saveErrorMessage;

    /// <summary>
    /// 初始化 <see cref="ThemeService" /> 類別的新執行個體，並同步讀取已儲存的主題模式。
    /// </summary>
    /// <param name="store">主題偏好儲存體。</param>
    public ThemeService(IThemePreferenceStore store) {
        ArgumentNullException.ThrowIfNull(store);

        this.store = store;
        mode = LoadMode(store);
    }

    /// <summary>
    /// 取得目前的主題模式。
    /// </summary>
    public ThemeMode Mode => mode;

    /// <summary>
    /// 取得最近一次儲存失敗時顯示給使用者的訊息，沒有失敗時為 <see langword="null" />。
    /// 儲存失敗時主題仍套用於目前執行階段。
    /// </summary>
    public string? SaveErrorMessage => saveErrorMessage;

    /// <summary>
    /// 主題模式或儲存結果改變時觸發，可能在任何執行緒上。
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// 立即套用主題模式並儲存。
    /// </summary>
    /// <param name="mode">要套用的主題模式。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>代表套用與儲存作業的工作。</returns>
    public async Task SetModeAsync(ThemeMode mode, CancellationToken cancellationToken = default) {
        if (mode == this.mode) {
            return;
        }

        this.mode = mode;
        Changed?.Invoke();

        try {
            await store.SaveAsync(mode, cancellationToken).ConfigureAwait(false);
            if (saveErrorMessage is not null) {
                saveErrorMessage = null;
                Changed?.Invoke();
            }
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            throw;
        } catch (Exception) {
            saveErrorMessage = ThemeTexts.SaveErrorMessage;
            Changed?.Invoke();
        }
    }

    private static ThemeMode LoadMode(IThemePreferenceStore store) {
        try {
            ThemeMode loaded = store.Load();
            return Enum.IsDefined(loaded) ? loaded : ThemeMode.System;
        } catch (Exception) {
            return ThemeMode.System;
        }
    }
}
