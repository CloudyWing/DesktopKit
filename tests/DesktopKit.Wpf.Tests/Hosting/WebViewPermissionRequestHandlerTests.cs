using Microsoft.Web.WebView2.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
public sealed class WebViewPermissionRequestHandlerTests {
    private List<Exception> saveFailures = null!;
    private List<Exception> failures = null!;
    private List<(string Kind, string State)> decisions = null!;

    [SetUp]
    public void SetUp() {
        saveFailures = [];
        failures = [];
        decisions = [];
    }

    [Test]
    public void Apply_AllowedKind_AllowsAndHandlesWithoutSavingToProfile() {
        FakeRequest request = new(CoreWebView2PermissionKind.Camera);

        Apply(request, WebViewPermissions.Camera);

        using (Assert.EnterMultipleScope()) {
            Assert.That(request.State, Is.EqualTo(CoreWebView2PermissionState.Allow));
            Assert.That(request.Handled, Is.True);
            Assert.That(request.SavesInProfile, Is.False);
            Assert.That(decisions, Is.EqualTo(new[] { ("Camera", "Allow") }));
            Assert.That(failures, Is.Empty);
        }
    }

    [Test]
    public void Apply_KindNotAllowed_DeniesAndHandles() {
        FakeRequest request = new(CoreWebView2PermissionKind.Microphone);

        Apply(request, WebViewPermissions.Camera);

        using (Assert.EnterMultipleScope()) {
            Assert.That(request.State, Is.EqualTo(CoreWebView2PermissionState.Deny));
            Assert.That(request.Handled, Is.True);
        }
    }

    [Test]
    public void Apply_SavesInProfileThrows_StillDeniesHandlesAndLogsSaveFailure() {
        FakeRequest request = new(CoreWebView2PermissionKind.Camera) {
            SavesInProfileFailure = new InvalidOperationException("unsupported")
        };

        Apply(request, WebViewPermissions.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(request.State, Is.EqualTo(CoreWebView2PermissionState.Deny));
            Assert.That(request.Handled, Is.True);
            Assert.That(saveFailures, Has.Count.EqualTo(1));
            Assert.That(failures, Is.Empty);
        }
    }

    [Test]
    public void Apply_SavesInProfileThrowsAndKindAllowed_StillAppliesAllowList() {
        FakeRequest request = new(CoreWebView2PermissionKind.Camera) {
            SavesInProfileFailure = new InvalidOperationException("unsupported")
        };

        Apply(request, WebViewPermissions.Camera);

        using (Assert.EnterMultipleScope()) {
            Assert.That(request.State, Is.EqualTo(CoreWebView2PermissionState.Allow));
            Assert.That(request.Handled, Is.True);
        }
    }

    [Test]
    public void Apply_ReadingKindThrows_KeepsDenyHandlesAndLogsFailure() {
        FakeRequest request = new(CoreWebView2PermissionKind.Camera) {
            KindFailure = new InvalidOperationException("kind")
        };

        Apply(request, WebViewPermissions.Camera);

        using (Assert.EnterMultipleScope()) {
            Assert.That(request.State, Is.EqualTo(CoreWebView2PermissionState.Deny));
            Assert.That(request.Handled, Is.True);
            Assert.That(failures, Has.Count.EqualTo(1));
            Assert.That(decisions, Is.Empty);
        }
    }

    private void Apply(FakeRequest request, WebViewPermissions allowed) {
        WebViewPermissionRequestHandler.Apply(
            request,
            allowed,
            saveFailures.Add,
            failures.Add,
            (kind, state) => decisions.Add((kind, state))
        );
    }

    private sealed class FakeRequest(CoreWebView2PermissionKind kind) : IWebViewPermissionRequest {
        private bool savesInProfile = true;

        public Exception? SavesInProfileFailure { get; init; }

        public Exception? KindFailure { get; init; }

        public CoreWebView2PermissionKind Kind => KindFailure is null ? kind : throw KindFailure;

        // 預設值與 WebView2 一致：未設定時會寫入設定檔，且狀態為預設。
        public bool SavesInProfile {
            get => savesInProfile;
            set => savesInProfile = SavesInProfileFailure is null ? value : throw SavesInProfileFailure;
        }

        public CoreWebView2PermissionState State { get; set; } = CoreWebView2PermissionState.Default;

        public bool Handled { get; set; }
    }
}
