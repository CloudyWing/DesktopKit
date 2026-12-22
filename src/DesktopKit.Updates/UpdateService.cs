using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 更新服務的預設實作。服務必須註冊為 singleton，WebView 重建後元件重新建立時狀態才會延續。
/// </summary>
internal sealed partial class UpdateService : IUpdateService, IDisposable {
    private readonly IUpdateEngine engine;
    private readonly IUpdateFeedProvider feedProvider;
    private readonly IUpdatePreferenceStore preferenceStore;
    private readonly IUpdateApplyGate gate;
    private readonly IUpdateApplyHook[] hooks;
    private readonly UpdateConfiguration configuration;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<UpdateService> logger;
    private readonly IPackageIdentity? packageIdentity;
    private readonly SemaphoreSlim operationLock = new(1, 1);
    private readonly SemaphoreSlim applyLock = new(1, 1);
    private readonly Lock notifiedLock = new();
    private readonly HashSet<string> notifiedVersions = [];
    private readonly string currentVersion;
    private volatile UpdateState state;
    private volatile bool autoCheckEnabled;
    private volatile bool applyStarted;
    private volatile bool disposed;
    private volatile UpdateDownloadMode downloadMode;
    private UpdateOffer? readyOffer;
    private string? readySourceKey;
    private UpdateOffer? availableOffer;
    private UpdateSourceSelection? availableSelection;
    private CancellationTokenSource? downloadCancellation;
    private int started;
    private ITimer? periodicTimer;

    public UpdateService(
        IUpdateEngine engine,
        IUpdateFeedProvider feedProvider,
        IUpdatePreferenceStore preferenceStore,
        IUpdateApplyGate gate,
        IEnumerable<IUpdateApplyHook> hooks,
        UpdateConfiguration configuration,
        TimeProvider timeProvider,
        ILogger<UpdateService>? logger = null,
        IPackageIdentity? packageIdentity = null
    ) {
        this.engine = engine;
        this.feedProvider = feedProvider;
        this.preferenceStore = preferenceStore;
        this.gate = gate;
        this.hooks = [.. hooks];
        this.configuration = configuration;
        this.timeProvider = timeProvider;
        this.logger = logger ?? NullLogger<UpdateService>.Instance;
        this.packageIdentity = packageIdentity;

        currentVersion = engine.CurrentVersion;
        autoCheckEnabled = LoadAutoCheckPreference();
        downloadMode = LoadDownloadModePreference();
        state = new UpdateState {
            Phase = IsManagedByStore
                ? UpdatePhase.ManagedByStore
                : engine.IsInstalled ? UpdatePhase.Idle : UpdatePhase.NotInstalled,
            CurrentVersion = currentVersion
        };
        gate.AvailabilityChanged += OnGateAvailabilityChanged;
    }

    private enum UpdateTrigger {
        Startup,
        Periodic,
        Manual
    }

    /// <inheritdoc />
    public event EventHandler? StateChanged;

    /// <inheritdoc />
    public event EventHandler<UpdateReadyEventArgs>? UpdateReady;

    /// <inheritdoc />
    public event EventHandler? ApplyAvailabilityChanged;

    /// <inheritdoc />
    public UpdateState State => state;

    /// <inheritdoc />
    public bool IsAutoCheckEnabled => autoCheckEnabled;

    /// <inheritdoc />
    public UpdateDownloadMode DownloadMode => downloadMode;

    /// <summary>
    /// 取得最近一次背景檢查（啟動或定時）的工作，供測試等待。
    /// </summary>
    internal Task BackgroundCheckTask { get; private set; } = Task.CompletedTask;

    // 每次讀取都重新取值、不快取：模擬身分的開關變更後立即生效。
    private bool IsManagedByStore => packageIdentity?.HasIdentity == true;

    /// <inheritdoc />
    public async Task SetAutoCheckEnabledAsync(bool enabled, CancellationToken cancellationToken = default) {
        autoCheckEnabled = enabled;

        try {
            await preferenceStore.SaveAutoCheckEnabledAsync(enabled, cancellationToken).ConfigureAwait(false);
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            throw;
        } catch (Exception exception) {
            LogPreferenceSaveFailed(exception);
        }
    }

