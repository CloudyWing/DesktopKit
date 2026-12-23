using CloudyWing.DesktopKit.Wpf.Tests.Support;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
public sealed class WebViewHostOptionsPermissionTests {
    [Test]
    public void Constructor_Default_AllowedPermissionsIsNone() {
        Assert.That(new WebViewHostOptions().AllowedPermissions, Is.EqualTo(WebViewPermissions.None));
    }

    [Test]
    public void Validate_AllDefinedFlagsCombined_DoesNotThrow() {
        WebViewHostOptions sut = CreateValid();
        sut.AllowedPermissions = Enum.GetValues<WebViewPermissions>()
            .Aggregate(WebViewPermissions.None, (combined, flag) => combined | flag);

        Assert.DoesNotThrow(sut.Validate);
    }

    [TestCase(WebViewPermissions.Camera)]
    [TestCase(WebViewPermissions.PersistentStorage)]
    [TestCase(WebViewPermissions.LocalNetwork)]
    [TestCase(WebViewPermissions.LoopbackNetwork)]
    [TestCase(WebViewPermissions.Camera | WebViewPermissions.Microphone)]
    [TestCase(WebViewPermissions.Geolocation | WebViewPermissions.WindowManagement)]
    public void Validate_SingleFlagAndCombinations_DoesNotThrow(WebViewPermissions permissions) {
        WebViewHostOptions sut = CreateValid();
        sut.AllowedPermissions = permissions;

        Assert.DoesNotThrow(sut.Validate);
    }

    [Test]
    public void Validate_UndefinedPermissionBit_ThrowsArgumentException() {
        WebViewHostOptions sut = CreateValid();
        sut.AllowedPermissions = (WebViewPermissions)(1 << 20);

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    private static WebViewHostOptions CreateValid() {
        return new WebViewHostOptions { RootComponentType = typeof(FakeRootComponent) };
    }
}
