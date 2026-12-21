using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 管理各 WebView 的 <see cref="IPromptPresenter" /> 登錄，並把通知與對話框轉給作用中的 presenter。
/// </summary>
/// <remarks>
/// 作用中的 presenter 是最後一個仍在登錄的 presenter。presenter 登出、不存在或顯示失敗時，
/// 等待使用者回應的呼叫一律回傳 <see langword="false" />，不向呼叫端擲出例外。
/// </remarks>
internal sealed partial class PromptService : IPromptService, IPromptPresenterRegistry {
    private readonly ILogger<PromptService> logger;
    private readonly Lock gate = new();
    private readonly List<PromptRegistration> registrations = [];

    public PromptService(ILogger<PromptService>? logger = null) {
        this.logger = logger ?? NullLogger<PromptService>.Instance;
    }

    public IDisposable Attach(IPromptPresenter presenter) {
        ArgumentNullException.ThrowIfNull(presenter);

        PromptRegistration registration = new(presenter, Detach);
        lock (gate) {
            registrations.Add(registration);
        }

        return registration;
    }

    public void DetachAll() {
        PromptRegistration[] snapshot;
        lock (gate) {
            snapshot = [.. registrations];
            registrations.Clear();
        }

        // Dispose 內會再呼叫 Detach 移除自己，清單已清空時為無作用；釋放放在鎖外，避免完成 Detached 的後續動作在鎖內執行。
        foreach (PromptRegistration registration in snapshot) {
            registration.Dispose();
        }
    }

    public void Notify(StatusKind kind, string message) {
        ArgumentNullException.ThrowIfNull(message);

        PromptRegistration? registration = GetActiveRegistration();
        if (registration is null) {
            return;
        }

        try {
            registration.Presenter.ShowSnackbar(kind, message);
        } catch (Exception exception) {
            LogPresentFailed(exception);
        }
    }

    public async Task<bool> ShowMessageAsync(string title, string message, MessageOptions? options = null) {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(message);

        string resolvedOkText = string.IsNullOrWhiteSpace(options?.OkText) ? PromptTexts.Confirm : options.OkText;
        return await PresentAsync(presenter => presenter.ShowMessageAsync(title, message, resolvedOkText)).ConfigureAwait(false);
    }

    public async Task<bool> ConfirmAsync(string title, string message, ConfirmOptions? options = null) {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(message);

        string resolvedConfirmText = string.IsNullOrWhiteSpace(options?.ConfirmText) ? PromptTexts.Confirm : options.ConfirmText;
        string resolvedCancelText = string.IsNullOrWhiteSpace(options?.CancelText) ? PromptTexts.Cancel : options.CancelText;
        return await PresentAsync(
            presenter => presenter.ConfirmAsync(title, message, resolvedConfirmText, resolvedCancelText)
        ).ConfigureAwait(false);
    }

    private static void ObserveFault(Task<bool> presented) {
        // 放棄等待的工作之後若才失敗，需要觀察例外，避免出現未觀察的工作例外。
        _ = presented.ContinueWith(
            static task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
    }

    private async Task<bool> PresentAsync(Func<IPromptPresenter, Task<bool>> present) {
        PromptRegistration? registration = GetActiveRegistration();
        if (registration is null) {
            return false;
        }

        Task<bool> presented;
        try {
            presented = present(registration.Presenter);
        } catch (Exception exception) {
            LogPresentFailed(exception);
            return false;
        }

        // presenter 所在的 WebView 被釋放時，對話框不一定會完成結果工作，因此與登出訊號競爭。
        Task completed = await Task.WhenAny(presented, registration.Detached).ConfigureAwait(false);
        if (!ReferenceEquals(completed, presented)) {
            ObserveFault(presented);
            return false;
        }

        try {
            return await presented.ConfigureAwait(false);
        } catch (Exception exception) {
            LogPresentFailed(exception);
            return false;
        }
    }

    private PromptRegistration? GetActiveRegistration() {
        lock (gate) {
            return registrations.Count > 0 ? registrations[^1] : null;
        }
    }

    private void Detach(PromptRegistration registration) {
        lock (gate) {
            registrations.Remove(registration);
        }
    }

    [LoggerMessage(EventId = 2101, Level = LogLevel.Warning, Message = "透過作用中的 presenter 顯示提示失敗。")]
    private partial void LogPresentFailed(Exception exception);

    private sealed class PromptRegistration : IDisposable {
        private readonly Action<PromptRegistration> detach;
        private readonly TaskCompletionSource detached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int disposed;

        public PromptRegistration(IPromptPresenter presenter, Action<PromptRegistration> detach) {
            Presenter = presenter;
            this.detach = detach;
        }

        public IPromptPresenter Presenter { get; }

        public Task Detached => detached.Task;

        public void Dispose() {
            if (Interlocked.Exchange(ref disposed, 1) != 0) {
                return;
            }

            detach(this);
            detached.TrySetResult();
        }
    }
}
