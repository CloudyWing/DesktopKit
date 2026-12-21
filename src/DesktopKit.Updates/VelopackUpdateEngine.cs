using System.Reflection;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 以 Velopack 實作的更新引擎，是本套件唯一直接使用 Velopack 的類別。
/// </summary>
internal sealed class VelopackUpdateEngine : IUpdateEngine {
    // 只用於不需要連線的本機操作（例如關閉時套用），不會對這個位址發出要求。
    private const string PlaceholderFeedUrl = "https://updates.invalid/";

    private readonly Lock sync = new();
    private UpdateManager? manager;
    private string? activeKey;

    /// <inheritdoc />
    public bool IsInstalled => GetLocator()?.CurrentlyInstalledVersion is not null;

    /// <inheritdoc />
    public string CurrentVersion {
        get {
            string? installed = GetLocator()?.CurrentlyInstalledVersion?.ToString();
            return installed ?? GetEntryAssemblyVersion();
        }
    }

    /// <inheritdoc />
    public bool HasPendingUpdate {
        get {
            if (!IsInstalled) {
                return false;
            }

            VelopackAsset? pending = GetManager(null).UpdatePendingRestart;
            return pending is not null;
        }
    }

    /// <inheritdoc />
    public async Task<UpdateOffer?> CheckAsync(UpdateSourceSelection source, CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(source);

        if (!IsInstalled) {
            return null;
        }

        UpdateManager current = GetManager(source);
        UpdateInfo? info = await current.CheckForUpdatesAsync()
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        if (info is null) {
            return null;
        }

        // 上次執行時已下載、尚未重新啟動套用的版本，Velopack 仍會回報為新版本，標記後服務不需要使用者再按一次下載。
        UpdateOffer offer = CreateOffer(info);
        return current.UpdatePendingRestart?.Version.ToString() == offer.Version
            ? offer with { IsDownloaded = true }
            : offer;
    }

    /// <summary>
    /// 由 Velopack 的更新資訊建立 <see cref="UpdateOffer" />，版本說明取自目標版本的 Markdown 說明，空白時為 <see langword="null" />。
    /// </summary>
    /// <param name="info">Velopack 的更新資訊。</param>
    /// <returns>更新提供。</returns>
    internal static UpdateOffer CreateOffer(UpdateInfo info) {
        ArgumentNullException.ThrowIfNull(info);

        string? notes = info.TargetFullRelease.NotesMarkdown;
        return new UpdateOffer {
            Version = info.TargetFullRelease.Version.ToString(),
            ReleaseNotes = string.IsNullOrWhiteSpace(notes) ? null : notes,
            Source = info
        };
    }

    /// <inheritdoc />
    public async Task DownloadAsync(UpdateOffer offer, IProgress<int> progress, CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentNullException.ThrowIfNull(progress);

        UpdateInfo info = offer.Source
            ?? throw new InvalidOperationException("The update offer was not created by the Velopack engine.");
        UpdateManager current = GetManager(null);

        VelopackAsset? pending = current.UpdatePendingRestart;
        if (pending is not null && pending.Version.ToString() == offer.Version) {
            progress.Report(100);
            return;
        }

        await current.DownloadUpdatesAsync(info, percentage => progress.Report(percentage), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void ApplyAndRestart(UpdateOffer offer) {
        ArgumentNullException.ThrowIfNull(offer);

        if (!IsInstalled) {
            throw new InvalidOperationException("The application is not installed, so updates cannot be applied.");
        }

        GetManager(null).ApplyUpdatesAndRestart(offer.Source?.TargetFullRelease);
    }

    /// <inheritdoc />
    public void ApplyOnExit(UpdateOffer? offer) {
        if (!IsInstalled) {
            return;
        }

        GetManager(null).WaitExitThenApplyUpdates(offer?.Source?.TargetFullRelease, silent: true, restart: false);
    }

    /// <summary>
    /// 取得 UpdateManager。傳入來源且與目前不同時重建，傳入 <see langword="null" /> 時沿用目前的管理員。
    /// </summary>
    private UpdateManager GetManager(UpdateSourceSelection? source) {
        lock (sync) {
            if (source is not null && !string.Equals(activeKey, source.Key, StringComparison.Ordinal)) {
                manager = source.Kind == UpdateSourceKind.GitHub
                    ? new UpdateManager(new GithubSource(source.Location.AbsoluteUri, null, false))
                    : new UpdateManager(source.Location.AbsoluteUri);
                activeKey = source.Key;
            }

            manager ??= new UpdateManager(PlaceholderFeedUrl);
            return manager;
        }
    }

    /// <summary>
    /// 取得 Velopack 在 <c>VelopackApp.Build().Run()</c> 設定的全域 locator，尚未設定時視為非安裝版。
    /// </summary>
    private static IVelopackLocator? GetLocator() {
        return VelopackLocator.IsCurrentSet ? VelopackLocator.Current : null;
    }

    private static string GetEntryAssemblyVersion() {
        Assembly? entry = Assembly.GetEntryAssembly();
        string? informational = entry?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (!string.IsNullOrWhiteSpace(informational)) {
            int metadataIndex = informational.IndexOf('+', StringComparison.Ordinal);
            return metadataIndex >= 0 ? informational[..metadataIndex] : informational;
        }

        return entry?.GetName().Version?.ToString(3) ?? "0.0.0";
    }
}
