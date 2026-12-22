using System.Reflection;
using System.Runtime.ExceptionServices;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 以 Velopack 實作的更新引擎，是本套件唯一直接使用 Velopack 的類別。
/// </summary>
/// <remarks>
/// 套件目錄內的已下載套件只有在下載來源確認相符時才會沿用或套用，來源不符或沒有紀錄的等待套用套件會被捨棄。
/// </remarks>
internal sealed class VelopackUpdateEngine : IUpdateEngine, IPackageOriginVerifier {
    // 只用於不需要連線的本機操作（套用），不會對這個位址發出要求。
    private const string PlaceholderFeedUrl = "https://updates.invalid/";

    private readonly IVelopackLocator? locatorOverride;
    private readonly Func<UpdateSourceSelection, IUpdateSource> sourceFactory;

    public VelopackUpdateEngine()
        : this(null, CreateSource) {
    }

    internal VelopackUpdateEngine(IVelopackLocator? locator, Func<UpdateSourceSelection, IUpdateSource> sourceFactory) {
        locatorOverride = locator;
        this.sourceFactory = sourceFactory;
    }

    /// <inheritdoc />
    public bool IsInstalled => GetLocator()?.CurrentlyInstalledVersion is not null;

    /// <inheritdoc />
    public string CurrentVersion {
        get {
            string? installed = GetLocator()?.CurrentlyInstalledVersion?.ToString();
            return installed ?? GetEntryAssemblyVersion();
        }
    }

    /// <summary>
    /// 寫入下載來源紀錄之前呼叫，供測試觀察當下的狀態。
    /// </summary>
    internal Action? BeforeOriginRecorded { get; set; }

    /// <inheritdoc />
    public bool HasPendingUpdate => GetLocator() is { CurrentlyInstalledVersion: not null } locator
        && GetPendingPackages(locator).Count > 0;

    /// <inheritdoc />
    public async Task<UpdateOffer?> CheckAsync(UpdateSourceSelection source, CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(source);

        if (GetLocator() is not { CurrentlyInstalledVersion: not null } locator) {
            return null;
        }

        PackageOriginStore origins = CreateOriginStore(locator);
        SourceBoundUpdateManager manager = new(sourceFactory(source), locator, origins, source.Key);
        // 必須在 Velopack 讀取本機套件之前捨棄，否則其他來源的套件會成為差異更新的基底。
        await DiscardForeignPendingAsync(manager, locator, origins, source.Key, cancellationToken).ConfigureAwait(false);

        UpdateInfo? info = await manager.CheckForUpdatesAsync()
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        if (info is null) {
            return null;
        }

        // 上次執行時已下載、尚未重新啟動套用的版本，Velopack 仍會回報為新版本，標記後服務不需要使用者再按一次下載。
        bool isDownloaded = FindDownloadedPackage(locator, origins, source.Key, info.TargetFullRelease) is not null;

        return CreateOffer(info) with { Selection = source, IsDownloaded = isDownloaded };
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

        if (offer.Source is not { } info || offer.Selection is not { } selection) {
            throw new InvalidOperationException("The update offer was not created by the Velopack engine.");
        }

        if (GetLocator() is not { CurrentlyInstalledVersion: not null } locator) {
            throw new InvalidOperationException("The application is not installed, so updates cannot be downloaded.");
        }

        VelopackAsset target = info.TargetFullRelease;
        // 在任何連線與檔案操作之前拒絕無法作為本機檔名的目標。
        GetLocalFileName(target.FileName);

        PackageOriginStore origins = CreateOriginStore(locator);
        SourceBoundUpdateManager manager = new(sourceFactory(selection), locator, origins, selection.Key) {
            DownloadTarget = target,
            BeforeOriginRecorded = BeforeOriginRecorded
        };
        await manager.DownloadUpdatesAsync(info, percentage => progress.Report(percentage), cancellationToken)
            .ConfigureAwait(false);
        manager.ThrowIfOriginNotRecorded();

        if (manager.WasAlreadyDownloaded) {
            progress.Report(100);
        }
    }

