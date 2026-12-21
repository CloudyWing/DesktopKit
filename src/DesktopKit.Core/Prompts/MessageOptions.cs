namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 顯示訊息對話框時的選項。日後新增選項以屬性加入，不改變 <see cref="IPromptService.ShowMessageAsync(string, string, MessageOptions?)" /> 的簽章。
/// </summary>
public sealed record MessageOptions {
    /// <summary>
    /// 取得確定鈕的文字。為 <see langword="null" /> 或空白時使用語系資源的確認文字。
    /// </summary>
    /// <value>預設為 <see langword="null" />。</value>
    public string? OkText { get; init; }
}
