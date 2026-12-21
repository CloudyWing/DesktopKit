using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class NamedMutexLockTests {
    [Test]
    public void Dispose_CalledTwice_DoesNotThrow() {
        NamedMutexLock sut = NamedMutexLock.TryCreate(@"Local\DesktopKit.Tests." + Guid.NewGuid().ToString("N"))
            ?? throw new InvalidOperationException("含 Guid 的 Mutex 名稱不應已被占用。");
        sut.Dispose();

        Assert.DoesNotThrow(sut.Dispose);
    }
}
