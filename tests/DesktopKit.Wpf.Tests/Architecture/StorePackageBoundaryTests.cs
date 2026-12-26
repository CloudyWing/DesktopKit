using System.Reflection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Architecture;

[TestFixture]
public sealed class StorePackageBoundaryTests {
    private const string StoreAssembly = "CloudyWing.DesktopKit.Store";

    [TestCase("PresentationFramework")]
    [TestCase("PresentationCore")]
    [TestCase("WindowsBase")]
    [TestCase("System.Windows.Forms")]
    [TestCase("Microsoft.Web.WebView2.Core")]
    [TestCase("MudBlazor")]
    [TestCase("CloudyWing.DesktopKit.Wpf")]
    public void StoreAssembly_References_DoNotContainUiDependencies(string forbidden) {
        string[] referenceNames = Assembly.Load(StoreAssembly)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .ToArray();

        Assert.That(referenceNames, Has.None.EqualTo(forbidden));
    }
}
