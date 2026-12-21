using System.Reflection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Architecture;

[TestFixture]
internal sealed class TestingDesktopPackageBoundaryTests {
    private const string TestingDesktopAssembly = "CloudyWing.DesktopKit.Testing.Desktop";

    [Test]
    public void TestingDesktopAssembly_References_DoNotContainTestFrameworks() {
        string[] referenceNames = GetReferenceNames();

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Has.None.StartWith("nunit").IgnoreCase);
            Assert.That(referenceNames, Has.None.StartWith("xunit").IgnoreCase);
            Assert.That(referenceNames, Has.None.StartWith("MSTest").IgnoreCase);
            Assert.That(referenceNames, Has.None.EqualTo("bunit"));
        }
    }

    [Test]
    public void TestingDesktopAssembly_References_DoNotContainHostingWpfOrMudBlazor() {
        string[] referenceNames = GetReferenceNames();

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.Hosting"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.Wpf"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.MudBlazor"));
            Assert.That(referenceNames, Has.None.EqualTo("MudBlazor"));
            Assert.That(referenceNames, Has.None.EqualTo("Microsoft.Extensions.Hosting"));
        }
    }

    private static string[] GetReferenceNames() {
        Assembly assembly = Assembly.Load(TestingDesktopAssembly);
        return [.. assembly.GetReferencedAssemblies().Select(reference => reference.Name ?? "")];
    }
}