    /// <inheritdoc />
    public void ApplyAndRestart(UpdateOffer offer) {
        ArgumentNullException.ThrowIfNull(offer);

        if (GetLocator() is not { CurrentlyInstalledVersion: not null } locator) {
            throw new InvalidOperationException("The application is not installed, so updates cannot be applied.");
        }

        VelopackAsset package = GetConfirmedPackage(locator, offer);
        new UpdateManager(PlaceholderFeedUrl, locator: locator).ApplyUpdatesAndRestart(package);
    }

    /// <inheritdoc />
    public void ApplyOnExit(UpdateOffer? offer) {
        if (GetLocator() is not { CurrentlyInstalledVersion: not null } locator) {
            return;
        }

        // 沒有傳入更新時沒有來源可核對。服務對本引擎一律先以 FindPendingOffer 取得已確認的套件。
        VelopackAsset? package = offer is null ? null : GetConfirmedPackage(locator, offer);
        new UpdateManager(PlaceholderFeedUrl, locator: locator)
            .WaitExitThenApplyUpdates(package, silent: true, restart: false);
    }

    /// <inheritdoc />
    public UpdateOffer? FindPendingOffer(UpdateSourceSelection source) {
        ArgumentNullException.ThrowIfNull(source);

        if (GetLocator() is not { CurrentlyInstalledVersion: not null } locator) {
            return null;
        }

        PackageOriginStore origins = CreateOriginStore(locator);
        VelopackAsset? package = GetPendingPackages(locator)
            .Where(pending => origins.IsFrom(pending.FileName, source.Key))
            .MaxBy(pending => pending.Version);

        return package is null
            ? null
            : CreateOffer(new UpdateInfo(package, false)) with { Selection = source, IsDownloaded = true };
    }

    /// <summary>
    /// 列出版本高於目前安裝版本的完整套件。版本等於或低於安裝版本的套件不列入也不捨棄。差異更新以電腦上最新的完整套件為基底，可能是目前安裝版本的套件，也可能是同一來源、尚未套用的版本。
    /// </summary>
    private static List<VelopackAsset> GetPendingPackages(IVelopackLocator locator) {
        SemanticVersion installed = locator.CurrentlyInstalledVersion!;
        return [.. locator.GetLocalPackages()
            .Where(package => package.Type == VelopackAssetType.Full && package.Version > installed)];
    }

    private static PackageOriginStore CreateOriginStore(IVelopackLocator locator) {
        return new PackageOriginStore(
            locator.PackagesDir ?? throw new InvalidOperationException("The packages directory is not available.")
        );
    }

