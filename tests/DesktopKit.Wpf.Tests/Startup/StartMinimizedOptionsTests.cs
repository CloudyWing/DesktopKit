using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
public sealed class StartMinimizedOptionsTests {
    [Test]
    public void StartMinimizedOnStartupTask_Default_IsFalse() {
        Assert.That(new StartMinimizedOptions().StartMinimizedOnStartupTask, Is.False);
    }
}
