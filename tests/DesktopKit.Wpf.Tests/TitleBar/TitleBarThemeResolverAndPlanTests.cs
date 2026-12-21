using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.TitleBar;

[TestFixture]
public sealed class TitleBarThemeResolverAndPlanTests {
    [TestCase(true, true)]
    [TestCase(false, false)]
    public void Resolve_SystemFollowsSystemValue(bool systemIsDark, bool expected) {
        Assert.That(TitleBarThemeResolver.Resolve(TitleBarTheme.System, systemIsDark), Is.EqualTo(expected));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Resolve_LightIgnoresSystemValue(bool systemIsDark) {
        Assert.That(TitleBarThemeResolver.Resolve(TitleBarTheme.Light, systemIsDark), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Resolve_DarkIgnoresSystemValue(bool systemIsDark) {
        Assert.That(TitleBarThemeResolver.Resolve(TitleBarTheme.Dark, systemIsDark), Is.True);
    }

    [TestCase(0, new int[0])]
    [TestCase(17762, new int[0])]
    [TestCase(17763, new[] { 20, 19 })]
    [TestCase(18362, new[] { 20, 19 })]
    [TestCase(19041, new[] { 20, 19 })]
    [TestCase(21999, new[] { 20, 19 })]
    [TestCase(22000, new[] { 20 })]
    [TestCase(26100, new[] { 20 })]
    public void GetCandidates_OsBuild_ReturnsExpectedAttributes(int osBuild, int[] expected) {
        Assert.That(TitleBarAttributePlan.GetCandidates(osBuild), Is.EqualTo(expected));
    }

    [Test]
    public void GetCandidates_BuildBelow17763_ReturnsEmptyAndApplierDoesNotCallNative() {
        int nativeCalls = 0;
        TitleBarApplier applier = new((_, _, _, _) => {
            nativeCalls++;
            return 0;
        }, 17762);

        bool result = applier.TryApply(1, true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(TitleBarAttributePlan.GetCandidates(17762), Is.Empty);
            Assert.That(applier.IsSupported, Is.False);
            Assert.That(result, Is.False);
            Assert.That(nativeCalls, Is.EqualTo(0));
        }
    }
}