    private static async Task DiscardForeignPendingAsync(
        SourceBoundUpdateManager manager,
        IVelopackLocator locator,
        PackageOriginStore origins,
        string sourceKey,
        CancellationToken cancellationToken
    ) {
        if (GetPendingPackages(locator).All(pending => origins.IsFrom(pending.FileName, sourceKey))) {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        using IDisposable updateLock = await manager.LockAsync().ConfigureAwait(false);
        // 取得鎖之前套件可能已被其他處理序更動，取得後重新列出。
        foreach (VelopackAsset pending in GetPendingPackages(locator)) {
            if (!origins.IsFrom(pending.FileName, sourceKey)) {
                await DiscardPackageAsync(locator, origins, pending.FileName).ConfigureAwait(false);
            }
        }
    }

    private static async Task DiscardPackageAsync(IVelopackLocator locator, PackageOriginStore origins, string fileName) {
        // 先移除紀錄再刪檔：中途失敗時留下的是沒有紀錄、不會被套用的檔案。
        await origins.RemoveAsync(fileName).ConfigureAwait(false);

        string path = Path.Combine(locator.PackagesDir!, fileName);
        File.Delete(path);
        if (File.Exists(path)) {
            throw new IOException($"The downloaded package could not be deleted: {path}");
        }
    }

    private static VelopackAsset GetConfirmedPackage(IVelopackLocator locator, UpdateOffer offer) {
        if (offer.Source is not { } info || offer.Selection is not { } selection) {
            throw new InvalidOperationException("The update offer was not created by the Velopack engine.");
        }

        // 回傳磁碟上的套件而非來源宣告的內容：來源的檔名可能是網址，Update.exe 依檔名組不出路徑時會自行挑選套件。
        return FindDownloadedPackage(locator, CreateOriginStore(locator), selection.Key, info.TargetFullRelease)
            ?? throw new InvalidOperationException(
                "The downloaded update is missing or came from a different update source."
            );
    }

    /// <summary>
    /// 取得磁碟上版本、類型與本機檔名都等於目標，且確認由指定來源下載的待套用套件；沒有時為 <see langword="null" />。
    /// </summary>
    private static VelopackAsset? FindDownloadedPackage(
        IVelopackLocator locator,
        PackageOriginStore origins,
        string sourceKey,
        VelopackAsset target
    ) {
        if (!TryGetLocalFileName(target.FileName, out string localFileName)) {
            return null;
        }

        VelopackAsset? package = GetPendingPackages(locator).FirstOrDefault(pending =>
            pending.Type == target.Type
            && pending.Version.ToString() == target.Version.ToString()
            && string.Equals(pending.FileName, localFileName, StringComparison.OrdinalIgnoreCase)
        );

        return package is not null && origins.IsFrom(package.FileName, sourceKey) ? package : null;
    }

    private static string GetLocalFileName(string fileName) {
        return TryGetLocalFileName(fileName, out string localFileName)
            ? localFileName
            : throw new InvalidOperationException($"The update package file name is not allowed: {fileName}");
    }

    /// <summary>
    /// 依 Velopack 的規則由來源宣告的檔名換算本機檔名，來源宣告的值可以是網址或含路徑。
    /// </summary>
    private static bool TryGetLocalFileName(string fileName, out string localFileName) {
        localFileName = Path.GetInvalidFileNameChars()
            .Aggregate(Path.GetFileName(fileName ?? ""), (name, invalid) => name.Replace(invalid, '_'));

        // Velopack 只把 .nupkg 列為本機套件，其他副檔名（例如網址帶查詢字串）下載後無法套用。
        return Path.GetFileNameWithoutExtension(localFileName).Length > 0
            && localFileName.EndsWith(".nupkg", StringComparison.Ordinal);
    }

    /// <summary>
    /// 取得指定的 locator，未指定時取 Velopack 在 <c>VelopackApp.Build().Run()</c> 設定的全域 locator，尚未設定時視為非安裝版。
    /// </summary>
    private IVelopackLocator? GetLocator() {
        if (locatorOverride is not null) {
            return locatorOverride;
        }

        return VelopackLocator.IsCurrentSet ? VelopackLocator.Current : null;
    }

    private static IUpdateSource CreateSource(UpdateSourceSelection source) {
        return source.Kind == UpdateSourceKind.GitHub
            ? new GithubSource(source.Location.AbsoluteUri, null, false)
            : new SimpleWebSource(source.Location.AbsoluteUri);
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

    /// <summary>
    /// 綁定單一更新來源的 <see cref="UpdateManager" />：來源不明或不符的套件不作為差異更新的基底，下載前在更新鎖內捨棄來源不符的目標檔，下載完成後在同一段更新鎖內寫入來源紀錄。
    /// </summary>
    private sealed class SourceBoundUpdateManager : UpdateManager {
        private readonly PackageOriginStore origins;
        private readonly string sourceKey;
        private ExceptionDispatchInfo? recordFailure;

        public SourceBoundUpdateManager(
            IUpdateSource source,
            IVelopackLocator locator,
            PackageOriginStore origins,
            string sourceKey
        ) : base(source, null, locator) {
            this.origins = origins;
            this.sourceKey = sourceKey;
        }

        /// <summary>
        /// 取得或設定即將下載的套件，只取鎖而不下載時為 <see langword="null" />。
        /// </summary>
        public VelopackAsset? DownloadTarget { get; init; }

        /// <summary>
        /// 取得或設定寫入下載來源紀錄之前要呼叫的動作。
        /// </summary>
        public Action? BeforeOriginRecorded { get; init; }

        /// <summary>
        /// 取得一個值，用以指出目標檔是否已由同一來源下載完成。
        /// </summary>
        public bool WasAlreadyDownloaded { get; private set; }

        public Task<IDisposable> LockAsync() {
            return AcquireUpdateLock();
        }

        /// <summary>
        /// 下載成功但來源紀錄寫入失敗時擲出該失敗。沒有紀錄的套件不會被套用，下次會重新下載。
        /// </summary>
        public void ThrowIfOriginNotRecorded() {
            recordFailure?.Throw();
        }

        protected override async Task<IDisposable> AcquireUpdateLock() {
            IDisposable updateLock = await base.AcquireUpdateLock().ConfigureAwait(false);
            if (DownloadTarget is not { } target) {
                return updateLock;
            }

            // Velopack 取得鎖之後只要目標檔存在就略過下載且不驗證內容，因此在這裡核對。
            try {
                WasAlreadyDownloaded = FindDownloadedPackage(Locator, origins, sourceKey, target) is not null;
                if (!WasAlreadyDownloaded) {
                    string localFileName = GetLocalFileName(target.FileName);
                    EnsureNotInstalledPackage(localFileName);
                    await DiscardPackageAsync(Locator, origins, localFileName).ConfigureAwait(false);
                }

                return updateLock;
            } catch {
                updateLock.Dispose();
                throw;
            }
        }

        protected override UpdateInfo CreateDeltaUpdateStrategy(
            VelopackAsset[] feed,
            VelopackAsset? latestLocalFull,
            VelopackAsset latestRemoteFull
        ) {
            VelopackAsset? usableBase = latestLocalFull is not null && IsUsableDeltaBase(latestLocalFull)
                ? latestLocalFull
                : null;
            return base.CreateDeltaUpdateStrategy(feed, usableBase, latestRemoteFull);
        }

        protected override Task DownloadAndApplyDeltaUpdates(
            UpdateInfo updates,
            string targetFile,
            Action<int> progress,
            CancellationToken cancelToken
        ) {
            // 檢查之後到取得更新鎖之前，基底可能已被換掉。擲出例外時 Velopack 改下載完整套件。
            if (updates.BaseRelease is not { } baseRelease || !IsUsableDeltaBase(baseRelease)) {
                throw new InvalidOperationException(
                    "The delta base package is missing or came from a different update source."
                );
            }

            return base.DownloadAndApplyDeltaUpdates(updates, targetFile, progress, cancelToken);
        }

        protected override void CleanPackagesExcept(string? assetToKeep) {
            base.CleanPackagesExcept(assetToKeep);

            // Velopack 不論下載成敗都在釋放更新鎖之前呼叫這裡，下載前已捨棄舊檔，目標檔存在代表本次下載完成。
            if (DownloadTarget is null || !File.Exists(assetToKeep)) {
                return;
            }

            try {
                BeforeOriginRecorded?.Invoke();
                origins.RecordAsync(Path.GetFileName(assetToKeep), sourceKey).GetAwaiter().GetResult();
            } catch (Exception exception) {
                // 這裡位於 Velopack 的 finally 內，擲出例外會蓋掉下載本身的例外，改由呼叫端在下載成功後擲出。
                recordFailure = ExceptionDispatchInfo.Capture(exception);
            }
        }

        private bool IsUsableDeltaBase(VelopackAsset package) {
            // 安裝版本的套件沒有紀錄時仍可作為基底；尚未套用的套件必須確認來自本來源。
            if (!File.Exists(Path.Combine(Locator.PackagesDir!, package.FileName))
                || origins.IsFromOtherSource(package.FileName, sourceKey)
            ) {
                return false;
            }

            return package.Version <= Locator.CurrentlyInstalledVersion!
                || origins.IsFrom(package.FileName, sourceKey);
        }

        private void EnsureNotInstalledPackage(string fileName) {
            // 來源以新版本宣告、檔名卻與已安裝版本的套件相同時，不可刪掉差異更新的基底。
            bool isInstalledPackage = Locator.GetLocalPackages().Any(package =>
                package.Version <= Locator.CurrentlyInstalledVersion!
                && string.Equals(package.FileName, fileName, StringComparison.OrdinalIgnoreCase));
            if (isInstalledPackage) {
                throw new InvalidOperationException($"The update package file name is not allowed: {fileName}");
            }
        }
    }
}
