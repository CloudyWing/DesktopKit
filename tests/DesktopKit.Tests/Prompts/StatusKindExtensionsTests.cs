using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using MudBlazor;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Prompts;

[TestFixture]
public sealed class StatusKindExtensionsTests {
    [TestCase(StatusKind.Info, Severity.Info)]
    [TestCase(StatusKind.Success, Severity.Success)]
    [TestCase(StatusKind.Warning, Severity.Warning)]
    [TestCase(StatusKind.Error, Severity.Error)]
    public void ToSeverity_DefinedKind_ReturnsMatchingSeverity(StatusKind kind, Severity expected) {
        Severity result = kind.ToSeverity();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void ToSeverity_UndefinedKind_ReturnsInfo() {
        Severity result = ((StatusKind)99).ToSeverity();

        Assert.That(result, Is.EqualTo(Severity.Info));
    }
}
