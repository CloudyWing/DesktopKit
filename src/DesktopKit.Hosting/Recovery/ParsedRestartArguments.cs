namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 剔除重啟參數後的命令列解析結果。
/// </summary>
/// <param name="Remaining">剔除重啟參數後剩餘的參數，順序不變。</param>
/// <param name="PreviousProcessId">前一個程序的識別碼；沒有參數或值不是正整數時為 <see langword="null" />。</param>
/// <param name="Trigger">重啟來源；沒有參數或值不認得時為 <see langword="null" />。</param>
internal readonly record struct ParsedRestartArguments(
    IReadOnlyList<string> Remaining,
    int? PreviousProcessId,
    RenderFailureTrigger? Trigger
);
