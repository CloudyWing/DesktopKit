namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 在檔案總管開啟所在資料夾並選取項目。
/// </summary>
internal interface IFolderItemSelector {
    /// <summary>
    /// 選取指定的檔案或資料夾，必須在 STA 執行緒呼叫。
    /// </summary>
    /// <returns>Shell 回傳的 HRESULT，負值表示失敗。</returns>
    int Select(string path);
}
