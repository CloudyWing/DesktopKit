using System.Globalization;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Localization;

[TestFixture]
public sealed class TestCultureGuardTests {
    [Test]
    public void CurrentUICulture_InTest_IsFixedToTraditionalChinese() {
        Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("zh-TW"));
    }
}
