using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 依序詢問各個忙碌來源，任一來源為忙碌即延後重建。來源擲出例外時視為不忙碌，不遮蔽其他來源的結果。
/// </summary>
internal sealed partial class RebuildBusyEvaluator {
    private readonly IReadOnlyList<(string Name, Func<bool> Probe)> sources;
    private readonly ILogger logger;

    internal RebuildBusyEvaluator(IReadOnlyList<(string Name, Func<bool> Probe)> sources, ILogger logger) {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(logger);

        this.sources = sources;
        this.logger = logger;
    }

    /// <summary>
    /// 依序判斷各來源，任一來源為 <see langword="true" /> 即短路回傳。
    /// </summary>
    /// <returns>任一來源忙碌時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    internal bool IsBusy() {
        foreach ((string name, Func<bool> probe) in sources) {
            try {
                if (probe()) {
                    return true;
                }
            } catch (Exception exception) {
                // 寧可重建也不要因為判斷式失敗而永遠延後。
                LogSourceFailed(exception, name);
            }
        }

        return false;
    }

    [LoggerMessage(EventId = 4118, Level = LogLevel.Warning, Message = "忙碌來源 {Source} 擲出例外，視為不忙碌。")]
    private partial void LogSourceFailed(Exception exception, string source);
}
