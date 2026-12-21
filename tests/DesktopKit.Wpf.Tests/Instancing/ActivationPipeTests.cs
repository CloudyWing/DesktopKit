using System.IO.Pipes;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class ActivationPipeTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DisposeBound = TimeSpan.FromSeconds(3);

    private string appId = "";
    private string pipeName = "";

    [SetUp]
    public void SetUp() {
        appId = "Test." + Guid.NewGuid().ToString("N");
        pipeName = "CloudyWing.DesktopKit.Test-" + appId;
    }

    [Test]
    public void TrySend_ServerRunning_ReturnsAcceptedWithCurrentProcessIdAndCallsHandlerOnce() {
        int calls = 0;
        using ActivationPipeServer server = CreateServer(() => Interlocked.Increment(ref calls));
        server.Start();

        SignalResult result = ActivationPipeClient.TrySend(pipeName, appId, WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsAccepted, Is.True);
            Assert.That(result.ServerProcessId, Is.EqualTo(Environment.ProcessId));
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(1));
        }
    }

    [Test]
    public void TrySend_CalledTwice_ServerAcceptsBothRequests() {
        int calls = 0;
        using ActivationPipeServer server = CreateServer(() => Interlocked.Increment(ref calls));
        server.Start();

        SignalResult first = ActivationPipeClient.TrySend(pipeName, appId, WaitLimit);
        SignalResult second = ActivationPipeClient.TrySend(pipeName, appId, WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first.IsAccepted, Is.True);
            Assert.That(second.IsAccepted, Is.True);
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(2));
        }
    }

    [Test]
    public void TrySend_NoServer_ReturnsNoResponseWithinTimeout() {
        SignalResult result = ActivationPipeClient.TrySend(pipeName, appId, TimeSpan.FromMilliseconds(300));

        Assert.That(result.IsAccepted, Is.False);
    }

    [Test]
    public async Task Server_InvalidCommandWritten_DoesNotCallHandlerAndDoesNotReplyAsync() {
        int calls = 0;
        using ActivationPipeServer server = CreateServer(() => Interlocked.Increment(ref calls));
        server.Start();
        using CancellationTokenSource cancellation = new(WaitLimit);
        using NamedPipeClientStream client = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(cancellation.Token);

        await client.WriteAsync(Encoding.UTF8.GetBytes("not-the-command\n"), cancellation.Token);
        string? reply = await ActivationProtocol.ReadLineAsync(client, cancellation.Token);

        using (Assert.EnterMultipleScope()) {
            Assert.That(reply, Is.Null);
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(0));
        }
    }

    [Test]
    public void TrySend_DifferentAppIdOnSamePipe_ReturnsNoResponseAndDoesNotCallHandler() {
        int calls = 0;
        using ActivationPipeServer server = CreateServer(() => Interlocked.Increment(ref calls));
        server.Start();

        SignalResult result = ActivationPipeClient.TrySend(pipeName, "Other.App", WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsAccepted, Is.False);
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(0));
        }
    }

    [Test]
    public void Start_SecondServerWithSamePipeName_Throws() {
        using ActivationPipeServer first = CreateServer(() => { });
        using ActivationPipeServer second = CreateServer(() => { });
        first.Start();

        Assert.Catch(second.Start);
    }

    [Test]
    public void Dispose_AfterStart_ReleasesPipeNameForNextServer() {
        ActivationPipeServer first = CreateServer(() => { });
        first.Start();
        first.Dispose();
        using ActivationPipeServer second = CreateServer(() => { });

        Assert.DoesNotThrow(second.Start);
    }

    [Test]
    public void TrySend_ServerRunning_AllowsForegroundForServerProcessBeforeHandlerRuns() {
        int allowedProcessId = 0;
        bool allowedBeforeHandler = false;
        using ActivationPipeServer server = CreateServer(() => allowedBeforeHandler = Volatile.Read(ref allowedProcessId) != 0);
        server.Start();

        SignalResult result = ActivationPipeClient.TrySend(
            pipeName,
            appId,
            WaitLimit,
            processId => Volatile.Write(ref allowedProcessId, processId)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsAccepted, Is.True);
            Assert.That(Volatile.Read(ref allowedProcessId), Is.EqualTo(Environment.ProcessId));
            Assert.That(allowedBeforeHandler, Is.True);
        }
    }

    [Test]
    public async Task Dispose_ActivationHandlerBlocksUntilReleased_ReturnsWithinBoundAsync() {
        using ManualResetEventSlim handlerEntered = new();
        using ManualResetEventSlim releaseHandler = new();
        ActivationPipeServer server = CreateServer(() => {
            handlerEntered.Set();

            // 處理常式不會自行返回，直到測試在斷言之後放行；沒有上限的等待實作會使 Dispose 卡到這裡。
            releaseHandler.Wait();
        });
        server.Start();
        Task<SignalResult> client = Task.Run(() => ActivationPipeClient.TrySend(pipeName, appId, WaitLimit));
        Assert.That(handlerEntered.Wait(WaitLimit), Is.True);

        bool disposedInTime;
        try {
            Task dispose = Task.Run(server.Dispose);
            disposedInTime = await Task.WhenAny(dispose, Task.Delay(DisposeBound)) == dispose;
        } finally {
            releaseHandler.Set();
        }

        await client;

        Assert.That(disposedInTime, Is.True);
    }

    [Test]
    public async Task Dispose_ActivationHandlerBlocked_ClosesPipeSoConnectedClientSeesEndWhileHandlerStillBlockedAsync() {
        using ManualResetEventSlim handlerEntered = new();
        using ManualResetEventSlim releaseHandler = new();
        ActivationPipeServer server = CreateServer(() => {
            handlerEntered.Set();
            releaseHandler.Wait();
        });
        server.Start();
        using NamedPipeClientStream client = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        using CancellationTokenSource cancellation = new(WaitLimit);
        await client.ConnectAsync(cancellation.Token);
        await client.WriteAsync(Encoding.UTF8.GetBytes(ActivationProtocol.FormatCommand(appId)), cancellation.Token);
        Assert.That(handlerEntered.Wait(WaitLimit), Is.True);

        Task dispose = Task.Run(server.Dispose);
        Task<string?> read = ReadReplyOrNullAsync(client);
        bool endedWhileHandlerBlocked;
        try {
            endedWhileHandlerBlocked = await Task.WhenAny(read, Task.Delay(WaitLimit)) == read;
        } finally {
            releaseHandler.Set();
        }

        await dispose.WaitAsync(WaitLimit);
        string? reply = endedWhileHandlerBlocked ? await read : null;
        using (Assert.EnterMultipleScope()) {
            Assert.That(endedWhileHandlerBlocked, Is.True);
            Assert.That(reply, Is.Null);
        }
    }

    [Test]
    public async Task Dispose_ActivationHandlerBlocked_ReleasesPipeNameWithoutWaitingForHandlerAsync() {
        using ManualResetEventSlim handlerEntered = new();
        using ManualResetEventSlim releaseHandler = new();
        ActivationPipeServer first = CreateServer(() => {
            handlerEntered.Set();
            releaseHandler.Wait();
        });
        first.Start();
        Task<SignalResult> client = Task.Run(() => ActivationPipeClient.TrySend(pipeName, appId, WaitLimit));
        Assert.That(handlerEntered.Wait(WaitLimit), Is.True);
        using ActivationPipeServer second = CreateServer(() => { });

        try {
            first.Dispose();

            Assert.That(second.Start, Throws.Nothing);
        } finally {
            releaseHandler.Set();
        }

        await client;
    }

    [Test]
    public void Dispose_CalledTwice_DoesNotThrow() {
        ActivationPipeServer server = CreateServer(() => { });
        server.Start();
        server.Dispose();

        Assert.That(server.Dispose, Throws.Nothing);
    }

    [Test]
    public void Dispose_NeverStartedAndCalledTwice_DoesNotThrow() {
        ActivationPipeServer server = CreateServer(() => { });
        server.Dispose();

        Assert.That(server.Dispose, Throws.Nothing);
    }

    [Test]
    public void Request_BeforeAttach_MergesIntoOneCallWhenHandlerIsAttached() {
        PendingActivationRelay relay = new();
        int calls = 0;

        relay.Request();
        relay.Request();
        relay.Attach(() => calls++);

        Assert.That(calls, Is.EqualTo(1));
    }

    [Test]
    public void Request_AfterAttach_CallsHandlerImmediately() {
        PendingActivationRelay relay = new();
        int calls = 0;
        relay.Attach(() => calls++);

        relay.Request();
        relay.Request();

        Assert.That(calls, Is.EqualTo(2));
    }

    [Test]
    public void Attach_NoPendingRequest_DoesNotCallHandler() {
        PendingActivationRelay relay = new();
        int calls = 0;

        relay.Attach(() => calls++);

        Assert.That(calls, Is.EqualTo(0));
    }

    [Test]
    public void Attach_NullHandler_ThrowsArgumentNullException() {
        PendingActivationRelay relay = new();

        Assert.Throws<ArgumentNullException>(() => relay.Attach(null!));
    }

    private static async Task<string?> ReadReplyOrNullAsync(NamedPipeClientStream client) {
        try {
            return await ActivationProtocol.ReadLineAsync(client, CancellationToken.None);
        } catch (IOException) {
            // 伺服端關閉管道時，用戶端的讀取可能以中斷的管道結束。
            return null;
        }
    }

    private ActivationPipeServer CreateServer(Action onActivate) {
        return new ActivationPipeServer(pipeName, appId, onActivate, NullLogger.Instance);
    }
}
