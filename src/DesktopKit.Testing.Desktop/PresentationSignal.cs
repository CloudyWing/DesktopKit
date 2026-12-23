using System.Text.Json;

namespace CloudyWing.DesktopKit.Testing.Desktop;

/// <summary>
/// 受測 App 在初次顯示完成時寫入的訊號。
/// </summary>
/// <param name="State">主視窗當時的狀態。</param>
/// <param name="WindowHandle">主視窗控制代碼；尚未建立時為 0，App 在建立後重寫訊號檔。</param>
/// <param name="IsHandleCreatedAfterPresentation">控制代碼在初次顯示完成之後才建立，視為主視窗顯示過。</param>
internal sealed record PresentationSignal(DesktopWindowState State, nint WindowHandle, bool IsHandleCreatedAfterPresentation) {
    private const string Schema = "desktopkit.presentation.v1";

    /// <summary>
    /// 訊號檔路徑為啟動完成標記路徑加上此後綴，<c>DesktopKit.Hosting</c> 使用相同的值。
    /// </summary>
    internal const string PathSuffix = ".presented";

    /// <summary>
    /// 訊號是否表示主視窗已經顯示過。
    /// </summary>
    internal bool HasBeenShown => State == DesktopWindowState.Minimized || IsHandleCreatedAfterPresentation;

    /// <summary>
    /// 解析訊號檔內容，忽略不認得的欄位。
    /// </summary>
    /// <exception cref="InvalidOperationException">內容不是可辨識的訊號。</exception>
    internal static PresentationSignal Parse(ReadOnlyMemory<byte> content) {
        try {
            using JsonDocument document = JsonDocument.Parse(content);
            JsonElement root = document.RootElement;
            if (root.GetProperty("schema").GetString() != Schema) {
                throw CreateInvalidFailure(null);
            }

            DesktopWindowState state = root.GetProperty("state").GetString() switch {
                "shown" => DesktopWindowState.Visible,
                "minimized" => DesktopWindowState.Minimized,
                "hidden" => DesktopWindowState.Hidden,
                _ => throw CreateInvalidFailure(null)
            };
            bool isHandleCreatedLater = root.TryGetProperty("handleCreatedAfterPresentation", out JsonElement later)
                && later.ValueKind == JsonValueKind.True;
            return new PresentationSignal(state, (nint)root.GetProperty("windowHandle").GetInt64(), isHandleCreatedLater);
        } catch (Exception exception) when (exception is JsonException or KeyNotFoundException or FormatException) {
            throw CreateInvalidFailure(exception);
        }
    }

    private static InvalidOperationException CreateInvalidFailure(Exception? innerException) {
        return new InvalidOperationException("受測 App 寫入的初次顯示完成訊號無法辨識。", innerException);
    }
}
