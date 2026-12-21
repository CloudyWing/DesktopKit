using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
public sealed class RuntimeCheckFlowTests {
    [Test]
    public void Run_RuntimeAvailable_ReturnsTrueWithoutPromptOrExit() {
        FakeDetector detector = new() { Version = "130.0.1" };
        FakePresenter presenter = new();
        List<int> exitCodes = [];

        bool result = RuntimeCheckFlow.Run(detector, presenter, exitCodes.Add, new WebView2RuntimeOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(presenter.Shown, Is.Empty);
            Assert.That(exitCodes, Is.Empty);
        }
    }

    [Test]
    public void Run_RuntimeMissing_ShowsDefaultPromptOnceAndExitsWithDefaultCode() {
        FakeDetector detector = new();
        FakePresenter presenter = new();
        List<int> exitCodes = [];
        WebView2RuntimeOptions options = new();

        bool result = RuntimeCheckFlow.Run(detector, presenter, exitCodes.Add, options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(presenter.Shown, Has.Count.EqualTo(1));
            Assert.That(presenter.Shown[0].Title, Is.EqualTo("缺少 WebView2 Runtime"));
            Assert.That(presenter.Shown[0].Text, Does.StartWith(options.Message));
            Assert.That(presenter.Shown[0].Text, Does.Contain("https://developer.microsoft.com/microsoft-edge/webview2/"));
            Assert.That(exitCodes, Is.EqualTo(new[] { -1 }));
        }
    }

    [Test]
    public void Run_RuntimeMissingWithCustomOptions_UsesCustomValues() {
        FakeDetector detector = new();
        FakePresenter presenter = new();
        List<int> exitCodes = [];
        WebView2RuntimeOptions options = new() {
            Title = "T",
            Message = "M",
            DownloadUrl = "https://x.test",
            ExitCode = 9
        };

        RuntimeCheckFlow.Run(detector, presenter, exitCodes.Add, options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(presenter.Shown[0].Title, Is.EqualTo("T"));
            Assert.That(presenter.Shown[0].Text, Does.StartWith("M"));
            Assert.That(presenter.Shown[0].Text, Does.Contain("https://x.test"));
            Assert.That(exitCodes, Is.EqualTo(new[] { 9 }));
        }
    }

    [Test]
    public void Constructor_DefaultOptions_UseChineseTextAndDefaultExitCode() {
        WebView2RuntimeOptions options = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(options.Title, Does.Contain("WebView2 Runtime"));
            Assert.That(options.Message, Does.Contain("請先安裝官方 Runtime"));
            Assert.That(options.ExitCode, Is.EqualTo(-1));
        }
    }

    [TestCase("")]
    [TestCase("  ")]
    public void Run_BlankDownloadUrl_OmitsDownloadPageLine(string downloadUrl) {
        FakeDetector detector = new();
        FakePresenter presenter = new();
        WebView2RuntimeOptions options = new() { DownloadUrl = downloadUrl };

        RuntimeCheckFlow.Run(detector, presenter, _ => { }, options);

        Assert.That(presenter.Shown[0].Text, Is.EqualTo(options.Message));
    }

    [Test]
    public void Run_DetectorThrowsOtherException_RethrowsWithoutPromptOrExit() {
        FakeDetector detector = new() { Failure = new InvalidOperationException("boom") };
        FakePresenter presenter = new();
        List<int> exitCodes = [];

        InvalidOperationException? thrown = Assert.Throws<InvalidOperationException>(
            () => RuntimeCheckFlow.Run(detector, presenter, exitCodes.Add, new WebView2RuntimeOptions())
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(thrown, Is.SameAs(detector.Failure));
            Assert.That(presenter.Shown, Is.Empty);
            Assert.That(exitCodes, Is.Empty);
        }
    }

    [TestCase("", "M")]
    [TestCase("T", " ")]
    public void Run_BlankTitleOrMessage_ThrowsArgumentException(string title, string message) {
        WebView2RuntimeOptions options = new() { Title = title, Message = message };

        Assert.Throws<ArgumentException>(
            () => RuntimeCheckFlow.Run(new FakeDetector(), new FakePresenter(), _ => { }, options)
        );
    }

    private sealed class FakeDetector : IWebView2RuntimeDetector {
        public string? Version { get; init; }

        public Exception? Failure { get; init; }

        public string? GetAvailableVersion() {
            if (Failure is not null) {
                throw Failure;
            }

            return Version;
        }
    }

    private sealed class FakePresenter : IRuntimeMissingPresenter {
        public List<(string Title, string Text)> Shown { get; } = [];

        public void Show(string title, string text) {
            Shown.Add((title, text));
        }
    }
}
