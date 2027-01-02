using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Tray;

[TestFixture]
public sealed class TrayToolTipTextTests {
    [TestCase(1)]
    [TestCase(127)]
    public void Truncate_WithinLimit_ReturnsSameString(int length) {
        string text = new('a', length);

        string result = TrayToolTipText.Truncate(text);

        Assert.That(result, Is.SameAs(text));
    }

    [TestCase(128)]
    [TestCase(200)]
    public void Truncate_OverLimit_CutsAt127(int length) {
        string result = TrayToolTipText.Truncate(new string('a', length));

        Assert.That(result, Is.EqualTo(new string('a', 127)));
    }

    [Test]
    public void Truncate_SurrogatePairAcrossLimit_CutsBeforePair() {
        string prefix = new('a', 126);

        string result = TrayToolTipText.Truncate(prefix + "\U0001F600" + "b");

        Assert.That(result, Is.EqualTo(prefix));
    }

    [Test]
    public void Truncate_SurrogatePairEndingAtLimit_KeepsPair() {
        string prefix = new string('a', 125) + "\U0001F600";

        string result = TrayToolTipText.Truncate(prefix + "b");

        Assert.That(result, Is.EqualTo(prefix));
    }

    [Test]
    [Apartment(ApartmentState.STA)]
    public void Truncate_MaxLengthText_AcceptedByRealNotifyIcon() {
        // 圖示不設為可見，因此系統匣不會出現任何東西。
        using NotifyIconAdapter adapter = new();
        adapter.Create("提示", null);

        Assert.DoesNotThrow(() => adapter.SetToolTip(new string('字', TrayToolTipText.MaxLength)));
    }
}