    /// <inheritdoc />
    public async Task SetDownloadModeAsync(UpdateDownloadMode mode, CancellationToken cancellationToken = default) {
        if (!Enum.IsDefined(mode)) {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
        }

        downloadMode = mode;
        Raise(StateChanged);

        try {
            await preferenceStore.SaveDownloadModeAsync(mode, cancellationToken).ConfigureAwait(false);
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            throw;
        } catch (Exception exception) {
            LogDownloadModeSaveFailed(exception);
        }
    }

    /// <inheritdoc />
    public void Start() {
        if (Interlocked.Exchange(ref started, 1) == 1) {
            return;
        }

        // MSIX 版由 Microsoft Store 更新，不建立計時器、不排背景檢查。
        if (IsManagedByStore) {
            return;
        }

        DesktopKitUpdateOptions options = configuration.Options;
        if (options.IsPeriodicCheckEnabled) {
            periodicTimer = timeProvider.CreateTimer(
                OnPeriodicTick,
                null,
                options.PeriodicCheckInterval,
                options.PeriodicCheckInterval
            );
        }

        BackgroundCheckTask = Task.Run(() => RunBackgroundCheckAsync(UpdateTrigger.Startup));
    }

    /// <inheritdoc />
    public Task<UpdateState> CheckAsync(CancellationToken cancellationToken = default) {
        return RunCheckAsync(UpdateTrigger.Manual, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<UpdateState> DownloadAsync(CancellationToken cancellationToken = default) {
        if (!operationLock.Wait(0, CancellationToken.None)) {
            return state;
        }

        try {
            UpdateState current = state;
            UpdateOffer? offer = availableOffer;
            UpdateSourceSelection? selection = availableSelection;
            if (IsManagedByStore || current.Phase != UpdatePhase.Available || offer is null || selection is null) {
                return state;
            }

            // 檢查之後來源可能已更換，下載前重新解析，避免從舊來源下載。
            UpdateSourceResolution resolution = ResolveSource().Resolution;
            if (resolution.Selection?.Key != selection.Key) {
                availableOffer = null;
                availableSelection = null;
                SetState(new UpdateState {
                    Phase = UpdatePhase.Failed,
                    CurrentVersion = currentVersion,
                    FailureReason = resolution.Selection is null ? resolution.FailureReason : UpdateMessages.SourceChanged,
                    FailureKind = UpdateFailureKind.Download
                });
                return state;
            }

            await DownloadCoreAsync(offer, selection, current, cancellationToken).ConfigureAwait(false);
            return state;
        } finally {
            operationLock.Release();
        }
    }

    /// <inheritdoc />
    public bool CancelDownload() {
        CancellationTokenSource? cancellation = Volatile.Read(ref downloadCancellation);
        if (cancellation is null) {
            return false;
        }

        try {
            cancellation.Cancel();
            return true;
        } catch (ObjectDisposedException) {
            return false;
        }
    }

    /// <inheritdoc />
    public bool DismissAvailableUpdate() {
        // 下載或檢查進行中時持有 operationLock，此時不略過，避免與進行中的作業互相覆寫狀態。
        if (!operationLock.Wait(0, CancellationToken.None)) {
            return false;
        }

        try {
            if (state.Phase != UpdatePhase.Available) {
                return false;
            }

            availableOffer = null;
            availableSelection = null;
            SetState(new UpdateState { Phase = UpdatePhase.UpToDate, CurrentVersion = currentVersion });
            return true;
        } finally {
            operationLock.Release();
        }
    }

    /// <inheritdoc />
    public UpdateApplyAvailability GetApplyAvailability() {
        return state.Phase == UpdatePhase.Ready
            ? gate.GetAvailability()
            : new UpdateApplyAvailability { CanApply = false };
    }

    /// <inheritdoc />
    public async Task<UpdateApplyResult> ApplyAndRestartAsync(CancellationToken cancellationToken = default) {
        if (!operationLock.Wait(0, CancellationToken.None)) {
            return new UpdateApplyResult { Status = UpdateApplyStatus.NotReady };
        }

        // 與關閉時套用互斥，避免兩條路徑對 Velopack updater 重複啟動。
        if (!applyLock.Wait(0, CancellationToken.None)) {
            operationLock.Release();
            return new UpdateApplyResult { Status = UpdateApplyStatus.NotReady };
        }

        IAsyncDisposable? lease = null;
        try {
            UpdateState ready = state;
            UpdateOffer? offer = readyOffer;
            if (IsManagedByStore || ready.Phase != UpdatePhase.Ready || offer is null) {
                return new UpdateApplyResult { Status = UpdateApplyStatus.NotReady };
            }

            UpdateApplyResult? sourceFailure = CheckReadySource();
            if (sourceFailure is not null) {
                return sourceFailure;
            }

            SetState(ready with { Phase = UpdatePhase.Applying });

            using CancellationTokenSource timeout = new(configuration.Options.ApplyGateTimeout, timeProvider);
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

            UpdateApplyGateResult gateResult;
            try {
                gateResult = await gate.EnterAsync(linked.Token).ConfigureAwait(false);
            } catch (OperationCanceledException) {
                SetState(ready);
                return cancellationToken.IsCancellationRequested
                    ? new UpdateApplyResult { Status = UpdateApplyStatus.Cancelled }
                    : new UpdateApplyResult { Status = UpdateApplyStatus.TimedOut, Reason = UpdateMessages.ApplyTimedOut };
            } catch (Exception exception) {
                LogGateFailed(exception);
                SetState(ready);
                return new UpdateApplyResult { Status = UpdateApplyStatus.Failed, Reason = UpdateMessages.ApplyFailed };
            }

            lease = gateResult.Lease;
            if (!gateResult.IsGranted) {
                SetState(ready);
                return new UpdateApplyResult { Status = UpdateApplyStatus.Blocked, Reason = gateResult.DeniedReason };
            }

            // 閘門可能等待很久，期間來源可能已更換，執行 Hook 之前再核對一次。
            sourceFailure = RecheckSourceWhileApplying(ready);
            if (sourceFailure is not null) {
                return sourceFailure;
            }

            UpdateApplyResult? hookFailure = await RunHooksAsync(cancellationToken).ConfigureAwait(false);
            if (hookFailure is not null) {
                SetState(ready);
                return hookFailure;
            }

            // Hook 執行期間來源也可能更換，交給引擎之前再核對一次。
            sourceFailure = RecheckSourceWhileApplying(ready);
            if (sourceFailure is not null) {
                return sourceFailure;
            }

            try {
                engine.ApplyAndRestart(offer);
            } catch (Exception exception) {
                LogApplyFailed(exception);
                SetState(ready);
                return new UpdateApplyResult { Status = UpdateApplyStatus.Failed, Reason = UpdateMessages.ApplyFailed };
            }

            // 實際的 Velopack 引擎在這裡會結束處理序。只有模擬引擎會回到這裡，狀態回到 Ready 讓示範可重複操作。
            applyStarted = true;
            SetState(ready);
            return new UpdateApplyResult { Status = UpdateApplyStatus.Started };
        } finally {
            try {
                if (lease is not null) {
                    await lease.DisposeAsync().ConfigureAwait(false);
                }
            } catch (Exception exception) {
                LogLeaseReleaseFailed(exception);
            } finally {
                applyLock.Release();
                operationLock.Release();
            }
        }
    }

    private UpdateApplyResult? RecheckSourceWhileApplying(UpdateState ready) {
        UpdateApplyResult? failure = CheckReadySource();
        // 提供者失敗時就緒資料仍保留，需由 Applying 還原；來源改變時狀態已轉為 Idle。
        if (failure?.Status == UpdateApplyStatus.Failed) {
            SetState(ready);
        }

        return failure;
    }

    private UpdateApplyResult? CheckReadySource() {
        // 回傳 null 代表目前來源與就緒資料的來源相同。來源改變或無效時清除就緒資料並轉為 Idle；
        // 提供者失敗時無法判定來源是否改變，保留就緒資料，狀態由呼叫端處理。
        SourceResolveOutcome outcome = ResolveSource();
        if (outcome.FeedProviderFailed) {
            return new UpdateApplyResult {
                Status = UpdateApplyStatus.Failed,
                Reason = UpdateMessages.FeedProviderFailed
            };
        }

        if (outcome.Resolution.Selection is { } selection && selection.Key == readySourceKey) {
            return null;
        }

        readyOffer = null;
        readySourceKey = null;
        SetState(new UpdateState { Phase = UpdatePhase.Idle, CurrentVersion = currentVersion });
        return CreateSourceChangedResult();
    }

    private static UpdateApplyResult CreateSourceChangedResult() {
        return new UpdateApplyResult {
            Status = UpdateApplyStatus.SourceChanged,
            Reason = UpdateMessages.SourceChanged
        };
    }

    /// <inheritdoc />
    public Task<UpdateApplyResult> ApplyOnExitAsync(CancellationToken cancellationToken = default) {
        // 在執行緒集區執行，Hook 與閘門內沒有使用 ConfigureAwait(false) 的 await 也不會回到呼叫端的同步內容，
        // 呼叫端（例如 WPF 的 OnExit）因此可以同步等待而不會死結。
        return Task.Run(() => ApplyOnExitCoreAsync(cancellationToken), CancellationToken.None);
    }

    private async Task<UpdateApplyResult> ApplyOnExitCoreAsync(CancellationToken cancellationToken) {
        if (!applyLock.Wait(0, CancellationToken.None)) {
            // 套用或關閉時套用已在進行，不重複啟動 updater。
            return new UpdateApplyResult { Status = UpdateApplyStatus.Skipped };
        }

        try {
            UpdateOffer? offer;
            string sourceKey;
            try {
                offer = state.Phase == UpdatePhase.Ready ? readyOffer : null;
                // 這裡只持有 applyLock，只讀取就緒資料，不清除。
                string? offerSourceKey = readySourceKey;

                if (!configuration.Options.ApplyUpdateOnExit
                    || IsManagedByStore
                    || !engine.IsInstalled
                    || applyStarted
                    || (offer is null && !engine.HasPendingUpdate)) {
                    return new UpdateApplyResult { Status = UpdateApplyStatus.Skipped };
                }

                SourceResolveOutcome outcome = ResolveSource();
                if (outcome.FeedProviderFailed) {
                    return new UpdateApplyResult {
                        Status = UpdateApplyStatus.Failed,
                        Reason = UpdateMessages.FeedProviderFailed
                    };
                }

                if (outcome.Resolution.Selection is not { } selection) {
                    return offer is null
                        ? new UpdateApplyResult { Status = UpdateApplyStatus.Skipped }
                        : CreateSourceChangedResult();
                }

                if (offer is not null && selection.Key != offerSourceKey) {
                    return CreateSourceChangedResult();
                }

                // 磁碟上留下的套件可能來自其他來源，能確認來源的引擎只套用確認過的那一個。
                if (offer is null && engine is IPackageOriginVerifier verifier) {
                    offer = verifier.FindPendingOffer(selection);
                    if (offer is null) {
                        return new UpdateApplyResult { Status = UpdateApplyStatus.Skipped };
                    }
                }

                sourceKey = selection.Key;
                UpdateApplyAvailability availability = gate.GetAvailability();
                if (!availability.CanApply) {
                    return new UpdateApplyResult { Status = UpdateApplyStatus.Blocked, Reason = availability.Reason };
                }
            } catch (Exception exception) {
                LogApplyFailed(exception);
                return new UpdateApplyResult { Status = UpdateApplyStatus.Failed, Reason = UpdateMessages.ApplyFailed };
            }

            UpdateApplyResult? hookFailure = await RunHooksAsync(cancellationToken).ConfigureAwait(false);
            if (hookFailure is not null) {
                return hookFailure;
            }

            // Hook 執行期間來源可能更換，交給引擎之前再核對一次。
            SourceResolveOutcome current = ResolveSource();
            if (current.FeedProviderFailed) {
                return new UpdateApplyResult { Status = UpdateApplyStatus.Failed, Reason = UpdateMessages.FeedProviderFailed };
            }

            if (current.Resolution.Selection?.Key != sourceKey) {
                return CreateSourceChangedResult();
            }

            try {
                engine.ApplyOnExit(offer);
            } catch (Exception exception) {
                LogApplyFailed(exception);
                return new UpdateApplyResult { Status = UpdateApplyStatus.Failed, Reason = UpdateMessages.ApplyFailed };
            }

            applyStarted = true;
            return new UpdateApplyResult { Status = UpdateApplyStatus.Started };
        } finally {
            applyLock.Release();
        }
    }

    public void Dispose() {
        // 先標記已釋放並停止計時器；不釋放 SemaphoreSlim，進行中的作業與已排入的計時器回呼收尾時仍可安全釋放鎖。
        disposed = true;
        gate.AvailabilityChanged -= OnGateAvailabilityChanged;
        periodicTimer?.Dispose();

        // 取消進行中的下載；下載方法結束時才釋放該權杖，這裡只切斷欄位的參考。
        CancellationTokenSource? cancellation = Interlocked.Exchange(ref downloadCancellation, null);
        try {
            cancellation?.Cancel();
        } catch (ObjectDisposedException) {
            // 下載已結束並釋放權杖。
        }
    }

    private async Task<UpdateState> RunCheckAsync(UpdateTrigger trigger, CancellationToken cancellationToken) {
        if (!operationLock.Wait(0, CancellationToken.None)) {
            return state;
        }

        try {
            // MSIX 版不呼叫更新來源，狀態維持由 Microsoft Store 更新。
            if (IsManagedByStore) {
                SetState(new UpdateState { Phase = UpdatePhase.ManagedByStore, CurrentVersion = currentVersion });
                return state;
            }

            if (trigger != UpdateTrigger.Manual && !autoCheckEnabled) {
                return state;
            }

            if (!engine.IsInstalled) {
                SetState(new UpdateState { Phase = UpdatePhase.NotInstalled, CurrentVersion = currentVersion });
                return state;
            }

            UpdateSourceResolution resolution = ResolveSource().Resolution;
            if (resolution.Selection is not { } selection) {
                readyOffer = null;
                readySourceKey = null;
                SetState(new UpdateState {
                    Phase = UpdatePhase.Failed,
                    CurrentVersion = currentVersion,
                    FailureReason = resolution.FailureReason,
                    FailureKind = UpdateFailureKind.Check
                });
                return state;
            }

            UpdateState previous = state;
            // 舊來源下載的更新不可再套用；previous 一併換掉，使之後的取消與失敗路徑不會還原舊的 Ready。
            if (previous.Phase == UpdatePhase.Ready && selection.Key != readySourceKey) {
                readyOffer = null;
                readySourceKey = null;
                previous = new UpdateState { Phase = UpdatePhase.Idle, CurrentVersion = currentVersion };
            }

            // 舊來源的新版資訊同樣不可在取消後還原，下載失敗的狀態也帶有新版資訊。
            if (previous.AvailableVersion is not null
                && previous.Phase is UpdatePhase.Available or UpdatePhase.Failed
                && selection.Key != availableSelection?.Key
            ) {
                availableOffer = null;
                availableSelection = null;
                previous = new UpdateState { Phase = UpdatePhase.Idle, CurrentVersion = currentVersion };
            }

            SetState(new UpdateState { Phase = UpdatePhase.Checking, CurrentVersion = currentVersion });

            UpdateOffer? offer;
            try {
                offer = await engine.CheckAsync(selection, cancellationToken).ConfigureAwait(false);
                if (offer is not null && string.IsNullOrWhiteSpace(offer.Version)) {
                    throw new InvalidOperationException("The update source returned an offer without a version.");
                }
            } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                SetState(RevalidateReady(previous, selection));
                throw;
            } catch (Exception exception) {
                LogCheckFailed(exception);
                previous = RevalidateReady(previous, selection);
                SetState(previous.Phase == UpdatePhase.Ready
                    ? previous
                    : new UpdateState {
                        Phase = UpdatePhase.Failed,
                        CurrentVersion = currentVersion,
                        FailureReason = UpdateMessages.CheckFailed,
                        FailureKind = UpdateFailureKind.Check
                    });
                return state;
            }

            bool wasReady = previous.Phase == UpdatePhase.Ready;
            // 能核對套件的引擎回報未下載完成時，就緒版本的套件已失效，需重新下載。
            bool keepsReady = wasReady
                && offer is not null
                && offer.Version == previous.AvailableVersion
                && (engine is not IPackageOriginVerifier || offer.IsDownloaded);
            if (offer is null || keepsReady) {
                availableOffer = null;
                availableSelection = null;
                if (offer is null) {
                    previous = RevalidateReady(previous, selection);
                }

                SetState(previous.Phase == UpdatePhase.Ready ? previous : new UpdateState {
                    Phase = UpdatePhase.UpToDate,
                    CurrentVersion = currentVersion
                });
                return state;
            }

            if (wasReady) {
                previous = RevalidateReady(previous, selection);
            }

            // 手動模式停在 Available 等使用者決定，自動模式接著下載；已下載完成的版本直接進入就緒狀態（引擎略過傳輸）。
            availableOffer = offer;
            availableSelection = selection;
            SetState(new UpdateState {
                Phase = UpdatePhase.Available,
                CurrentVersion = currentVersion,
                AvailableVersion = offer.Version,
                ReleaseNotes = offer.ReleaseNotes
            });
            // 檢查期間服務已釋放時不再啟動下載，Dispose 無法取消在釋放之後才建立的下載。
            if ((downloadMode == UpdateDownloadMode.Automatic || offer.IsDownloaded) && !disposed) {
                await DownloadCoreAsync(offer, selection, previous, cancellationToken).ConfigureAwait(false);
            }

            return state;
        } finally {
            operationLock.Release();
        }
    }

    /// <summary>
    /// 還原就緒狀態之前確認就緒版本的套件仍可套用；失效時清除就緒資料並回傳閒置狀態。無法核對套件的引擎原樣回傳。
    /// </summary>
    private UpdateState RevalidateReady(UpdateState previous, UpdateSourceSelection selection) {
        if (previous.Phase != UpdatePhase.Ready || engine is not IPackageOriginVerifier verifier) {
            return previous;
        }

        try {
            if (verifier.FindPendingOffer(selection)?.Version == previous.AvailableVersion) {
                return previous;
            }
        } catch (Exception exception) {
            LogCheckFailed(exception);
        }

        readyOffer = null;
        readySourceKey = null;
        return new UpdateState { Phase = UpdatePhase.Idle, CurrentVersion = currentVersion };
    }

    private async Task DownloadCoreAsync(
        UpdateOffer offer,
        UpdateSourceSelection selection,
        UpdateState previous,
        CancellationToken cancellationToken
    ) {
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Interlocked.Exchange(ref downloadCancellation, cancellation);

        try {
            // 寫入欄位之後再檢查旗標：Dispose 若沒看到這個權杖，這裡一定看得到已釋放的旗標。
            if (disposed) {
                return;
            }

            SetState(new UpdateState {
                Phase = UpdatePhase.Downloading,
                CurrentVersion = currentVersion,
                AvailableVersion = offer.Version,
                ReleaseNotes = offer.ReleaseNotes
            });

            InlineProgress progress = new(percent => {
                if (cancellation.IsCancellationRequested) {
                    return;
                }

                SetState(new UpdateState {
                    Phase = UpdatePhase.Downloading,
                    CurrentVersion = currentVersion,
                    AvailableVersion = offer.Version,
                    DownloadPercent = Math.Clamp(percent, 0, 100),
                    ReleaseNotes = offer.ReleaseNotes
                });
            });

            try {
                await engine.DownloadAsync(offer, progress, cancellation.Token).ConfigureAwait(false);
            } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                ReleaseDownloadCancellation(cancellation);
                // Velopack 取消下載時仍會清除其他套件，原本的就緒套件可能已不存在。
                // 原本為可用狀態時，之後按下載取得的是這次的新版，還原的內容必須一致。
                SetState(previous.Phase == UpdatePhase.Available
                    ? new UpdateState {
                        Phase = UpdatePhase.Available,
                        CurrentVersion = currentVersion,
                        AvailableVersion = offer.Version,
                        ReleaseNotes = offer.ReleaseNotes
                    }
                    : RevalidateReady(previous, selection));
                throw;
            } catch (OperationCanceledException) when (cancellation.IsCancellationRequested) {
                // 使用者以 CancelDownload 取消：保留新版資訊回到可用狀態，之後可再按下載。
                ReleaseDownloadCancellation(cancellation);
                if (!disposed) {
                    SetState(new UpdateState {
                        Phase = UpdatePhase.Available,
                        CurrentVersion = currentVersion,
                        AvailableVersion = offer.Version,
                        ReleaseNotes = offer.ReleaseNotes
                    });
                }

                return;
            } catch (Exception exception) {
                ReleaseDownloadCancellation(cancellation);
                LogDownloadFailed(exception);
                SetState(new UpdateState {
                    Phase = UpdatePhase.Failed,
                    CurrentVersion = currentVersion,
                    AvailableVersion = offer.Version,
                    FailureReason = UpdateMessages.DownloadFailed,
                    FailureKind = UpdateFailureKind.Download
                });
                return;
            }

            ReleaseDownloadCancellation(cancellation);
            readyOffer = offer;
            readySourceKey = selection.Key;
            availableOffer = null;
            availableSelection = null;
            SetState(new UpdateState {
                Phase = UpdatePhase.Ready,
                CurrentVersion = currentVersion,
                AvailableVersion = offer.Version,
                DownloadPercent = 100,
                ReleaseNotes = offer.ReleaseNotes
            });
            RaiseUpdateReadyOnce(offer.Version);
        } finally {
            ReleaseDownloadCancellation(cancellation);
        }
    }

