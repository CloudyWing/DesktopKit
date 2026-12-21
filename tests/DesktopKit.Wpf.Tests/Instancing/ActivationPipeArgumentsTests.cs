using System.IO.Pipes;
using System.Text;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class ActivationPipeArgumentsTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    private string appId = "";
    private string pipeName = "";

    [SetUp]
    public void SetUp() {
        string unique = Guid.NewGuid().ToString("N");
        appId = "Test." + unique;
        pipeName = "CloudyWing.DesktopKit.ArgTest-" + unique;
    }

    [Test]
    public void TrySend_ArgumentsProvided_ServerHandlerReceivesSameArguments() {
        List<ActivationRequest> received = [];
        using ActivationPipeServer server = CreateServer(received.Add);
        server.Start();

        SignalResult result = ActivationPipeClient.TrySend(
            pipeName,
            appId,
            WaitLimit,
            null,
            new ActivationRequest(["--route=/a", "a b", "中文"], false)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsAccepted, Is.True);
            Assert.That(received, Has.Count.EqualTo(1));
            Assert.That(received[0].Arguments, Is.EqualTo(new[] { "--route=/a", "a b", "中文" }));
            Assert.That(received[0].IsTruncated, Is.False);
        }
    }

    [Test]
    public void TrySend_NoRequest_ServerHandlerReceivesEmptyNotTruncated() {
        List<ActivationRequest> received = [];
        using ActivationPipeServer server = CreateServer(received.Add);
        server.Start();

        SignalResult result = ActivationPipeClient.TrySend(pipeName, appId, WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsAccepted, Is.True);
            Assert.That(received, Has.Count.EqualTo(1));
            Assert.That(received[0].Arguments, Is.Empty);
            Assert.That(received[0].IsTruncated, Is.False);
        }
    }

    [Test]
    public async Task Server_V1CommandWrittenByOldClient_IsAcceptedAndRepliesOkAsync() {
        List<ActivationRequest> received = [];
        using ActivationPipeServer server = CreateServer(received.Add);
        server.Start();
        using CancellationTokenSource cancellation = new(WaitLimit);
        using NamedPipeClientStream client = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(cancellation.Token);

        await client.WriteAsync(Encoding.UTF8.GetBytes(appId + ".Activate/1\n"), cancellation.Token);
        string? reply = await ActivationProtocol.ReadLineAsync(client, cancellation.Token);

        using (Assert.EnterMultipleScope()) {
            Assert.That(ActivationProtocol.TryParseResponse(reply, out int processId), Is.True);
            Assert.That(processId, Is.EqualTo(Environment.ProcessId));
            Assert.That(received, Has.Count.EqualTo(1));
            Assert.That(received[0].Arguments, Is.Empty);
        }
    }

    [Test]
    public void TrySend_ArgumentsLimitedByCaller_ServerReceivesTruncatedWithFlag() {
        List<ActivationRequest> received = [];
        using ActivationPipeServer server = CreateServer(received.Add);
        server.Start();
        ActivationRequest limited = ActivationArguments.Limit([.. Enumerable.Range(0, 40).Select(i => "arg" + i)]);

        ActivationPipeClient.TrySend(pipeName, appId, WaitLimit, null, limited);

        using (Assert.EnterMultipleScope()) {
            Assert.That(received, Has.Count.EqualTo(1));
            Assert.That(received[0].Arguments, Has.Count.EqualTo(32));
            Assert.That(received[0].IsTruncated, Is.True);
        }
    }

    [Test]
    public void TrySend_HandlerCountIsOneWhenTrySendReturns() {
        int calls = 0;
        using ActivationPipeServer server = CreateServer(_ => Interlocked.Increment(ref calls));
        server.Start();

        ActivationPipeClient.TrySend(pipeName, appId, WaitLimit, null, new ActivationRequest(["a"], false));

        Assert.That(Volatile.Read(ref calls), Is.EqualTo(1));
    }

    [Test]
    public void Server_TruncatedArguments_WritesWarningWithCountsButNotArgumentContent() {
        ListLogger<ActivationPipeServer> logger = new();
        using ActivationPipeServer server = new(pipeName, appId, _ => { }, logger);
        server.Start();

        ActivationPipeClient.TrySend(pipeName, appId, WaitLimit, null, new ActivationRequest(["secret-token"], true));

        IReadOnlyList<ListLogger<ActivationPipeServer>.LogEntry> warnings = logger.Of(LogLevel.Warning);
        using (Assert.EnterMultipleScope()) {
            Assert.That(warnings, Has.Count.EqualTo(1));
            Assert.That(warnings[0].EventId.Id, Is.EqualTo(4206));
            Assert.That(warnings[0].Message, Does.Contain("1"));
            Assert.That(warnings[0].Message, Does.Not.Contain("secret-token"));
        }
    }

    [Test]
    public async Task Server_RawV2LineExceedingMaxLineBytes_DoesNotCallHandlerAndDoesNotReplyAsync() {
        int calls = 0;
        using ActivationPipeServer server = CreateServer(_ => Interlocked.Increment(ref calls));
        server.Start();
        using CancellationTokenSource cancellation = new(WaitLimit);
        using NamedPipeClientStream client = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(cancellation.Token);
        string line = appId + ".Activate/2 0 " + new string('A', ActivationProtocol.MaxLineBytesV2) + "\n";

        await client.WriteAsync(Encoding.UTF8.GetBytes(line), cancellation.Token);
        string? reply = await ActivationProtocol.ReadLineAsync(client, cancellation.Token);

        using (Assert.EnterMultipleScope()) {
            Assert.That(reply, Is.Null);
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(0));
        }
    }

    [Test]
    public async Task Server_InvalidBase64V2_DoesNotCallHandlerAndDoesNotReplyAsync() {
        int calls = 0;
        using ActivationPipeServer server = CreateServer(_ => Interlocked.Increment(ref calls));
        server.Start();
        using CancellationTokenSource cancellation = new(WaitLimit);
        using NamedPipeClientStream client = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(cancellation.Token);

        await client.WriteAsync(Encoding.UTF8.GetBytes(appId + ".Activate/2 0 !!!\n"), cancellation.Token);
        string? reply = await ActivationProtocol.ReadLineAsync(client, cancellation.Token);

        using (Assert.EnterMultipleScope()) {
            Assert.That(reply, Is.Null);
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(0));
        }
    }

    [Test]
    public void Server_DifferentAppIdV2_DoesNotCallHandler() {
        int calls = 0;
        using ActivationPipeServer server = CreateServer(_ => Interlocked.Increment(ref calls));
        server.Start();

        SignalResult result = ActivationPipeClient.TrySend(
            pipeName,
            "Other.App",
            TimeSpan.FromMilliseconds(500),
            null,
            new ActivationRequest(["a"], false)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsAccepted, Is.False);
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(0));
        }
    }

    private ActivationPipeServer CreateServer(Action<ActivationRequest> onActivate) {
        return new ActivationPipeServer(pipeName, appId, onActivate, NullLogger.Instance);
    }
}
