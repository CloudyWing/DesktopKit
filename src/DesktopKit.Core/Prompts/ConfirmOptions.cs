namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 顯示確認對話框時的選項。日後新增選項以屬性加入，不改變 <see cref="IPromptService.ConfirmAsync(string, string, ConfirmOptions?)" /> 的簽章。
/// </summary>
public sealed record ConfirmOptions {
    /// <summary>
    /// 取得確認鈕的文字。為 <see langword="null" /> 或空白時使用語系資源的確認文字。
    /// </summary>
    /// <value>預設為 <see langword="null" />。</value>
    public string? ConfirmText { get; init; }

    /// <summary>
    /// 取得取消鈕的文字。為 <see langword="null" /> 或空白時使用語系資源的取消文字。
    /// </summary>
    /// <value>預設為 <see langword="null" />。</value>
    public string? CancelText { get; init; }
}
