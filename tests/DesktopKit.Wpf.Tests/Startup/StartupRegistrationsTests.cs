using CloudyWing.DesktopKit.Core;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
public sealed class StartupRegistrationsTests {
    private static readonly StartupRegistrationOptions Options = new() { ValueName = "Test.App", StartupTaskId = "Custom" };

    [Test]
    public void Create_HasIdentity_ReturnsStartupTaskRegistration() {
        IPackageIdentity identity = Substitute.For<IPackageIdentity>();
        identity.HasIdentity.Returns(true);

        IStartupRegistration result = StartupRegistrations.Create(identity, Options);

        Assert.That(result, Is.TypeOf<StartupTaskRegistration>());
    }

    [Test]
    public void Create_NoIdentity_ReturnsRunKeyRegistration() {
        IStartupRegistration result = StartupRegistrations.Create(NoPackageIdentity.Instance, Options);

        Assert.That(result, Is.TypeOf<StartupRegistration>());
    }

    [Test]
    public void Create_NullIdentity_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => StartupRegistrations.Create(null!, Options));
    }
}
