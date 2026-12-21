using CloudyWing.DesktopKit.Hosting.Tests.Flow;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests;

[TestFixture]
internal sealed class DesktopAppOptionsTests {
    [Test]
    public void Validate_ValidOptions_DoesNotThrow() {
        DesktopAppOptions sut = CreateOptions();

        Assert.DoesNotThrow(sut.Validate);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Validate_BlankAppId_ThrowsArgumentException(string appId) {
        DesktopAppOptions sut = CreateOptions(appId);

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [Test]
    public void Validate_AppIdWithInvalidFileNameChar_ThrowsArgumentException() {
        DesktopAppOptions sut = CreateOptions("My|App");

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [Test]
    public void Validate_RootComponentTypeNull_ThrowsArgumentException() {
        DesktopAppOptions sut = new() { AppId = "Test.App", RootComponentType = null! };

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [Test]
    public void Validate_RootComponentTypeNotComponent_ThrowsArgumentException() {
        DesktopAppOptions sut = new() { AppId = "Test.App", RootComponentType = typeof(string) };

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [TestCase("我的App")]
    [TestCase("My App")]
    [TestCase("My+App")]
    public void Validate_SingleInstanceEnabledAndAppIdOutsideAllowedChars_ThrowsArgumentException(string appId) {
        DesktopAppOptions sut = CreateOptions(appId);

        ArgumentException? exception = Assert.Throws<ArgumentException>(sut.Validate);

        Assert.That(exception!.ParamName, Is.EqualTo(nameof(DesktopAppOptions.AppId)));
    }

    [Test]
    public void Validate_SingleInstanceDisabledAndAppIdWithSpace_DoesNotThrow() {
        DesktopAppOptions sut = CreateOptions("My App");
        sut.SingleInstance.IsEnabled = false;

        Assert.DoesNotThrow(sut.Validate);
    }

    [Test]
    public void Validate_SingleInstanceConfiguredAndAppIdWithSpace_DoesNotThrow() {
        DesktopAppOptions sut = CreateOptions("My App");
        sut.SingleInstance.Configure = (options, _) => options.AppId = "MyApp";

        Assert.DoesNotThrow(sut.Validate);
    }

    [Test]
    public void Validate_SingleInstanceReplacedAndAppIdWithSpace_DoesNotThrow() {
        DesktopAppOptions sut = CreateOptions("My App");
        sut.SingleInstance.Replacement = _ => true;

        Assert.DoesNotThrow(sut.Validate);
    }

    [TestCase(".")]
    [TestCase("..")]
    public void Validate_SingleInstanceDisabledAndAppIdIsDotSegment_ThrowsArgumentException(string appId) {
        DesktopAppOptions sut = CreateOptions(appId);
        sut.SingleInstance.IsEnabled = false;

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [TestCase("MyApp.")]
    [TestCase("MyApp ")]
    public void Validate_SingleInstanceDisabledAndAppIdEndsWithDotOrSpace_ThrowsOnWindows(string appId) {
        DesktopAppOptions sut = CreateOptions(appId);
        sut.SingleInstance.IsEnabled = false;

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [TestCase(".")]
    [TestCase("..")]
    [TestCase("Data.")]
    public void Validate_StorageAppNameInvalid_ThrowsArgumentExceptionNamingStorageAppName(string storageAppName) {
        DesktopAppOptions sut = CreateOptions();
        sut.StorageAppName = storageAppName;

        ArgumentException? exception = Assert.Throws<ArgumentException>(sut.Validate);

        Assert.That(exception!.ParamName, Is.EqualTo(nameof(DesktopAppOptions.StorageAppName)));
    }

    [Test]
    public void Validate_StorageAppNameWithInvalidFileNameChar_ThrowsArgumentException() {
        DesktopAppOptions sut = CreateOptions();
        sut.StorageAppName = "a|b";

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [Test]
    public void Validate_StorageAppNameValid_DoesNotThrow() {
        DesktopAppOptions sut = CreateOptions();
        sut.StorageAppName = "我的 App";

        Assert.DoesNotThrow(sut.Validate);
    }

    [Test]
    public void Validate_StartupRegistrationValueNameValid_DoesNotThrow() {
        DesktopAppOptions sut = CreateOptions();
        sut.Velopack.StartupRegistrationValueName = "MyApp";

        Assert.DoesNotThrow(sut.Validate);
    }

    [Test]
    public void Validate_StartupRegistrationValueNameNull_DoesNotThrow() {
        DesktopAppOptions sut = CreateOptions();
        sut.Velopack.StartupRegistrationValueName = null;

        Assert.DoesNotThrow(sut.Validate);
    }

    [TestCase("")]
    [TestCase("  ")]
    [TestCase(@"A\B")]
    [TestCase("A\u0001B")]
    public void Validate_StartupRegistrationValueNameInvalid_ThrowsArgumentException(string valueName) {
        DesktopAppOptions sut = CreateOptions();
        sut.Velopack.StartupRegistrationValueName = valueName;

        ArgumentException? exception = Assert.Throws<ArgumentException>(sut.Validate);

        Assert.That(exception!.ParamName, Is.EqualTo(nameof(DesktopAppOptions.Velopack)));
    }

    [Test]
    public void RenderFailureRecovery_Default_IsEnabledWithoutConfigure() {
        DesktopAppOptions sut = CreateOptions();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.RenderFailureRecovery.IsEnabled, Is.True);
            Assert.That(sut.RenderFailureRecovery.Configure, Is.Null);
        }
    }

    [Test]
    public void RenderFailureRecoveryOptions_Default_UsesRecommendedValues() {
        RenderFailureRecoveryOptions sut = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.UnresponsiveTimeout, Is.EqualTo(TimeSpan.FromSeconds(60)));
            Assert.That(sut.ActiveOperationsTimeout, Is.EqualTo(TimeSpan.FromMinutes(2)));
            Assert.That(sut.MaxRestarts, Is.EqualTo(3));
            Assert.That(sut.RestartWindow, Is.EqualTo(TimeSpan.FromMinutes(10)));
            Assert.That(sut.PreviousProcessExitTimeout, Is.EqualTo(TimeSpan.FromSeconds(30)));
        }
    }

    [Test]
    public void RenderFailureRecoveryOptionsValidate_Default_DoesNotThrow() {
        RenderFailureRecoveryOptions sut = new();

        Assert.DoesNotThrow(sut.Validate);
    }

    [TestCase(nameof(RenderFailureRecoveryOptions.UnresponsiveTimeout), 0)]
    [TestCase(nameof(RenderFailureRecoveryOptions.UnresponsiveTimeout), -1)]
    [TestCase(nameof(RenderFailureRecoveryOptions.ActiveOperationsTimeout), 0)]
    [TestCase(nameof(RenderFailureRecoveryOptions.RestartWindow), 0)]
    [TestCase(nameof(RenderFailureRecoveryOptions.PreviousProcessExitTimeout), 0)]
    [TestCase(nameof(RenderFailureRecoveryOptions.PreviousProcessExitTimeout), -1)]
    public void RenderFailureRecoveryOptionsValidate_TimeSpanNotPositive_ThrowsNamingTheProperty(string property, int seconds) {
        RenderFailureRecoveryOptions sut = CreateRecoveryOptions(property, TimeSpan.FromSeconds(seconds));

        ArgumentOutOfRangeException? exception = Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);

        Assert.That(exception!.ParamName, Is.EqualTo(property));
    }

    [TestCase(nameof(RenderFailureRecoveryOptions.UnresponsiveTimeout))]
    [TestCase(nameof(RenderFailureRecoveryOptions.ActiveOperationsTimeout))]
    [TestCase(nameof(RenderFailureRecoveryOptions.RestartWindow))]
    [TestCase(nameof(RenderFailureRecoveryOptions.PreviousProcessExitTimeout))]
    public void RenderFailureRecoveryOptionsValidate_TimeSpanAboveMilliseconds_ThrowsNamingTheProperty(string property) {
        TimeSpan tooLong = TimeSpan.FromMilliseconds((double)int.MaxValue + 1);
        RenderFailureRecoveryOptions sut = CreateRecoveryOptions(property, tooLong);

        ArgumentOutOfRangeException? exception = Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);

        Assert.That(exception!.ParamName, Is.EqualTo(property));
    }

    [Test]
    public void RenderFailureRecoveryOptionsValidate_TimeSpanAtUpperBound_DoesNotThrow() {
        RenderFailureRecoveryOptions sut = new() { UnresponsiveTimeout = TimeSpan.FromMilliseconds(int.MaxValue) };

        Assert.DoesNotThrow(sut.Validate);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void RenderFailureRecoveryOptionsValidate_MaxRestartsBelowOne_ThrowsNamingTheProperty(int maxRestarts) {
        RenderFailureRecoveryOptions sut = new() { MaxRestarts = maxRestarts };

        ArgumentOutOfRangeException? exception = Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);

        Assert.That(exception!.ParamName, Is.EqualTo(nameof(RenderFailureRecoveryOptions.MaxRestarts)));
    }

    private static RenderFailureRecoveryOptions CreateRecoveryOptions(string property, TimeSpan value) {
        RenderFailureRecoveryOptions options = new();
        switch (property) {
            case nameof(RenderFailureRecoveryOptions.UnresponsiveTimeout):
                options.UnresponsiveTimeout = value;
                break;
            case nameof(RenderFailureRecoveryOptions.ActiveOperationsTimeout):
                options.ActiveOperationsTimeout = value;
                break;
            case nameof(RenderFailureRecoveryOptions.RestartWindow):
                options.RestartWindow = value;
                break;
            case nameof(RenderFailureRecoveryOptions.PreviousProcessExitTimeout):
                options.PreviousProcessExitTimeout = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(property));
        }

        return options;
    }

    private static DesktopAppOptions CreateOptions(string appId = "Test.App") {
        return new DesktopAppOptions { AppId = appId, RootComponentType = typeof(TestRootComponent) };
    }
}
