using System.Reflection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Architecture;

[TestFixture]
internal sealed class HostingPackageBoundaryTests {
    private const string HostingAssembly = "CloudyWing.DesktopKit.Hosting";

    [Test]
    public void HostingAssembly_References_ContainWpfUpdatesMudBlazorAndHosting() {
        string[] referenceNames = GetReferenceNames();

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Does.Contain("CloudyWing.DesktopKit.Wpf"));
            Assert.That(referenceNames, Does.Contain("CloudyWing.DesktopKit.Updates"));
            Assert.That(referenceNames, Does.Contain("CloudyWing.DesktopKit.MudBlazor"));
            Assert.That(referenceNames, Does.Contain("Microsoft.Extensions.Hosting"));
        }
    }

    [Test]
    public void HostingAssembly_References_DoNotContainTestFrameworksOrTestingPackages() {
        string[] referenceNames = GetReferenceNames();

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Has.None.StartWith("nunit").IgnoreCase);
            Assert.That(referenceNames, Has.None.StartWith("xunit").IgnoreCase);
            Assert.That(referenceNames, Has.None.StartWith("MSTest").IgnoreCase);
            Assert.That(referenceNames, Has.None.EqualTo("bunit"));
            Assert.That(referenceNames, Has.None.EqualTo("FlaUI.Core"));
            Assert.That(referenceNames, Has.None.EqualTo("FlaUI.UIA3"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.Testing.Components"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.Testing.Desktop"));
        }
    }

    [Test]
    public void MainWindowStepOptions_TrayAndCloseController_UseTheirOwnStepOptionTypes() {
        Type optionsType = typeof(MainWindowStepOptions);

        using (Assert.EnterMultipleScope()) {
            Assert.That(optionsType.GetProperty(nameof(MainWindowStepOptions.Tray))!.PropertyType, Is.EqualTo(typeof(TrayStepOptions)));
            Assert.That(optionsType.GetProperty(nameof(MainWindowStepOptions.CloseController))!.PropertyType, Is.EqualTo(typeof(CloseControllerStepOptions)));
        }
    }

    private static string[] GetReferenceNames() {
        Assembly assembly = Assembly.Load(HostingAssembly);
        return [.. assembly.GetReferencedAssemblies().Select(reference => reference.Name ?? "")];
    }
}
