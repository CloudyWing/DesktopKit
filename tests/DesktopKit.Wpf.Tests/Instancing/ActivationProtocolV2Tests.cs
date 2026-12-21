using System.IO;
using System.Text;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class ActivationProtocolV2Tests {
    private const string AppId = "App.X";

    [Test]
    public void FormatCommand_NoArgumentsNotTruncated_ReturnsExactV1Command() {
        string result = ActivationProtocol.FormatCommand(AppId, ActivationRequest.None);

        Assert.That(result, Is.EqualTo("App.X.Activate/1\n"));
    }

    [Test]
    public void FormatCommand_WithArguments_ReturnsV2LineWithZeroFlagAndBase64Tokens() {
        string result = ActivationProtocol.FormatCommand(AppId, new ActivationRequest(["a", "中文"], false));

        Assert.That(result, Is.EqualTo("App.X.Activate/2 0 YQ== 5Lit5paH\n"));
    }

    [Test]
    public void FormatCommand_TruncatedWithNoArguments_ReturnsV2LineWithFlagOne() {
        string result = ActivationProtocol.FormatCommand(AppId, new ActivationRequest([], true));

        Assert.That(result, Is.EqualTo("App.X.Activate/2 1\n"));
    }

    [Test]
    public void FormatCommand_SingleEmptyArgument_ReturnsTrailingSpaceLine() {
        string result = ActivationProtocol.FormatCommand(AppId, new ActivationRequest([""], false));

        Assert.That(result, Is.EqualTo("App.X.Activate/2 0 \n"));
    }

    [Test]
    public void TryParseCommand_V1Command_ReturnsEmptyArgumentsNotTruncated() {
        bool parsed = ActivationProtocol.TryParseCommand(AppId, "App.X.Activate/1", out ActivationRequest request);

        using (Assert.EnterMultipleScope()) {
            Assert.That(parsed, Is.True);
            Assert.That(request.Arguments, Is.Empty);
            Assert.That(request.IsTruncated, Is.False);
        }
    }

    [TestCase("")]
    [TestCase("with space")]
    [TestCase("line\nbreak")]
    [TestCase("C:\\Program Files\\\"App\"\\a.txt")]
    [TestCase("中文")]
    [TestCase("😀 emoji")]
    [TestCase("x")]
    public void TryParseCommand_FormattedV2Command_RoundTripsArguments(string argument) {
        string line = ActivationProtocol.FormatCommand(AppId, new ActivationRequest([argument, "tail"], false)).TrimEnd('\n');

        bool parsed = ActivationProtocol.TryParseCommand(AppId, line, out ActivationRequest request);

        using (Assert.EnterMultipleScope()) {
            Assert.That(parsed, Is.True);
            Assert.That(request.Arguments, Is.EqualTo(new[] { argument, "tail" }));
            Assert.That(request.IsTruncated, Is.False);
        }
    }

    [Test]
    public void TryParseCommand_SenderFlagOne_KeepsTruncatedFlag() {
        bool parsed = ActivationProtocol.TryParseCommand(AppId, "App.X.Activate/2 1 YQ==", out ActivationRequest request);

        using (Assert.EnterMultipleScope()) {
            Assert.That(parsed, Is.True);
            Assert.That(request.Arguments, Is.EqualTo(new[] { "a" }));
            Assert.That(request.IsTruncated, Is.True);
        }
    }

    [Test]
    public void TryParseCommand_MoreThanMaxCountTokens_TruncatesToMaxCountAndFlags() {
        string line = "App.X.Activate/2 0" + string.Concat(Enumerable.Repeat(" YQ==", 40));

        bool parsed = ActivationProtocol.TryParseCommand(AppId, line, out ActivationRequest request);

        using (Assert.EnterMultipleScope()) {
            Assert.That(parsed, Is.True);
            Assert.That(request.Arguments, Has.Count.EqualTo(32));
            Assert.That(request.IsTruncated, Is.True);
        }
    }

    [Test]
    public void TryParseCommand_DecodedBytesOverMax_TruncatesAndFlags() {
        string line = "App.X.Activate/2 0 "
            + Convert.ToBase64String(new byte[4096].Select(_ => (byte)'a').ToArray()) + " "
            + Convert.ToBase64String(new byte[4096].Select(_ => (byte)'b').ToArray()) + " "
            + Convert.ToBase64String("c"u8.ToArray());

        bool parsed = ActivationProtocol.TryParseCommand(AppId, line, out ActivationRequest request);

        using (Assert.EnterMultipleScope()) {
            Assert.That(parsed, Is.True);
            Assert.That(request.Arguments, Has.Count.EqualTo(2));
            Assert.That(request.IsTruncated, Is.True);
        }
    }

    [TestCase("App.X.Activate/2")]
    [TestCase("App.X.Activate/2 2")]
    [TestCase("App.X.Activate/2 0 !!!")]
    [TestCase("App.X.Activate/2 0 /w==")]
    [TestCase("Other.Activate/2 0")]
    [TestCase("app.x.activate/2 0")]
    [TestCase(" App.X.Activate/2 0")]
    [TestCase("App.X.Activate/3 0")]
    [TestCase("App.X.Activate/1 0")]
    [TestCase(null)]
    [TestCase("")]
    public void TryParseCommand_InvalidInputs_ReturnsFalse(string? line) {
        bool parsed = ActivationProtocol.TryParseCommand(AppId, line, out ActivationRequest request);

        using (Assert.EnterMultipleScope()) {
            Assert.That(parsed, Is.False);
            Assert.That(request.Arguments, Is.Empty);
        }
    }

    [Test]
    public void IsActivateCommand_V2Command_ReturnsFalse() {
        Assert.That(ActivationProtocol.IsActivateCommand(AppId, "App.X.Activate/2"), Is.False);
    }

    [Test]
    public async Task ReadLineAsync_MaxBytesOverload_AcceptsLineLongerThanDefaultLimitAsync() {
        using MemoryStream accepted = new(Encoding.UTF8.GetBytes(new string('a', 12000) + "\n"));
        using MemoryStream rejected = new(Encoding.UTF8.GetBytes(new string('a', 20000) + "\n"));

        string? acceptedLine = await ActivationProtocol.ReadLineAsync(accepted, ActivationProtocol.MaxLineBytesV2, CancellationToken.None);
        string? rejectedLine = await ActivationProtocol.ReadLineAsync(rejected, ActivationProtocol.MaxLineBytesV2, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(acceptedLine, Has.Length.EqualTo(12000));
            Assert.That(rejectedLine, Is.Null);
        }
    }

    [Test]
    public async Task ReadLineAsync_BytesArriveOneAtATime_ReturnsLineAsync() {
        using OneByteStream stream = new(Encoding.UTF8.GetBytes("hello world\nignored"));

        string? line = await ActivationProtocol.ReadLineAsync(stream, CancellationToken.None);

        Assert.That(line, Is.EqualTo("hello world"));
    }

    [Test]
    public async Task ReadLineAsync_StreamEndsWithoutNewline_ReturnsNullAsync() {
        using MemoryStream stream = new("no newline"u8.ToArray());

        string? line = await ActivationProtocol.ReadLineAsync(stream, CancellationToken.None);

        Assert.That(line, Is.Null);
    }

    private sealed class OneByteStream : MemoryStream {
        public OneByteStream(byte[] data)
            : base(data) {
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
            return base.ReadAsync(buffer[..Math.Min(1, buffer.Length)], cancellationToken);
        }
    }
}
