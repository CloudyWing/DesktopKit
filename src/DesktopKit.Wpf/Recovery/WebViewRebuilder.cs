using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 重建流程：擷取路由、建立新控制項、隱藏舊控制項、強制登出提示，之後釋放舊控制項與還原路由並行進行。
/// </summary>
/// <typeparam name="TView">代表一個 WebView 控制項的型別。</typeparam>
/// <remarks>
/// 本類別在 UI 執行緒執行，會存取 WPF 物件，因此 await 不加 ConfigureAwait(false)。
/// </remarks>
internal sealed partial class WebViewRebuilder<TView>
    where TView : class {
    internal static readonly TimeSpan RouteCaptureTimeout = TimeSpan.FromSeconds(1);

    private readonly IWebViewSurface<TView> surface;
    private readonly WebViewReleaser releaser;
    private readonly WebViewRouteRestorer restorer;
    private readonly TimeProvider timeProvider;
    private readonly ILogger logger;
    private readonly WebViewRebuildWatchOptions watchOptions;

    internal WebViewRebuilder(
        IWebViewSurface<TView> surface,
        WebViewReleaser releaser,
        WebViewRouteRestorer restorer,
        TimeProvider timeProvider,
        ILogger logger,
        WebViewRebuildWatchOptions? watchOptions = null
    ) {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(releaser);
        ArgumentNullException.ThrowIfNull(restorer);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        this.surface = surface;
        this.releaser = releaser;
        this.restorer = restorer;
        this.timeProvider = timeProvider;
        this.logger = logger;
        this.watchOptions = watchOptions ?? new WebViewRebuildWatchOptions();
    }

    /// <summary>
    /// 重建目前的控制項。建立新控制項失敗時保留舊控制項並結束；其他步驟的失敗由呼叫端記錄。
    /// </summary>
    /// <param name="reasons">觸發原因，僅用於記錄。</param>
    internal async Task RebuildAsync(IReadOnlyList<string> reasons) {
        ArgumentNullException.ThrowIfNull(reasons);

        long start = timeProvider.GetTimestamp();
        TView old = surface.Current;
        using WebViewRebuildWatch watch = new(
            timeProvider,
            logger,
            watchOptions,
            () => surface.ReadEnvironment(old),
            surface.TryPostProbe,
            isUiShutdownStarted: () => surface.IsUiShutdownStarted
        );
        watch.Start();

        watch.Enter(WebViewRebuildStep.CaptureRoute);
        string? route = await CaptureRouteAsync(old);
        LogRouteCaptured(route ?? "(無)");

        // 擷取路由期間視窗可能已經關閉或宿主已釋放，此時不再建立新控制項。
        if (!surface.IsTargetValid(old)) {
            LogAbortedBeforeCreate();
            return;
        }

        TView newView;
        try {
            watch.Enter(WebViewRebuildStep.CreateView);
            newView = surface.CreateAndAttachNew();
        } catch (Exception exception) {
            // 新控制項建立失敗時保留舊控制項；提示登錄尚未被強制登出，舊控制項內的對話框仍可使用。
            LogCreateFailed(exception);
            watch.Enter(WebViewRebuildStep.RemoveHalfBuilt);
            TryRemoveHalfBuilt();
            return;
        }

        // 注意：建立新控制項與強制登出提示之間不得有 await。新控制項需要 UI 執行緒處理訊息才會初始化，
        // 在此之前同步完成強制登出，新控制項內的 PromptBridge 就不可能先登錄而被誤登出。
        watch.Enter(WebViewRebuildStep.CollapseOldView);
        surface.Collapse(old);
        watch.Enter(WebViewRebuildStep.DetachPrompts);
        surface.DetachPrompts();

        // 路由還原與舊控制項的釋放並行：舊控制項的釋放可能一直等到逾時，不等它完成才還原，使用者就不會停在新控制項的首頁。
        // 還原只對新控制項派送，與已隱藏的舊控制項互不影響。
        Task<bool>? restoreTask = null;
        if (route is not null) {
            watch.Enter(WebViewRebuildStep.StartRouteRestore);
            restoreTask = restorer.RestoreAsync(
                route,
                work => surface.TryDispatchAsync(newView, work),
                () => surface.IsTargetValid(newView)
            );
        }

        bool restored = true;
        try {
            await releaser.ReleaseAsync(
                () => {
                    watch.CaptureEnvironment();
                    watch.Enter(WebViewRebuildStep.DisposeOldView);
                    ValueTask disposal = surface.DisposeAsync(old);
                    watch.Enter(WebViewRebuildStep.WaitForRelease);
                    return disposal;
                },
                () => {
                    watch.Enter(WebViewRebuildStep.ForceDisposeOldView);
                    return surface.ForceDispose(old);
                },
                () => {
                    watch.Enter(WebViewRebuildStep.RemoveOldView);
                    surface.Remove(old);
                }
            );
        } finally {
            if (restoreTask is not null) {
                watch.Enter(WebViewRebuildStep.WaitRouteRestore);
                restored = await restoreTask;
            }
        }

        if (!restored) {
            LogRouteNotRestored(route!);
        }

        LogCompleted(string.Join(", ", reasons), timeProvider.GetElapsedTime(start).TotalMilliseconds);
    }

    private async Task<string?> CaptureRouteAsync(TView old) {
        try {
            string? raw = await surface.CaptureRouteAsync(old).WaitAsync(RouteCaptureTimeout, timeProvider);
            return WebViewRoute.Normalize(raw);
        } catch (Exception exception) {
            // 路由取不到不影響重建，重建後停在首頁。
            LogCaptureFailed(exception);
            return null;
        }
    }

    private void TryRemoveHalfBuilt() {
        try {
            surface.RemoveHalfBuilt();
        } catch (Exception exception) {
            LogRemoveHalfBuiltFailed(exception);
        }
    }

    [LoggerMessage(EventId = 4111, Level = LogLevel.Information, Message = "已擷取重建前的路由：{Route}")]
    private partial void LogRouteCaptured(string route);

    [LoggerMessage(EventId = 4117, Level = LogLevel.Information, Message = "重建前視窗已關閉或宿主已釋放，放棄重建。")]
    private partial void LogAbortedBeforeCreate();

    [LoggerMessage(EventId = 4112, Level = LogLevel.Error, Message = "建立新的 WebView 控制項失敗，保留舊控制項。")]
    private partial void LogCreateFailed(Exception exception);

    [LoggerMessage(EventId = 4113, Level = LogLevel.Warning, Message = "擷取重建前的路由失敗，視為沒有路由。")]
    private partial void LogCaptureFailed(Exception exception);

    [LoggerMessage(EventId = 4114, Level = LogLevel.Warning, Message = "移除建立到一半的控制項時擲出例外。")]
    private partial void LogRemoveHalfBuiltFailed(Exception exception);

    [LoggerMessage(EventId = 4115, Level = LogLevel.Information, Message = "重建後沒有還原到原本的路由：{Route}")]
    private partial void LogRouteNotRestored(string route);

    [LoggerMessage(EventId = 4116, Level = LogLevel.Information, Message = "WebView 重建完成，原因：{Reasons}，耗時 {Milliseconds} 毫秒。")]
    private partial void LogCompleted(string reasons, double milliseconds);
}
