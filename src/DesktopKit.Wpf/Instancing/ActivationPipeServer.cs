using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 接收目前使用者的啟用要求。只允許本機的目前使用者連線。
/// </summary>
internal sealed partial class ActivationPipeServer : IDisposable {
    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RecreateDelay = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan DisposeWait = TimeSpan.FromSeconds(1);

    private readonly string pipeName;
    private readonly string appId;
    private readonly Action<ActivationRequest> onActivate;
    private readonly ILogger logger;
    private readonly CancellationTokenSource cancellation = new();
    private Task? listener;
    private NamedPipeServerStream? currentStream;
    private int isDisposed;

    internal ActivationPipeServer(string pipeName, string appId, Action onActivate, ILogger logger)
        : this(pipeName, appId, _ => onActivate(), logger) {
    }

    internal ActivationPipeServer(string pipeName, string appId, Action<ActivationRequest> onActivate, ILogger logger) {
        this.pipeName = pipeName;
        this.appId = appId;
        this.onActivate = onActivate;
        this.logger = logger;
    }

    /// <summary>
    /// 建立第一個管道並開始接收。建立失敗時擲出例外，由呼叫端決定是否降級。
    /// </summary>
    internal void Start() {
        NamedPipeServerStream first = CreateStream();
        Volatile.Write(ref currentStream, first);
        listener = ListenAsync(first, cancellation.Token);
    }

    /// <summary>
    /// 停止接收並關閉管道，可重複呼叫。
    /// </summary>
    public void Dispose() {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0) {
            return;
        }

        cancellation.Cancel();

        // 先關閉管道：等待連線或讀寫中的 listener 立即結束，已連線的第二個執行個體立即看到連線中斷，管道名稱也立即可重用，
        // 不必等到啟用處理常式返回。
        CloseCurrentStream();

        // 啟用處理常式是 App 的程式碼，無法取消，若它正在等待釋放所在的執行緒（例如同步派送到 UI 執行緒）會卡住 listener。
        // 因此只等待有限的時間，逾時就放棄等待；此時 listener 仍在使用權杖，待它結束後才釋放取消來源。
        bool isStopped = true;
        if (listener is not null) {
            try {
                isStopped = listener.Wait(DisposeWait);
            } catch (AggregateException) {
                // 停止接收時取消屬正常結束，其他例外已在 listener 內記錄。
            }
        }

        if (isStopped) {
            cancellation.Dispose();
        } else {
            _ = listener!.ContinueWith(
                _ => cancellation.Dispose(),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default
            );
        }
    }

    private void CloseCurrentStream() {
        try {
            Volatile.Read(ref currentStream)?.Dispose();
        } catch (Exception exception) when (exception is IOException or ObjectDisposedException) {
            // 管道已被 listener 關閉或已中斷，不需處理。
        }
    }

    private NamedPipeServerStream CreateStream() {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        SecurityIdentifier user = identity.User
            ?? throw new InvalidOperationException("無法取得目前 Windows 使用者的 SID。");

        PipeSecurity security = new();
        security.SetAccessRuleProtection(true, false);
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Deny
        ));
        security.AddAccessRule(new PipeAccessRule(
            user,
            PipeAccessRights.ReadWrite | PipeAccessRights.CreateNewInstance,
            AccessControlType.Allow
        ));

        return NamedPipeServerStreamAcl.Create(
            pipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            4096,
            4096,
            security
        );
    }

    private async Task ListenAsync(NamedPipeServerStream first, CancellationToken token) {
        NamedPipeServerStream? stream = first;
        try {
            while (!token.IsCancellationRequested) {
                if (stream is null) {
                    try {
                        stream = CreateStream();
                        Volatile.Write(ref currentStream, stream);
                    } catch (Exception exception) {
                        LogConnectionFailed(exception);
                        try {
                            await Task.Delay(RecreateDelay, token).ConfigureAwait(false);
                        } catch (OperationCanceledException) when (token.IsCancellationRequested) {
                            break;
                        }

                        continue;
                    }
                }

                try {
                    using (stream) {
                        await stream.WaitForConnectionAsync(token).ConfigureAwait(false);
                        await HandleConnectionAsync(stream, token).ConfigureAwait(false);
                    }
                } catch (Exception exception) when (
                    token.IsCancellationRequested && exception is OperationCanceledException or ObjectDisposedException or IOException
                ) {
                    // 停止接收時管道被關閉，取消、已釋放與中斷的管道都是正常結束。
                    break;
                } catch (Exception exception) {
                    // 一個連線失敗時繼續接收下一個要求。
                    LogConnectionFailed(exception);
                } finally {
                    stream = null;
                }
            }
        } finally {
            stream?.Dispose();
        }
    }

    private async Task HandleConnectionAsync(NamedPipeServerStream stream, CancellationToken token) {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(ConnectionTimeout);

        string? line = await ActivationProtocol.ReadLineAsync(stream, ActivationProtocol.MaxLineBytesV2, timeout.Token)
            .ConfigureAwait(false);
        if (!ActivationProtocol.TryParseCommand(appId, line, out ActivationRequest request)) {
            LogInvalidCommand();
            return;
        }

        if (request.IsTruncated) {
            LogArgumentsTruncated(request.Arguments.Count);
        }

        // 先呼叫處理常式再回覆，第二個執行個體收到回覆時，要求已經交給 App。
        onActivate(request);
        byte[] response = Encoding.UTF8.GetBytes(ActivationProtocol.FormatResponse(Environment.ProcessId));
        await stream.WriteAsync(response, timeout.Token).ConfigureAwait(false);
        await stream.FlushAsync(timeout.Token).ConfigureAwait(false);
    }

    [LoggerMessage(EventId = 4206, Level = LogLevel.Warning, Message = "收到的啟動參數已被截斷，保留 {KeptCount} 個參數。")]
    private partial void LogArgumentsTruncated(int keptCount);

    [LoggerMessage(EventId = 4207, Level = LogLevel.Debug, Message = "收到無效的啟用指令，已忽略。")]
    private partial void LogInvalidCommand();

    [LoggerMessage(EventId = 4204, Level = LogLevel.Debug, Message = "處理啟用要求的連線失敗，繼續接收下一個。")]
    private partial void LogConnectionFailed(Exception exception);
}
