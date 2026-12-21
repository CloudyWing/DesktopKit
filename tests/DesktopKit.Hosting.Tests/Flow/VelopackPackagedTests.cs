using CloudyWing.DesktopKit.Core;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class VelopackPackagedTests {
    private FakeDesktopAppRuntime fake = null!;
    private DesktopApp app = null!;

    [SetUp]
    public void SetUp() {
        fake = new FakeDesktopAppRuntime();
        DesktopAppOptions options = new() { AppId = "Test.App", RootComponentType = typeof(TestRootComponent) };
        app = new DesktopApp(options, fake);
    }

    [Test]
    public void RunConstruction_HasPackageIdentity_DoesNotRunVelopack() {
        IPackageIdentity identity = Substitute.For<IPackageIdentity>();
        identity.HasIdentity.Returns(true);
        fake.PackageIdentity = identity;

        app.StartupFlow.RunConstruction();

        Assert.That(fake.Steps, Is.Empty);
    }

    [Test]
    public void RunConstruction_NoPackageIdentity_RunsVelopack() {
        app.StartupFlow.RunConstruction();

        Assert.That(fake.Steps, Is.EqualTo(new[] { DesktopAppStep.Velopack }));
    }
}
