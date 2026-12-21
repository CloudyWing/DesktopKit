using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 在 WebView 重建後把新控制項導回重建前的路由。整段還原有單一絕對期限，期限用盡只記錄不擲出。
/// </summary>
/// <remarks>
/// 新控制項的 renderer 尚未就緒時派送會回傳 <see langword="false" />，需要輪詢；renderer 卡住時派送本身可能永遠不完成，
/// 因此每次派送都有等待上限。逾時後原本的派送仍可能稍後在 renderer 上執行，導覽前會再確認還原尚未結束且目標仍有效，
/// 並以旗標保證同一次還原只導覽一次。
/// </remarks>
internal sealed partial class WebViewRouteRestorer {
    internal const int MaxAttempts = 50;

    internal static readonly TimeSpan RestoreDeadline = TimeSpan.FromSeconds(10);
    internal static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(1);
    internal static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(100);

    private readonly TimeProvider timeProvider;
    private readonly Action<IServiceProvider, string> navigate;
    private readonly ILogger logger;

    internal WebViewRouteRestorer(
        TimeProvider timeProvider,
        ILogger logger,
        Action<IServiceProvider, string>? navigate = null
    ) {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        this.timeProvider = timeProvider;
        this.logger = logger;
        this.navigate = navigate ?? NavigateWithNavigationManager;
    }

    /// <summary>
    /// 反覆派送導覽工作到新控制項，直到成功、目標失效、用完次數或超過期限。
    /// </summary>
    /// <param name="route">要還原的 base 相對路由。</param>
    /// <param name="dispatchAsync">把工作派送到新控制項 renderer 的函式，控制項尚未就緒時回傳 <see langword="false" />。</param>
    /// <param name="isTargetValid">回傳目標控制項是否仍有效（仍是目前控制項且視窗未關閉）。</param>
    /// <returns>已導覽時為 <see langword="true" />；用完次數、超過期限、派送失敗或目標失效時為 <see langword="false" />。</returns>
    internal async Task<bool> RestoreAsync(
        string route,
        Func<Action<IServiceProvider>, Task<bool>> dispatchAsync,
        Func<bool> isTargetValid
    ) {
        ArgumentException.ThrowIfNullOrEmpty(route);
        ArgumentNullException.ThrowIfNull(dispatchAsync);
        ArgumentNullException.ThrowIfNull(isTargetValid);

        // 此類別在 UI 執行緒執行，isTargetValid 會存取 WPF 物件，因此 await 不加 ConfigureAwait(false)。
        RestoreState state = new();
        long start = timeProvider.GetTimestamp();
        try {
            for (int attempt = 0; attempt < MaxAttempts; attempt++) {
                // 逾時的派送可能在上一次嘗試之後才執行並完成導覽，視為還原成功。
                if (state.HasNavigated) {
                    return true;
                }

                if (!isTargetValid()) {
                    LogTargetInvalid();
                    return false;
                }

                TimeSpan remaining = RestoreDeadline - timeProvider.GetElapsedTime(start);
                if (remaining <= TimeSpan.Zero) {
                    LogDeadlineExceeded();
                    return false;
                }

                TimeSpan wait = remaining < AttemptTimeout ? remaining : AttemptTimeout;
                Task<bool>? dispatchTask = null;
                try {
                    dispatchTask = dispatchAsync(services => state.TryNavigate(navigate, services, route, isTargetValid));
                    await dispatchTask.WaitAsync(wait, timeProvider);
                } catch (TimeoutException) when (dispatchTask is not null && !dispatchTask.IsCompleted) {
                    // 該次派送逾時視為失敗，間隔後重試；逾時的委派之後仍可能執行，由 RestoreState 防護。
                    ObserveFaultAfterTimeout(dispatchTask);
                } catch (Exception exception) {
                    LogDispatchFailed(exception);
                    return false;
                }

                if (state.HasNavigated) {
                    return true;
                }

                // 重試間隔也受期限約束，確保總時長不超過期限。
                TimeSpan remainingBeforeDelay = RestoreDeadline - timeProvider.GetElapsedTime(start);
                if (remainingBeforeDelay <= TimeSpan.Zero) {
                    LogDeadlineExceeded();
                    return false;
                }

                await Task.Delay(remainingBeforeDelay < RetryInterval ? remainingBeforeDelay : RetryInterval, timeProvider);
            }

            if (state.HasNavigated) {
                return true;
            }

            LogAttemptsExhausted(MaxAttempts.ToString(CultureInfo.InvariantCulture));
            return false;
        } finally {
            state.Finish();
        }
    }

    // 放棄等待的派送之後若才失敗，需要觀察例外並記錄，避免出現未觀察的工作例外。
    private void ObserveFaultAfterTimeout(Task dispatchTask) {
        _ = dispatchTask.ContinueWith(
            completed => LogDispatchFailed(completed.Exception!.GetBaseException()),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
    }

    private static void NavigateWithNavigationManager(IServiceProvider services, string route) {
        services.GetRequiredService<NavigationManager>().NavigateTo(route);
    }

    [LoggerMessage(EventId = 4141, Level = LogLevel.Information, Message = "路由還原已略過，目標控制項已失效。")]
    private partial void LogTargetInvalid();

    [LoggerMessage(EventId = 4142, Level = LogLevel.Warning, Message = "路由還原超過期限。")]
    private partial void LogDeadlineExceeded();

    [LoggerMessage(EventId = 4143, Level = LogLevel.Warning, Message = "路由還原的派送失敗。")]
    private partial void LogDispatchFailed(Exception exception);

    [LoggerMessage(EventId = 4144, Level = LogLevel.Warning, Message = "路由還原用完嘗試次數：{Attempts}")]
    private partial void LogAttemptsExhausted(string attempts);

    /// <summary>
    /// 單次還原專屬的狀態，供逾時後才執行的委派判斷還原是否已結束或已導覽。
    /// 還原迴圈在 UI 執行緒，委派在 renderer 的 Dispatcher，兩者通常不同執行緒，因此旗標以 Volatile 與 Interlocked 存取。
    /// </summary>
    private sealed class RestoreState {
        private int isFinished;

        // 已有一次導覽取得執行權（導覽中或已完成），防止同一次還原導覽兩次；導覽失敗時釋放。
        private int hasStarted;

        // 導覽已成功完成；還原迴圈只以此判定成功，導覽進行中或失敗時不算。
        private int hasNavigated;

        internal bool HasNavigated => Volatile.Read(ref hasNavigated) != 0;

        internal void Finish() {
            Volatile.Write(ref isFinished, 1);
        }

        internal void TryNavigate(
            Action<IServiceProvider, string> navigate,
            IServiceProvider services,
            string route,
            Func<bool> isTargetValid
        ) {
            // 逾時的派送可能在還原結束後才於 renderer 執行，此時不能再導覽。
            if (Volatile.Read(ref isFinished) != 0 || !isTargetValid()) {
                return;
            }

            // 逾時的派送與重試的派送可能先後執行，同一次還原只導覽一次；執行權在導覽前就取得，避免重入時導覽兩次。
            if (Interlocked.Exchange(ref hasStarted, 1) != 0) {
                return;
            }

            try {
                navigate(services, route);
            } catch {
                // 導覽失敗不算還原成功：釋放執行權讓後續的重試可以再導覽，例外交給派送的呼叫端處理。
                Volatile.Write(ref hasStarted, 0);
                throw;
            }

            Volatile.Write(ref hasNavigated, 1);
        }
    }
}