    private void ReleaseDownloadCancellation(CancellationTokenSource cancellation) {
        Interlocked.CompareExchange(ref downloadCancellation, null, cancellation);
    }

    private async Task RunBackgroundCheckAsync(UpdateTrigger trigger) {
        if (disposed) {
            return;
        }

        try {
            await RunCheckAsync(trigger, CancellationToken.None).ConfigureAwait(false);
        } catch (Exception exception) when (!disposed) {
            LogBackgroundCheckFailed(exception);
        } catch (Exception) {
            // 服務已釋放，關閉階段的例外不需要記錄。
        }
    }

    private void OnPeriodicTick(object? timerState) {
        if (disposed) {
            return;
        }

        BackgroundCheckTask = RunBackgroundCheckAsync(UpdateTrigger.Periodic);
    }

    private SourceResolveOutcome ResolveSource() {
        string? customFeedUrl;
        try {
            customFeedUrl = feedProvider.GetCustomFeedUrl();
        } catch (Exception exception) {
            LogFeedProviderFailed(exception);
            return new SourceResolveOutcome(UpdateSourceResolution.Failure(UpdateMessages.FeedProviderFailed), true);
        }

        return new SourceResolveOutcome(
            UpdateSourceResolver.Resolve(configuration.GitHubRepositoryUrl, customFeedUrl),
            false
        );
    }

