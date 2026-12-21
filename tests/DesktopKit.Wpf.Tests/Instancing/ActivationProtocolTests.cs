using System.Text;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class ActivationProtocolTests {
    private const string AppId = "App.X";

    [Test]
    public void FormatCommand_AppId_EndsWithNewlineAndMatchesCommand() {
        string command = ActivationProtocol.FormatCommand(AppId);

        using (Assert.EnterMultipleScope()) {
            Assert.That(command, Is.EqualTo("App.X.Activate/1\n"));
            Assert.That(ActivationProtocol.IsActivateCommand(AppId, command.TrimEnd('\n')), Is.True);
        }
    }

    [Test]
    public void FormatResponse_ProcessId_ReturnsOkLine() {
        Assert.That(ActivationProtocol.FormatResponse(123), Is.EqualTo("OK 123\n"));
    }

    [Test]
    public void TryParseResponse_FormattedResponse_ReturnsProcessId() {
        bool result = ActivationProtocol.TryParseResponse("OK 123", out int processId);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(processId, Is.EqualTo(123));
        }
    }

    [TestCase("App.X.Activate/2")]
    [TestCase("Other.Activate/1")]
    [TestCase(" App.X.Activate/1")]
    [TestCase("App.X.Activate/1 ")]
    [TestCase("app.x.activate/1")]
    [TestCase("")]
    [TestCase(null)]
    public void IsActivateCommand_NotExactCommand_ReturnsFalse(string? line) {
        Assert.That(ActivationProtocol.IsActivateCommand(AppId, line), Is.False);
    }

    [TestCase("OK 0")]
    [TestCase("OK")]
    [TestCase("OK ")]
    [TestCase("NO 1")]
    [TestCase("OK -5")]
    [TestCase("OK 12a")]
    [TestCase("ok 1")]
    [TestCase(null)]
    public void TryParseResponse_InvalidLine_ReturnsFalse(string? line) {
        Assert.That(ActivationProtocol.TryParseResponse(line, out _), Is.False);
    }

    [Test]
    public async Task ReadLineAsync_LineWithNewline_ReturnsLineWithoutNewlineAsync() {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes("abc\ndef\n"));

        string? first = await ActivationProtocol.ReadLineAsync(stream, CancellationToken.None);
        string? second = await ActivationProtocol.ReadLineAsync(stream, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo("abc"));
            Assert.That(second, Is.EqualTo("def"));
        }
    }

    [Test]
    public async Task ReadLineAsync_NoNewlineBeforeEndOfStream_ReturnsNullAsync() {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes("abc"));

        string? line = await ActivationProtocol.ReadLineAsync(stream, CancellationToken.None);

        Assert.That(line, Is.Null);
    }

    [Test]
    public async Task ReadLineAsync_MoreThanMaxBytes_ReturnsNullAsync() {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(new string('a', 300) + "\n"));

        string? line = await ActivationProtocol.ReadLineAsync(stream, CancellationToken.None);

        Assert.That(line, Is.Null);
    }

    [Test]
    public async Task ReadLineAsync_EmptyStream_ReturnsNullAsync() {
        using MemoryStream stream = new();

        string? line = await ActivationProtocol.ReadLineAsync(stream, CancellationToken.None);

        Assert.That(line, Is.Null);
    }

    [Test]
    public async Task ReadLineAsync_LineExactlyAtLimit_ReturnsLineAsync() {
        string content = new('a', ActivationProtocol.MaxLineBytes - 1);
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(content + "\n"));

        string? line = await ActivationProtocol.ReadLineAsync(stream, CancellationToken.None);

        Assert.That(line, Is.EqualTo(content));
    }
}
