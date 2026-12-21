using System.IO;
using System.Security;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 <see cref="JsonSettingsStore{T}" /> 載入與儲存視窗位置，處理載入狀態與儲存衝突。記憶位置不應使 App 無法啟動，
/// 因此 I/O 失敗只記錄，不擲出（取消除外）。
/// </summary>
internal sealed partial class WindowPlacementPersistence {
    // 載入時擲出 I/O 例外沒有對應的 JsonSettingsLoadStatus，以專用狀態名稱記錄，避免誤判為檔案不存在。
    private const string IoFailureStatus = "IoFailure";

    private readonly JsonSettingsStore<WindowPlacementSettings> store;
    private readonly ILogger logger;
    private readonly SemaphoreSlim saveGate = new(1, 1);
    private string? expectedSha256;
    private volatile bool isSavingDisabled;

    internal WindowPlacementPersistence(AtomicFileStore fileStore, string fileName, ILogger logger) {
        ArgumentNullException.ThrowIfNull(fileStore);
        ArgumentNullException.ThrowIfNull(logger);

        store = new JsonSettingsStore<WindowPlacementSettings>(
            fileStore,
            fileName,
            () => new WindowPlacementSettings(),
            new JsonSettingsStoreOptions<WindowPlacementSettings> {
                // 內容範圍檢查在 WindowPlacementPolicy，位置失效不應被視為檔案損毀。
                Validate = _ => true,
                Versioning = new JsonSettingsVersioning(1)
            }
        );
        this.logger = logger;
    }

    /// <summary>
    /// 取得本次執行是否停用儲存（位置檔版本較新、無法遷移，或載入時發生 I/O 失敗）。
    /// </summary>
    internal bool IsSavingDisabled => isSavingDisabled;

    /// <summary>
    /// 載入位置；沒有可用的記憶時回傳 <see langword="null" />。
    /// </summary>
    internal async Task<WindowPlacementSettings?> LoadAsync(CancellationToken cancellationToken) {
        JsonSettingsLoadResult<WindowPlacementSettings> result;
        try {
            result = await store.LoadAsync(cancellationToken).ConfigureAwait(false);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException) {
            LogLoadUnusable(IoFailureStatus, exception);
            isSavingDisabled = true;
            return null;
        }

        switch (result.Status) {
            case JsonSettingsLoadStatus.Loaded:
            case JsonSettingsLoadStatus.Migrated:
                expectedSha256 = result.Sha256;
                return result.Value;
            case JsonSettingsLoadStatus.NotFound:
            case JsonSettingsLoadStatus.CreatedFromTemplate:
                expectedSha256 = null;
                return null;
            case JsonSettingsLoadStatus.Corrupt:
                // 位置可拋棄；之後第一次儲存以載入回傳的雜湊明示覆寫損毀檔。
                LogLoadUnusable(result.Status.ToString(), result.Error);
                expectedSha256 = result.Sha256;
                return null;
            case JsonSettingsLoadStatus.UnsupportedVersion:
            case JsonSettingsLoadStatus.MigrationFailed:
                // 可能是較新版 App 寫入的檔案，不降版覆寫。
                LogLoadUnusable(result.Status.ToString(), result.Error);
                LogSavingDisabled();
                isSavingDisabled = true;
                return null;
            default:
                LogLoadUnusable(result.Status.ToString(), result.Error);
                expectedSha256 = null;
                return null;
        }
    }

    /// <summary>
    /// 儲存位置。衝突時以回傳的目前雜湊重試一次（最後寫入者勝）；失敗只記錄，不擲出（取消除外）。
    /// </summary>
    /// <returns>已寫入時為 <see langword="true" />；停用、衝突或失敗時為 <see langword="false" />。</returns>
    internal async Task<bool> SaveAsync(WindowPlacementSettings snapshot, CancellationToken cancellationToken) {
        if (isSavingDisabled) {
            return false;
        }

        await saveGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try {
            JsonSettingsSaveResult<WindowPlacementSettings> result = await store
                .SaveAsync(snapshot, expectedSha256, cancellationToken)
                .ConfigureAwait(false);
            if (result.Status == JsonSettingsSaveStatus.Conflict) {
                result = await store.SaveAsync(snapshot, result.Sha256, cancellationToken).ConfigureAwait(false);
            }

            if (result.Status is JsonSettingsSaveStatus.Saved or JsonSettingsSaveStatus.Unchanged) {
                expectedSha256 = result.Sha256 ?? expectedSha256;
                return true;
            }

            LogSaveFailed(result.Status, result.Error);
            return false;
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException) {
            LogSaveFailed(JsonSettingsSaveStatus.Unreadable, exception);
            return false;
        } finally {
            saveGate.Release();
        }
    }

    [LoggerMessage(EventId = 4871, Level = LogLevel.Warning, Message = "載入的視窗位置檔無法使用，狀態：{Status}，改用預設位置。")]
    private partial void LogLoadUnusable(string status, Exception? exception);

    [LoggerMessage(EventId = 4873, Level = LogLevel.Warning, Message = "視窗位置儲存衝突或失敗，狀態：{Status}。")]
    private partial void LogSaveFailed(JsonSettingsSaveStatus status, Exception? exception);

    [LoggerMessage(EventId = 4874, Level = LogLevel.Warning, Message = "視窗位置檔的版本較新或無法遷移，本次執行停用儲存。")]
    private partial void LogSavingDisabled();
}
