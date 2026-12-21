using NUnit.Framework;
using Velopack;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class VelopackUninstallHookTests {
    [Test]
    public void Create_InvokeHook_CallsRemoveOnce() {
        int calls = 0;
        VelopackHook sut = VelopackUninstallHook.Create(() => {
            calls++;
            return true;
        });

        sut(SemanticVersion.Parse("1.0.0"));

        Assert.That(calls, Is.EqualTo(1));
    }

    [Test]
    public void Create_RemoveThrows_DoesNotThrow() {
        VelopackHook sut = VelopackUninstallHook.Create(() => throw new InvalidOperationException("登錄存取失敗"));

        Assert.DoesNotThrow(() => sut(SemanticVersion.Parse("1.0.0")));
    }

    [Test]
    public void Create_RemoveReturnsFalse_DoesNotThrow() {
        VelopackHook sut = VelopackUninstallHook.Create(() => false);

        Assert.DoesNotThrow(() => sut(SemanticVersion.Parse("1.0.0")));
    }
}
