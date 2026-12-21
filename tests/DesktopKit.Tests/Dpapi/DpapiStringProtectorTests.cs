using System.Security.Cryptography;
using System.Text;
using CloudyWing.DesktopKit.Security;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Dpapi;

[TestFixture]
public sealed class DpapiStringProtectorTests {
    private DpapiStringProtector sut = null!;

    [SetUp]
    public void SetUp() {
        sut = new DpapiStringProtector(new XorSecretProtector());
    }

    [Test]
    public void Protect_AsciiText_ReturnsPrefixPlusBase64OfInnerOutput() {
        string result = sut.Protect("abc");

        // 替身把每個位元組與 0x5A 做 XOR，"abc" 的 UTF-8 為 61 62 63，結果為 3B 38 39，Base64 為 Ozg5。
        Assert.That(result, Is.EqualTo("dpapi:Ozg5"));
    }

    [TestCase("abc")]
    [TestCase("Server=.;Database=Demo;Password=p@ss")]
    [TestCase("連線字串 含中文與符號 ✓")]
    public void Unprotect_ProtectedValue_RoundTrips(string plaintext) {
        string protectedValue = sut.Protect(plaintext);

        string result = sut.Unprotect(protectedValue);

        Assert.That(result, Is.EqualTo(plaintext));
    }

    [Test]
    public void Unprotect_ValueWithSurroundingWhitespace_TrimsBeforeParsing() {
        string result = sut.Unprotect("  \r\ndpapi:Ozg5\t ");

        Assert.That(result, Is.EqualTo("abc"));
    }

    [TestCase("dpapi:xxx", true)]
    [TestCase("  dpapi:xxx  ", true)]
    [TestCase("dpapi:", true)]
    [TestCase("DPAPI:xxx", false)]
    [TestCase("plain", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void IsProtected_Value_ReturnsExpected(string? value, bool expected) {
        Assert.That(sut.IsProtected(value), Is.EqualTo(expected));
    }

    [TestCase("plain")]
    [TestCase("")]
    [TestCase("DPAPI:Ozg5")]
    [TestCase("dpapi:!!!")]
    [TestCase("dpapi:")]
    [TestCase("dpapi:   ")]
    public void Unprotect_InvalidFormat_ThrowsCryptographicException(string value) {
        Assert.Throws<CryptographicException>(() => sut.Unprotect(value));
    }

    [Test]
    public void Unprotect_InvalidBase64_ThrowsCryptographicExceptionWithFormatExceptionInside() {
        CryptographicException? exception = Assert.Throws<CryptographicException>(() => sut.Unprotect("dpapi:!!!"));

        Assert.That(exception!.InnerException, Is.InstanceOf<FormatException>());
    }

    [Test]
    public void Unprotect_InnerThrowsCryptographicException_PropagatesIt() {
        DpapiStringProtector failing = new(new FailingSecretProtector());

        Assert.Throws<CryptographicException>(() => failing.Unprotect("dpapi:Ozg5"));
    }

    [Test]
    public void ProtectAndUnprotect_NullArgument_ThrowsArgumentNullException() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(() => sut.Protect(null!));
            Assert.Throws<ArgumentNullException>(() => sut.Unprotect(null!));
        }
    }

    [Test]
    public void Protect_EmptyString_ThrowsArgumentException() {
        Assert.Throws<ArgumentException>(() => sut.Protect(""));
    }

    [Test]
    public void Constructor_NullInner_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => new DpapiStringProtector(null!));
    }

    private sealed class XorSecretProtector : ISecretProtector {
        public byte[] Protect(byte[] plaintext) {
            return Xor(plaintext);
        }

        public byte[] Unprotect(byte[] protectedData) {
            return Xor(protectedData);
        }

        private static byte[] Xor(byte[] data) {
            return data.Select(value => (byte)(value ^ 0x5A)).ToArray();
        }
    }

    private sealed class FailingSecretProtector : ISecretProtector {
        public byte[] Protect(byte[] plaintext) {
            throw new CryptographicException("cannot protect");
        }

        public byte[] Unprotect(byte[] protectedData) {
            throw new CryptographicException("cannot unprotect");
        }
    }
}
