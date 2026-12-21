using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.TitleBar;

[TestFixture]
public sealed class SystemThemeReaderTests {
    [Test]
    public void IsDarkFromRegistryValue_Zero_ReturnsTrue() {
        Assert.That(SystemThemeReader.IsDarkFromRegistryValue(0), Is.True);
    }

    [Test]
    public void IsDarkFromRegistryValue_One_ReturnsFalse() {
        Assert.That(SystemThemeReader.IsDarkFromRegistryValue(1), Is.False);
    }

    [TestCase(null)]
    [TestCase("0")]
    [TestCase(2)]
    [TestCase(-1)]
    [TestCase(0L)]
    public void IsDarkFromRegistryValue_InvalidValues_ReturnsFalse(object? value) {
        Assert.That(SystemThemeReader.IsDarkFromRegistryValue(value), Is.False);
    }
}
