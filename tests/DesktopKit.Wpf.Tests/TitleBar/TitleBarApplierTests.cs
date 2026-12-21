using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.TitleBar;

[TestFixture]
public sealed class TitleBarApplierTests {
    private const int Windows10Build = 19041;
    private const int Windows11Build = 26100;

    [TestCase(true, 1)]
    [TestCase(false, 0)]
    public void TryApply_FirstAttributeSucceeds_ReturnsTrueAndPassesValueAndSizeFour(bool isDark, int expectedValue) {
        List<(nint Handle, int Attribute, int Value, int Size)> calls = [];
        TitleBarApplier sut = new((handle, attribute, value, size) => {
            calls.Add((handle, attribute, value, size));
            return 0;
        }, Windows11Build);

        bool result = sut.TryApply(42, isDark);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(calls, Is.EqualTo(new[] { ((nint)42, 20, expectedValue, 4) }));
        }
    }

    [Test]
    public void TryApply_FirstFailsSecondSucceeds_ReturnsTrueAfterTryingBoth() {
        List<int> attributes = [];
        TitleBarApplier sut = new((_, attribute, _, _) => {
            attributes.Add(attribute);
            return attribute == 20 ? unchecked((int)0x80070057) : 0;
        }, Windows10Build);

        bool result = sut.TryApply(42, true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(attributes, Is.EqualTo(new[] { 20, 19 }));
        }
    }

    [Test]
    public void TryApply_AllAttributesFail_ReturnsFalseWithoutThrowing() {
        int calls = 0;
        TitleBarApplier sut = new((_, _, _, _) => {
            calls++;
            return 1;
        }, Windows10Build);

        bool result = false;

        using (Assert.EnterMultipleScope()) {
            Assert.DoesNotThrow(() => result = sut.TryApply(42, true));
            Assert.That(result, Is.False);
            Assert.That(calls, Is.EqualTo(2));
        }
    }

    [TestCase(typeof(DllNotFoundException))]
    [TestCase(typeof(EntryPointNotFoundException))]
    public void TryApply_NativeThrows_ReturnsFalse(Type exceptionType) {
        TitleBarApplier sut = new((_, _, _, _) => throw (Exception)Activator.CreateInstance(exceptionType)!, Windows10Build);

        bool result = true;

        using (Assert.EnterMultipleScope()) {
            Assert.DoesNotThrow(() => result = sut.TryApply(42, true));
            Assert.That(result, Is.False);
        }
    }

    [Test]
    public void TryApply_ZeroHandle_ReturnsFalseWithoutCallingNative() {
        int calls = 0;
        TitleBarApplier sut = new((_, _, _, _) => {
            calls++;
            return 0;
        }, Windows11Build);

        bool result = sut.TryApply(0, true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(calls, Is.EqualTo(0));
        }
    }
}
