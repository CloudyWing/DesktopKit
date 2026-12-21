using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class SingleInstanceNamesTests {
    [Test]
    public void Create_ValidArguments_ContainsAppIdSidAndSession() {
        SingleInstanceNames result = SingleInstanceNames.Create("App.X", "S-1-5-21", 2);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.MutexName, Does.StartWith("Local\\"));
            Assert.That(result.MutexName, Does.Contain("App.X"));
            Assert.That(result.MutexName, Does.Contain("S-1-5-21"));
            Assert.That(result.PipeName, Does.Contain("App.X"));
            Assert.That(result.PipeName, Does.Contain("S-1-5-21"));
            Assert.That(result.PipeName, Does.EndWith("-2"));
        }
    }

    [Test]
    public void Create_DifferentSessions_PipeNamesDifferButMutexNamesMatch() {
        SingleInstanceNames first = SingleInstanceNames.Create("App.X", "S-1-5-21", 2);
        SingleInstanceNames second = SingleInstanceNames.Create("App.X", "S-1-5-21", 3);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first.PipeName, Is.Not.EqualTo(second.PipeName));
            Assert.That(first.MutexName, Is.EqualTo(second.MutexName));
        }
    }

    [Test]
    public void Create_DifferentUsers_NamesDiffer() {
        SingleInstanceNames first = SingleInstanceNames.Create("App.X", "S-1-5-21-1", 2);
        SingleInstanceNames second = SingleInstanceNames.Create("App.X", "S-1-5-21-2", 2);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first.MutexName, Is.Not.EqualTo(second.MutexName));
            Assert.That(first.PipeName, Is.Not.EqualTo(second.PipeName));
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("App X")]
    [TestCase("App\\X")]
    [TestCase("App/X")]
    [TestCase("應用程式")]
    public void Create_InvalidAppId_ThrowsArgumentException(string appId) {
        Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create(appId, "S-1-5-21", 1));
    }

    [TestCase("App.X-1_b")]
    [TestCase("a")]
    public void ValidateAppId_AllowedCharacters_DoesNotThrow(string appId) {
        Assert.DoesNotThrow(() => SingleInstanceNames.ValidateAppId(appId));
    }

    [Test]
    public void Create_BlankSid_ThrowsArgumentException() {
        Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create("App", " ", 1));
    }
}
