using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 WPF <c>Clipboard</c> 實作 <see cref="IClipboardService" />，剪貼簿被其他程式占用時自動重試。
/// </summary>
/// <remarks>
/// <para>
/// 重試策略：只重試 OLE 剪貼簿的暫時性錯誤（無法開啟、清空、設定、關閉），最多 <see cref="WpfClipboardOptions.MaxAttempts" /> 次嘗試
/// （預設 5 次），兩次之間固定等待 <see cref="WpfClipboardOptions.RetryDelay" />（預設 100 毫秒）。其他失敗不重試，記錄後回傳失敗。
/// </para>
/// <para>
/// 每次嘗試各自切到 UI 執行緒執行，等待在 UI 執行緒之外進行，因此重試期間 UI 不被阻塞。失敗與重試用盡不擲例外，
/// 以回傳值表示；權杖在嘗試之前或等待期間被取消時擲出 <see cref="OperationCanceledException" />。
/// </para>
/// </remarks>
public sealed partial class WpfClipboardService : IClipboardService {
    private readonly IUiAsyncDispatcher dispatcher;
    private readonly IClipboardAccessor accessor;
    private readonly TimeProvider timeProvider;
    private readonly int maxAttempts;
    private readonly TimeSpan retryDelay;
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 <see cref="WpfClipboardService" /> 類別的新執行個體。
    /// </summary>
    /// <param name="options">重試選項；未傳入時使用預設值。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="WpfClipboardOptions.MaxAttempts" /> 小於 1，或 <see cref="WpfClipboardOptions.RetryDelay" /> 為負或超過約 49.7 天。</exception>
    public WpfClipboardService(WpfClipboardOptions? options = null, ILogger<WpfClipboardService>? logger = null)
        : this(new WpfUiAsyncDispatcher(), new WpfClipboardAccessor(), TimeProvider.System, options, logger) {
    }

    internal WpfClipboardService(
        IUiAsyncDispatcher dispatcher,
        IClipboardAccessor accessor,
        TimeProvider timeProvider,
        WpfClipboardOptions? options = null,
        ILogger<WpfClipboardService>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(accessor);
        ArgumentNullException.ThrowIfNull(timeProvider);

        options ??= new WpfClipboardOptions();
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxAttempts, 1, nameof(options));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.RetryDelay, TimeSpan.Zero, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.RetryDelay, TimerLimits.Max, nameof(options));

        this.dispatcher = dispatcher;
        this.accessor = accessor;
        this.timeProvider = timeProvider;
        maxAttempts = options.MaxAttempts;
        retryDelay = options.RetryDelay;
        this.logger = logger ?? NullLogger<WpfClipboardService>.Instance;
    }

    /// <inheritdoc />
    public Task<bool> TrySetTextAsync(string text, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(text);

        return SetTextCoreAsync(text, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string?> TryGetTextAsync(CancellationToken cancellationToken = default) {
        ClipboardOutcome<string?> outcome = await RunWithRetryAsync<string?>(
            () => accessor.ContainsText() ? accessor.GetText() : null,
            cancellationToken
        ).ConfigureAwait(false);

        return outcome.Succeeded ? outcome.Value : null;
    }

    private async Task<bool> SetTextCoreAsync(string text, CancellationToken cancellationToken) {
        ClipboardOutcome<bool> outcome = await RunWithRetryAsync(
            () => {
                accessor.SetText(text);
                return true;
            },
            cancellationToken
        ).ConfigureAwait(false);

        return outcome.Succeeded;
    }

    private async Task<ClipboardOutcome<T>> RunWithRetryAsync<T>(Func<T> operation, CancellationToken cancellationToken) {
        for (int attempt = 1; ; attempt++) {
            cancellationToken.ThrowIfCancellationRequested();

            // 剪貼簿例外在 UI 執行緒的委派內攔下；切換執行緒本身的失敗（例如 Application 不存在）屬生命週期錯誤，照常擲出。
            ClipboardOutcome<T> outcome;
            try {
                outcome = await dispatcher.InvokeAsync(() => {
                    try {
                        return new ClipboardOutcome<T>(true, operation(), null);
                    } catch (Exception exception) {
                        return new ClipboardOutcome<T>(false, default, exception);
                    }
                }).ConfigureAwait(false);
            } catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested) {
                // Dispatcher 關閉時，排入而尚未執行的委派會被中止；取消不是呼叫端的權杖造成的，
                // 依契約以回傳值表示失敗，不擲例外。
                LogFailed(exception);
                return new ClipboardOutcome<T>(false, default, exception);
            }

            if (outcome.Succeeded) {
                return outcome;
            }

            Exception failure = outcome.Failure!;
            if (!ClipboardRetryPolicy.IsTransient(failure) || attempt >= maxAttempts) {
                LogFailed(failure);
                return outcome;
            }

            LogRetrying(attempt);
            await Task.Delay(retryDelay, timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    [LoggerMessage(EventId = 4831, Level = LogLevel.Debug, Message = "剪貼簿暫時無法使用，等待重試（第 {Attempt} 次嘗試失敗）。")]
    private partial void LogRetrying(int attempt);

    [LoggerMessage(EventId = 4832, Level = LogLevel.Warning, Message = "剪貼簿操作失敗，重試用盡或發生不可重試的失敗。")]
    private partial void LogFailed(Exception exception);

    private readonly record struct ClipboardOutcome<T>(bool Succeeded, T? Value, Exception? Failure);
}
