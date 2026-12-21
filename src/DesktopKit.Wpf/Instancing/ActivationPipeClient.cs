using System.IO;
using System.IO.Pipes;
using System.Text;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 向既有執行個體傳送啟用要求。
/// </summary>
internal static class ActivationPipeClient {
    /// <summary>
    /// 在指定時間內等待既有執行個體回覆。連線失敗、逾時或被拒絕都視為沒有回應。
    /// </summary>
    internal static SignalResult TrySend(
        string pipeName,
        string appId,
        TimeSpan timeout,
        Action<int>? allowForeground = null,
        ActivationRequest? request = null
    ) {
        try {
            return SendAsync(pipeName, appId, timeout, allowForeground ?? ForegroundPermission.Allow, request ?? ActivationRequest.None)
                .GetAwaiter()
                .GetResult();
        } catch (Exception exception) when (exception is IOException or OperationCanceledException or TimeoutException or UnauthorizedAccessException) {
            return SignalResult.NoResponse;
        }
    }

    private static async Task<SignalResult> SendAsync(
        string pipeName,
        string appId,
        TimeSpan timeout,
        Action<int> allowForeground,
        ActivationRequest request
    ) {
        using CancellationTokenSource cancellation = new(timeout);
        using NamedPipeClientStream stream = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await stream.ConnectAsync(cancellation.Token).ConfigureAwait(false);

        // 先授權前景權限再送出指令，主要執行個體收到指令開始啟用視窗時就已經取得權限。
        if (NativeMethods.GetNamedPipeServerProcessId(stream.SafePipeHandle, out uint serverProcessId)) {
            allowForeground((int)serverProcessId);
        }

        byte[] payload = Encoding.UTF8.GetBytes(ActivationProtocol.FormatCommand(appId, request));
        await stream.WriteAsync(payload, cancellation.Token).ConfigureAwait(false);
        await stream.FlushAsync(cancellation.Token).ConfigureAwait(false);

        string? line = await ActivationProtocol.ReadLineAsync(stream, cancellation.Token).ConfigureAwait(false);
        return ActivationProtocol.TryParseResponse(line, out int processId)
            ? SignalResult.Accepted(processId)
            : SignalResult.NoResponse;
    }
}
