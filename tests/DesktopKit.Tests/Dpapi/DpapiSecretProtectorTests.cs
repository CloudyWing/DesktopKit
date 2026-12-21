using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using CloudyWing.DesktopKit.Security;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Dpapi;

[TestFixture]
[SupportedOSPlatform("windows")]
public sealed class DpapiSecretProtectorTests {
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("CloudyWing.SchemaExporter.ConnectionString.v1");

    [Test]
    public void ProtectAndUnprotect_Bytes_RoundTripsAndOutputDiffers() {
        Assume.That(OperatingSystem.IsWindows());
        DpapiSecretProtector sut = new(Entropy);
        byte[] plaintext = Encoding.UTF8.GetBytes("secret value");

        byte[] protectedData = sut.Protect(plaintext);
        byte[] restored = sut.Unprotect(protectedData);

        using (Assert.EnterMultipleScope()) {
            Assert.That(protectedData, Is.Not.EqualTo(plaintext));
            Assert.That(restored, Is.EqualTo(plaintext));
        }
    }

    [Test]
    public void Unprotect_AnotherInstanceWithSameEntropy_Restores() {
        Assume.That(OperatingSystem.IsWindows());
        byte[] plaintext = Encoding.UTF8.GetBytes("secret value");
        byte[] protectedData = new DpapiSecretProtector(Entropy).Protect(plaintext);

        byte[] restored = new DpapiSecretProtector(Entropy).Unprotect(protectedData);

        Assert.That(restored, Is.EqualTo(plaintext));
    }

    [Test]
    public void Unprotect_EntropyMutatedAfterConstruction_StillRestores() {
        Assume.That(OperatingSystem.IsWindows());
        byte[] entropy = [.. Entropy];
        DpapiSecretProtector sut = new(entropy);
        byte[] protectedData = sut.Protect(Encoding.UTF8.GetBytes("secret value"));
        Array.Clear(entropy);

        byte[] restored = sut.Unprotect(protectedData);

        Assert.That(Encoding.UTF8.GetString(restored), Is.EqualTo("secret value"));
    }

    [Test]
    public void Unprotect_ValueProtectedByNativeProtectedDataWithPrefix_ReturnsText() {
        Assume.That(OperatingSystem.IsWindows());
        const string text = "Server=.;Database=Demo;User Id=sa;Password=p@ss連線";
        byte[] nativeProtected = ProtectedData.Protect(Encoding.UTF8.GetBytes(text), Entropy, DataProtectionScope.CurrentUser);
        string existingValue = "dpapi:" + Convert.ToBase64String(nativeProtected);
        DpapiStringProtector sut = new(new DpapiSecretProtector(Entropy));

        string result = sut.Unprotect(existingValue);

        Assert.That(result, Is.EqualTo(text));
    }

    [Test]
    public void Protect_StringOutput_CanBeUnprotectedByNativeProtectedData() {
        Assume.That(OperatingSystem.IsWindows());
        const string text = "Server=.;Database=Demo;User Id=sa;Password=p@ss連線";
        DpapiStringProtector sut = new(new DpapiSecretProtector(Entropy));

        string protectedValue = sut.Protect(text);
        byte[] nativeBytes = Convert.FromBase64String(protectedValue["dpapi:".Length..]);
        byte[] restored = ProtectedData.Unprotect(nativeBytes, Entropy, DataProtectionScope.CurrentUser);

        using (Assert.EnterMultipleScope()) {
            Assert.That(protectedValue, Does.StartWith("dpapi:"));
            Assert.That(restored, Is.EqualTo(Encoding.UTF8.GetBytes(text)));
        }
    }

    [Test]
    public void Unprotect_DifferentEntropy_ThrowsCryptographicException() {
        Assume.That(OperatingSystem.IsWindows());
        byte[] protectedData = new DpapiSecretProtector(Entropy).Protect(Encoding.UTF8.GetBytes("secret value"));
        DpapiSecretProtector other = new(Encoding.UTF8.GetBytes("another entropy"));

        Assert.Throws<CryptographicException>(() => other.Unprotect(protectedData));
    }

    [Test]
    public void Unprotect_CorruptedData_ThrowsCryptographicException() {
        Assume.That(OperatingSystem.IsWindows());
        DpapiSecretProtector sut = new(Entropy);

        Assert.Throws<CryptographicException>(() => sut.Unprotect([1, 2, 3, 4, 5, 6, 7, 8]));
    }

    [Test]
    public void ProtectAndUnprotect_NullArgument_ThrowsArgumentNullException() {
        Assume.That(OperatingSystem.IsWindows());
        DpapiSecretProtector sut = new(Entropy);

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(() => sut.Protect(null!));
            Assert.Throws<ArgumentNullException>(() => sut.Unprotect(null!));
        }
    }

    [Test]
    public void ProtectAndUnprotect_EmptyArray_ThrowsArgumentException() {
        Assume.That(OperatingSystem.IsWindows());
        DpapiSecretProtector sut = new(Entropy);

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentException>(() => sut.Protect([]));
            Assert.Throws<ArgumentException>(() => sut.Unprotect([]));
        }
    }

    [Test]
    public void Constructor_NullOrEmptyEntropy_ThrowsArgumentException() {
        Assume.That(OperatingSystem.IsWindows());

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentException>(() => new DpapiSecretProtector(null!));
            Assert.Throws<ArgumentException>(() => new DpapiSecretProtector([]));
        }
    }
}
