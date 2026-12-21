using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 將使用者選擇的 UI 語言保存在使用者資料目錄的 <c>ui-culture.json</c>，並在切換時更新程序層級的語言。
/// </summary>
/// <remarks>
/// 切換順序為先保存再套用：保存失敗時語言與事件都維持原狀。套用時設定 <see cref="DesktopKitLocalization.UICulture" />
/// 與 <see cref="CultureInfo.DefaultThreadCurrentUICulture" />，並觸發 <see cref="CultureChanged" />；
/// 不設定 <see cref="CultureInfo.CurrentCulture" />，日期與數字格式不變。
/// 目前執行緒的 <see cref="CultureInfo.CurrentUICulture" /> 不由本服務設定，Hosting 另外同步 UI 執行緒。
/// 使用者選擇跟隨系統（<see cref="SetCultureAsync" /> 傳入 <see langword="null" />）時保存為 <c>{ "Culture": null }</c>，
/// 之後一律使用系統語言；從未選擇過（沒有保存檔）時才使用建構時指定的預設語言。
/// </remarks>
public sealed partial class UICultureService : IUICultureService {
    private const string FileName = "ui-culture.json";

    private readonly AtomicFileStore store;
    private readonly CultureInfo systemUICulture;
    private readonly CultureInfo defaultUICulture;
    private readonly ILogger logger;
    private readonly SemaphoreSlim gate = new(1, 1);
    private volatile CultureInfo? selectedCulture;
    private volatile CultureInfo effectiveCulture;

    // 使用者是否做過明確選擇（含明確選擇跟隨系統）。只在建構與持有 gate 時讀寫。
    private bool hasSelection;

    /// <summary>
    /// 初始化 <see cref="UICultureService" /> 類別的新執行個體，並讀取已保存的選擇。
    /// </summary>
    /// <remarks>
    /// 使用的語言依序為：已保存的語言；已保存為跟隨系統時使用 <paramref name="systemUICulture" />；
    /// 從未保存（檔案不存在、內容損毀或語言名稱無效）時使用 <paramref name="defaultUICulture" />，未提供時使用 <paramref name="systemUICulture" />。
    /// </remarks>
    /// <param name="store">保存選擇的原子檔案儲存。</param>
    /// <param name="systemUICulture">使用者選擇跟隨系統時使用的語言，即作業系統的顯示語言。</param>
    /// <param name="defaultUICulture">使用者從未做過選擇時使用的語言；未提供時使用 <paramref name="systemUICulture" />。</param>
    /// <param name="logger">記錄器；未提供時不記錄。</param>
    /// <exception cref="ArgumentNullException"><paramref name="store" /> 或 <paramref name="systemUICulture" /> 為 <see langword="null" />。</exception>
    public UICultureService(
        AtomicFileStore store,
        CultureInfo systemUICulture,
        CultureInfo? defaultUICulture = null,
        ILogger<UICultureService>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(systemUICulture);

        this.store = store;
        this.systemUICulture = systemUICulture;
        this.defaultUICulture = defaultUICulture ?? systemUICulture;
        this.logger = logger ?? NullLogger<UICultureService>.Instance;
        hasSelection = TryLoadSaved(store, this.logger, out CultureInfo? saved);
        selectedCulture = saved;
        effectiveCulture = hasSelection ? (saved ?? systemUICulture) : this.defaultUICulture;
    }

    /// <inheritdoc />
    public event EventHandler? CultureChanged;

    /// <inheritdoc />
    public CultureInfo? SelectedCulture => selectedCulture;

    /// <inheritdoc />
    public CultureInfo EffectiveCulture => effectiveCulture;

    /// <inheritdoc />
    public CultureInfo SystemCulture => systemUICulture;

