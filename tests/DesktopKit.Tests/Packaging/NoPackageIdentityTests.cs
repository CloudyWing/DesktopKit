using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Packaging;

[TestFixture]
public class NoPackageIdentityTests {
    [Test]
    public void Instance_Always_HasNoIdentityAndNullProperties() {
        IPackageIdentity identity = NoPackageIdentity.Instance;

        using (Assert.EnterMultipleScope()) {
            Assert.That(identity.HasIdentity, Is.False);
            Assert.That(identity.PackageFamilyName, Is.Null);
            Assert.That(identity.PackageFullName, Is.Null);
            Assert.That(identity.LocalApplicationDataPath, Is.Null);
        }
    }

    [Test]
    public void Instance_AccessedTwice_ReturnsSameInstance() {
        Assert.That(NoPackageIdentity.Instance, Is.SameAs(NoPackageIdentity.Instance));
    }
}
