using System.Reflection;
using CloudyWing.DesktopKit.Security;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Dpapi;

// DpapiSecretProtectorTests 標示為 Windows 專屬，NUnit 在其他平台會略過整個類別，非 Windows 的行為因此放在獨立的類別。
[TestFixture]
public sealed class DpapiSecretProtectorNonWindowsTests {
    [Test]
    public void Constructor_OnNonWindows_ThrowsPlatformNotSupportedException() {
        Assume.That(!OperatingSystem.IsWindows());

        // 以反射建構，避免在未標示 Windows 平台的呼叫點直接使用 Windows 專屬型別而觸發 CA1416。
        TargetInvocationException? exception = Assert.Throws<TargetInvocationException>(
            () => Activator.CreateInstance(typeof(DpapiSecretProtector), new object[] { new byte[] { 1, 2, 3 } })
        );

        Assert.That(exception!.InnerException, Is.InstanceOf<PlatformNotSupportedException>());
    }
}
