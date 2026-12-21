namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以候選屬性依序把深淺色套用到視窗標題列，與實際的原生呼叫分離，供單元測試驗證。
/// </summary>
internal sealed class TitleBarApplier {
    private const int AttributeValueSize = sizeof(int);

    private readonly Func<nint, int, int, int, int> setAttribute;
    private readonly IReadOnlyList<int> candidates;

    /// <param name="setAttribute">設定 DWM 屬性的委派，參數依序為視窗控制代碼、屬性編號、值與大小，回傳 HRESULT。</param>
    /// <param name="osBuild">作業系統組建編號。</param>
    internal TitleBarApplier(Func<nint, int, int, int, int> setAttribute, int osBuild) {
        ArgumentNullException.ThrowIfNull(setAttribute);

        this.setAttribute = setAttribute;
        candidates = TitleBarAttributePlan.GetCandidates(osBuild);
    }

    /// <summary>
    /// 取得目前的作業系統是否支援深色標題列。
    /// </summary>
    internal bool IsSupported => candidates.Count > 0;

    /// <summary>
    /// 套用深淺色，第一個回傳成功的屬性即結束；全部失敗時回傳 <see langword="false" />，不擲出例外。
    /// </summary>
    /// <param name="windowHandle">視窗控制代碼。</param>
    /// <param name="isDark">若要使用深色則為 <see langword="true" />；否則為 <see langword="false" />。</param>
    /// <returns>已套用時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    internal bool TryApply(nint windowHandle, bool isDark) {
        if (windowHandle == 0 || !IsSupported) {
            return false;
        }

        int value = isDark ? 1 : 0;
        foreach (int attribute in candidates) {
            try {
                if (setAttribute(windowHandle, attribute, value, AttributeValueSize) == 0) {
                    return true;
                }
            } catch (Exception) {
                // 原生呼叫失敗（例如缺少 dwmapi.dll 或進入點）視為這個屬性不可用，改試下一個。
            }
        }

        return false;
    }
}
