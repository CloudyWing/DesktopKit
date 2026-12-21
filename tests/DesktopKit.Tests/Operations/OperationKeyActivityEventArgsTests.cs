using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class OperationKeyActivityEventArgsTests {
    [Test]
    public void Constructor_ValidArguments_ExposesKeyAndIsActive() {
        OperationKeyActivityEventArgs sut = new("a", true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Key, Is.EqualTo("a"));
            Assert.That(sut.IsActive, Is.True);
        }
    }

    [Test]
    public void Constructor_NullKey_ThrowsArgumentNullException() {
        Assert.That(
            () => new OperationKeyActivityEventArgs(null!, true),
            Throws.TypeOf<ArgumentNullException>().With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("key")
        );
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Constructor_BlankKey_ThrowsArgumentException(string key) {
        Assert.That(
            () => new OperationKeyActivityEventArgs(key, true),
            Throws.TypeOf<ArgumentException>().With.Property(nameof(ArgumentException.ParamName)).EqualTo("key")
        );
    }
}