    // 回傳是否有可用的保存值；保存值為跟隨系統時回傳 true 且 culture 為 null。檔案不會被修改。
    private static bool TryLoadSaved(AtomicFileStore store, ILogger resolved, out CultureInfo? culture) {
        culture = null;
        FileReadResult read;
        try {
            read = store.Read(FileName);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            LogLoadFailed(resolved, exception, FileName);
            return false;
        }

        if (!read.Exists) {
            return false;
        }

        try {
            using JsonDocument document = JsonDocument.Parse(read.Content);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("Culture", out JsonElement element)) {
                LogInvalidContent(resolved, FileName);
                return false;
            }

            if (element.ValueKind == JsonValueKind.Null) {
                return true;
            }

            string? name = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
            if (string.IsNullOrWhiteSpace(name)) {
                LogInvalidContent(resolved, FileName);
                return false;
            }

            culture = CultureInfo.GetCultureInfo(name, predefinedOnly: true);
            return true;
        } catch (Exception exception) when (exception is JsonException or CultureNotFoundException) {
            LogLoadFailed(resolved, exception, FileName);
            return false;
        }
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><paramref name="culture" /> 是沒有名稱的語言，例如 <see cref="CultureInfo.InvariantCulture" />；以失敗的工作傳遞。</exception>
    public async Task<UICultureChangeResult> SetCultureAsync(CultureInfo? culture, CancellationToken cancellationToken = default) {
        // 沒有名稱的語言保存後無法還原（保存檔的空白名稱視為損毀），事先拒絕。
        if (culture is not null && culture.Name.Length == 0) {
            throw new ArgumentException("語言必須有名稱，不可使用不因文化而異的語言。", nameof(culture));
        }

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try {
            if (hasSelection && string.Equals(culture?.Name, selectedCulture?.Name, StringComparison.Ordinal)) {
                return UICultureChangeResult.Unchanged;
            }

            // 從未做過選擇且預設語言就是系統語言時，跟隨系統不改變畫面，但仍保存這個明確的選擇，
            // 使 App 日後加上預設語言時，這位使用者維持跟隨系統。
            if (!hasSelection && culture is null && string.Equals(defaultUICulture.Name, systemUICulture.Name, StringComparison.Ordinal)) {
                try {
                    await SaveAsync(null, cancellationToken).ConfigureAwait(false);
                } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    LogSaveFailed(exception, FileName);
                    return UICultureChangeResult.SaveFailed;
                }

                hasSelection = true;
                return UICultureChangeResult.Unchanged;
            }

            try {
                await SaveAsync(culture, cancellationToken).ConfigureAwait(false);
            } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                LogSaveFailed(exception, FileName);
                return UICultureChangeResult.SaveFailed;
            }

            CultureInfo effective = culture ?? systemUICulture;
            hasSelection = true;
            selectedCulture = culture;
            effectiveCulture = effective;
            DesktopKitLocalization.UICulture = effective;
            CultureInfo.DefaultThreadCurrentUICulture = effective;
        } finally {
            gate.Release();
        }

        CultureChanged?.Invoke(this, EventArgs.Empty);
        return UICultureChangeResult.Applied;
    }

    private async Task SaveAsync(CultureInfo? culture, CancellationToken cancellationToken) {
        byte[] content = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new Dictionary<string, string?> { ["Culture"] = culture?.Name }));
        AtomicWriteResult result = await store.WriteAsync(FileName, content, null, cancellationToken).ConfigureAwait(false);
        if (result.Status != AtomicWriteStatus.Saved) {
            throw new IOException($"語言設定寫入未完成：{result.Status}。");
        }
    }

    [LoggerMessage(EventId = 4891, Level = LogLevel.Warning, Message = "語言設定檔 {FileName} 無法使用，改用預設語言。")]
    private static partial void LogLoadFailed(ILogger logger, Exception exception, string fileName);

    [LoggerMessage(EventId = 4892, Level = LogLevel.Warning, Message = "語言設定檔 {FileName} 的內容不是預期的格式，改用預設語言。")]
    private static partial void LogInvalidContent(ILogger logger, string fileName);

    [LoggerMessage(EventId = 4893, Level = LogLevel.Warning, Message = "無法保存語言設定 {FileName}，語言維持原狀。")]
    private partial void LogSaveFailed(Exception exception, string fileName);
}
