using Microsoft.Web.WebView2.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
public sealed class WebViewPermissionPolicyTests {
    private static readonly CoreWebView2PermissionKind[] DefinedKinds = [.. Enum.GetValues<CoreWebView2PermissionKind>()];

    private static readonly WebViewPermissions AllFlags = Enum.GetValues<WebViewPermissions>()
        .Aggregate(WebViewPermissions.None, (combined, flag) => combined | flag);

    [TestCaseSource(nameof(DefinedKinds))]
    public void Decide_DefaultNone_DeniesEveryDefinedKind(CoreWebView2PermissionKind kind) {
        Assert.That(WebViewPermissionPolicy.Decide(kind, WebViewPermissions.None), Is.EqualTo(CoreWebView2PermissionState.Deny));
    }

    [Test]
    public void Decide_AllowedCamera_AllowsOnlyCamera() {
        IEnumerable<CoreWebView2PermissionKind> allowed = DefinedKinds
            .Where(kind => WebViewPermissionPolicy.Decide(kind, WebViewPermissions.Camera) == CoreWebView2PermissionState.Allow);

        Assert.That(allowed, Is.EqualTo(new[] { CoreWebView2PermissionKind.Camera }));
    }

    [TestCase(WebViewPermissions.LocalNetwork, CoreWebView2PermissionKind.LocalNetwork)]
    [TestCase(WebViewPermissions.LoopbackNetwork, CoreWebView2PermissionKind.LoopbackNetwork)]
    public void Decide_AllowedNetworkPermission_AllowsOnlyThatNetwork(WebViewPermissions permission, CoreWebView2PermissionKind expected) {
        IEnumerable<CoreWebView2PermissionKind> allowed = DefinedKinds
            .Where(kind => WebViewPermissionPolicy.Decide(kind, permission) == CoreWebView2PermissionState.Allow);

        Assert.That(allowed, Is.EqualTo(new[] { expected }));
    }

    [Test]
    public void Decide_MultipleFlagsAllowed_AllowsEachAndDeniesOthers() {
        WebViewPermissions allowed = WebViewPermissions.Microphone | WebViewPermissions.Geolocation;

        using (Assert.EnterMultipleScope()) {
            Assert.That(WebViewPermissionPolicy.Decide(CoreWebView2PermissionKind.Microphone, allowed), Is.EqualTo(CoreWebView2PermissionState.Allow));
            Assert.That(WebViewPermissionPolicy.Decide(CoreWebView2PermissionKind.Geolocation, allowed), Is.EqualTo(CoreWebView2PermissionState.Allow));
            Assert.That(WebViewPermissionPolicy.Decide(CoreWebView2PermissionKind.Camera, allowed), Is.EqualTo(CoreWebView2PermissionState.Deny));
            Assert.That(WebViewPermissionPolicy.Decide(CoreWebView2PermissionKind.Notifications, allowed), Is.EqualTo(CoreWebView2PermissionState.Deny));
        }
    }

    [Test]
    public void Decide_AllFlagsAllowed_AllowsEveryMappedKind() {
        IEnumerable<CoreWebView2PermissionKind> mapped = DefinedKinds.Where(kind => kind != CoreWebView2PermissionKind.UnknownPermission);

        Assert.That(
            mapped.All(kind => WebViewPermissionPolicy.Decide(kind, AllFlags) == CoreWebView2PermissionState.Allow),
            Is.True
        );
    }

    [Test]
    public void ToFlag_EveryDefinedKindExceptUnknown_HasDistinctNonNoneFlag() {
        // SDK 新增列舉值而尚未對應時此測試會失敗，提醒補上對應。
        WebViewPermissions[] flags = [.. DefinedKinds
            .Where(kind => kind != CoreWebView2PermissionKind.UnknownPermission)
            .Select(WebViewPermissionPolicy.ToFlag)];

        using (Assert.EnterMultipleScope()) {
            Assert.That(flags, Has.None.EqualTo(WebViewPermissions.None));
            Assert.That(flags, Is.Unique);
        }
    }

    [Test]
    public void Decide_UnknownPermission_DeniesEvenWhenAllFlagsAllowed() {
        Assert.That(
            WebViewPermissionPolicy.Decide(CoreWebView2PermissionKind.UnknownPermission, AllFlags),
            Is.EqualTo(CoreWebView2PermissionState.Deny)
        );
    }

    [Test]
    public void Decide_UndefinedKindValue_Denies() {
        Assert.That(
            WebViewPermissionPolicy.Decide((CoreWebView2PermissionKind)999, AllFlags),
            Is.EqualTo(CoreWebView2PermissionState.Deny)
        );
    }

    [Test]
    public void Decide_AnyInput_NeverReturnsDefault() {
        WebViewPermissions[] allowedSets = [WebViewPermissions.None, WebViewPermissions.Camera, AllFlags, (WebViewPermissions)(1 << 20)];
        IEnumerable<CoreWebView2PermissionKind> kinds = DefinedKinds.Append((CoreWebView2PermissionKind)999);

        foreach (CoreWebView2PermissionKind kind in kinds) {
            foreach (WebViewPermissions allowed in allowedSets) {
                Assert.That(
                    WebViewPermissionPolicy.Decide(kind, allowed),
                    Is.AnyOf(CoreWebView2PermissionState.Allow, CoreWebView2PermissionState.Deny)
                );
            }
        }
    }
}