    private async Task<UpdateApplyResult?> RunHooksAsync(CancellationToken cancellationToken) {
        foreach (IUpdateApplyHook hook in hooks) {
            UpdateHookResult result;
            try {
                result = await hook.BeforeApplyAsync(cancellationToken).ConfigureAwait(false);
            } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                return new UpdateApplyResult { Status = UpdateApplyStatus.Cancelled };
            } catch (Exception exception) {
                LogHookFailed(exception);
                return new UpdateApplyResult {
                    Status = UpdateApplyStatus.HookFailed,
                    Reason = UpdateMessages.HookFailed
                };
            }

            if (!result.IsSuccess) {
                return new UpdateApplyResult {
                    Status = UpdateApplyStatus.HookFailed,
                    Reason = result.FailureReason ?? UpdateMessages.HookFailed
                };
            }
        }

        return null;
    }

    private bool LoadAutoCheckPreference() {
        try {
            return preferenceStore.LoadAutoCheckEnabled();
        } catch (Exception exception) {
            LogPreferenceLoadFailed(exception);
            return true;
        }
    }

    private UpdateDownloadMode LoadDownloadModePreference() {
        UpdateDownloadMode fallback = configuration.Options.DefaultDownloadMode;
        try {
            UpdateDownloadMode? stored = preferenceStore.LoadDownloadMode();
            return stored is { } mode && Enum.IsDefined(mode) ? mode : fallback;
        } catch (Exception exception) {
            LogDownloadModeLoadFailed(exception);
            return fallback;
        }
    }

    private void SetState(UpdateState next) {
        state = next;
        Raise(StateChanged);
        Raise(ApplyAvailabilityChanged);
    }

    private void RaiseUpdateReadyOnce(string version) {
        lock (notifiedLock) {
            if (!notifiedVersions.Add(version)) {
                return;
            }
        }

        EventHandler<UpdateReadyEventArgs>? handler = UpdateReady;
        if (handler is null) {
            return;
        }

        UpdateReadyEventArgs args = new(version);
        foreach (Delegate item in handler.GetInvocationList()) {
            try {
                ((EventHandler<UpdateReadyEventArgs>)item)(this, args);
            } catch (Exception exception) {
                LogHandlerFailed(exception);
            }
        }
    }

    private void Raise(EventHandler? handler) {
        if (handler is null) {
            return;
        }

        foreach (Delegate item in handler.GetInvocationList()) {
            try {
                ((EventHandler)item)(this, EventArgs.Empty);
            } catch (Exception exception) {
                LogHandlerFailed(exception);
            }
        }
    }

    private void OnGateAvailabilityChanged(object? sender, EventArgs e) {
        Raise(ApplyAvailabilityChanged);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "檢查更新失敗。")]
    private partial void LogCheckFailed(Exception exception);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "下載更新失敗。")]
    private partial void LogDownloadFailed(Exception exception);

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "套用前的準備作業擲出例外。")]
    private partial void LogHookFailed(Exception exception);

    [LoggerMessage(EventId = 4, Level = LogLevel.Warning, Message = "套用更新失敗。")]
    private partial void LogApplyFailed(Exception exception);

    [LoggerMessage(EventId = 5, Level = LogLevel.Warning, Message = "套用閘門擲出例外。")]
    private partial void LogGateFailed(Exception exception);

    [LoggerMessage(EventId = 6, Level = LogLevel.Warning, Message = "事件處理常式擲出例外。")]
    private partial void LogHandlerFailed(Exception exception);

    [LoggerMessage(EventId = 7, Level = LogLevel.Warning, Message = "儲存自動檢查偏好失敗。")]
    private partial void LogPreferenceSaveFailed(Exception exception);

    [LoggerMessage(EventId = 8, Level = LogLevel.Warning, Message = "讀取自動檢查偏好失敗，改用預設值。")]
    private partial void LogPreferenceLoadFailed(Exception exception);

    [LoggerMessage(EventId = 9, Level = LogLevel.Error, Message = "背景檢查更新發生未預期的錯誤。")]
    private partial void LogBackgroundCheckFailed(Exception exception);

    [LoggerMessage(EventId = 10, Level = LogLevel.Warning, Message = "讀取自訂更新來源失敗。")]
    private partial void LogFeedProviderFailed(Exception exception);

    [LoggerMessage(EventId = 11, Level = LogLevel.Warning, Message = "釋放套用閘門租約失敗。")]
    private partial void LogLeaseReleaseFailed(Exception exception);

    [LoggerMessage(EventId = 12, Level = LogLevel.Warning, Message = "讀取下載方式偏好失敗，改用預設值。")]
    private partial void LogDownloadModeLoadFailed(Exception exception);

    [LoggerMessage(EventId = 13, Level = LogLevel.Warning, Message = "儲存下載方式偏好失敗。")]
    private partial void LogDownloadModeSaveFailed(Exception exception);

    private sealed class InlineProgress : IProgress<int> {
        private readonly Action<int> report;

        public InlineProgress(Action<int> report) {
            this.report = report;
        }

        public void Report(int value) {
            report(value);
        }
    }

    private readonly record struct SourceResolveOutcome(UpdateSourceResolution Resolution, bool FeedProviderFailed);
}
