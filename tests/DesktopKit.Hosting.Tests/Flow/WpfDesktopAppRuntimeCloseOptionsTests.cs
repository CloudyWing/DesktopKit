using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using CloudyWing.DesktopKit.Wpf;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class WpfDesktopAppRuntimeCloseOptionsTests {
    [Test]
    public void CreateCloseOptions_DisplayNameSet_UsesDisplayNameAsNoticeTitle() {
        DesktopApp app = HostTestHelpers.CreateApp(options => options.DisplayName = "我的 App");

        WindowCloseOptions result = WpfDesktopAppRuntime.CreateCloseOptions(app, null);

        Assert.That(result.NoticeTitle, Is.EqualTo("我的 App"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" ")]
    public void CreateCloseOptions_DisplayNameBlank_UsesAppIdAsNoticeTitle(string? displayName) {
        DesktopApp app = HostTestHelpers.CreateApp(options => options.DisplayName = displayName);

        WindowCloseOptions result = WpfDesktopAppRuntime.CreateCloseOptions(app, null);

        Assert.That(result.NoticeTitle, Is.EqualTo("Test.Host"));
    }

    [TestCase("自訂標題")]
    [TestCase(null)]
    public void CreateCloseOptions_ConfigureSetsNoticeTitle_KeepsConfiguredValue(string? title) {
        DesktopApp app = HostTestHelpers.CreateApp(options => {
            options.DisplayName = "我的 App";
            options.MainWindow.CloseController.Configure = (close, _) => close.NoticeTitle = title;
        });

        WindowCloseOptions result = WpfDesktopAppRuntime.CreateCloseOptions(app, null);

        Assert.That(result.NoticeTitle, Is.EqualTo(title));
    }

    [Test]
    public void CreateCloseOptions_BusyCoordinatorGiven_IsVisibleToConfigure() {
        IBusyCoordinator coordinator = Substitute.For<IBusyCoordinator>();
        IBusyCoordinator? seenByConfigure = null;
        DesktopApp app = HostTestHelpers.CreateApp(options =>
            options.MainWindow.CloseController.Configure = (close, _) => seenByConfigure = close.BusyCoordinator
        );

        WindowCloseOptions result = WpfDesktopAppRuntime.CreateCloseOptions(app, coordinator);

        using (Assert.EnterMultipleScope()) {
            Assert.That(seenByConfigure, Is.SameAs(coordinator));
            Assert.That(result.BusyCoordinator, Is.SameAs(coordinator));
        }
    }
}
