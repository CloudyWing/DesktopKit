using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 初次顯示完成時寫入訊號檔，讓外部測試程序在畫面不繪製（最小化或隱藏啟動）時也能得知啟動已完成。
/// </summary>
internal sealed partial class PresentationSignalWriter {
    private const int MaxWriteAttempts = 10;
    private const int WriteRetryMilliseconds = 20;

    internal const string Schema = "desktopkit.presentation.v1";

    /// <summary>
    /// 訊號檔路徑為啟動完成標記路徑加上此後綴，桌面 UI 測試支援套件使用相同的值。
    /// </summary>
    internal const string PathSuffix = ".presented";

    private readonly string path;
    private readonly ILogger logger;

    internal PresentationSignalWriter(string markerPath, ILogger? logger = null) {
        ArgumentException.ThrowIfNullOrWhiteSpace(markerPath);

        path = markerPath + PathSuffix;
        this.logger = logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// 依主視窗目前的狀態寫入訊號檔。主視窗還沒有控制代碼時，在控制代碼建立後以隱藏狀態重寫一次。
    /// 必須在視窗所屬的 UI 執行緒呼叫；失敗時只寫入記錄。
    /// </summary>
    /// <param name="window">主視窗；沒有建立主視窗時為 <see langword="null" />，視為隱藏。</param>
    internal void TryWrite(Window? window) {
        // 只讀取既有的控制代碼。EnsureHandle 會替從未顯示的視窗建立控制代碼，改變受測 App 的行為。
        nint handle = window is null ? 0 : new WindowInteropHelper(window).Handle;
        if (window is not null && handle == 0) {
            window.SourceInitialized += OnSourceInitialized;
        }

        TryWrite(GetState(window), handle, isHandleCreatedAfterPresentation: false);
    }

    private void OnSourceInitialized(object? sender, EventArgs e) {
        Window window = (Window)sender!;
        window.SourceInitialized -= OnSourceInitialized;
        TryWrite("hidden", new WindowInteropHelper(window).Handle, isHandleCreatedAfterPresentation: true);
    }

    private void TryWrite(string state, nint handle, bool isHandleCreatedAfterPresentation) {
        SignalPayload payload = new() {
            Schema = Schema,
            ProcessId = Environment.ProcessId,
            State = state,
            WindowHandle = handle,
            IsHandleCreatedAfterPresentation = isHandleCreatedAfterPresentation
        };
        byte[] content = JsonSerializer.SerializeToUtf8Bytes(payload);

        // 測試程序正在讀取舊內容時覆寫會失敗，重寫只有一次機會，因此短暫重試。
        for (int attempt = 1; ; attempt++) {
            try {
                AtomicSignalFile.Write(path, content);
                return;
            } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                if (attempt >= MaxWriteAttempts) {
                    LogWriteFailed(exception);
                    return;
                }

                Thread.Sleep(WriteRetryMilliseconds);
            }
        }
    }

    private static string GetState(Window? window) {
        if (window is null || !window.IsVisible) {
            return "hidden";
        }

        return window.WindowState == WindowState.Minimized ? "minimized" : "shown";
    }

    [LoggerMessage(EventId = 4955, Level = LogLevel.Warning, Message = "無法寫入初次顯示完成訊號檔，已放棄。")]
    private partial void LogWriteFailed(Exception exception);

    // 訊號檔由外部測試程序讀取，鍵名固定，不隨成員名稱或混淆改變。
    private sealed class SignalPayload {
        [JsonPropertyName("schema")]
        public required string Schema { get; init; }

        [JsonPropertyName("processId")]
        public int ProcessId { get; init; }

        [JsonPropertyName("state")]
        public required string State { get; init; }

        [JsonPropertyName("windowHandle")]
        public long WindowHandle { get; init; }

        [JsonPropertyName("handleCreatedAfterPresentation")]
        public bool IsHandleCreatedAfterPresentation { get; init; }
    }
}
