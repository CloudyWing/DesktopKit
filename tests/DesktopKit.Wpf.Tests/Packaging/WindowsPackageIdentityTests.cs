using CloudyWing.DesktopKit.Wpf;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Packaging;

[TestFixture]
public class WindowsPackageIdentityTests {
    [Test]
    public void Current_UnpackagedProcess_HasNoIdentityAndNullProperties() {
        WindowsPackageIdentity identity = WindowsPackageIdentity.Current;

        using (Assert.EnterMultipleScope()) {
            Assert.That(identity.HasIdentity, Is.False);
            Assert.That(identity.PackageFamilyName, Is.Null);
            Assert.That(identity.PackageFullName, Is.Null);
            Assert.That(identity.LocalApplicationDataPath, Is.Null);
        }
    }

    [Test]
    public void Current_AccessedTwice_ReturnsSameInstance() {
        Assert.That(WindowsPackageIdentity.Current, Is.SameAs(WindowsPackageIdentity.Current));
    }
}
