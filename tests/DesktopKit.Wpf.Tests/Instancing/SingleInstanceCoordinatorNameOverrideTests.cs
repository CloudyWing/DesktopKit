using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class SingleInstanceCoordinatorNameOverrideTests {
    private string appId = "";

    [SetUp]
    public void SetUp() {
        appId = "Test." + Guid.NewGuid().ToString("N");
    }

    [Test]
    public void Create_TwoInstancesWithSameCustomFormats_SecondSignalsPrimary() {
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions("a"));

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions("a"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(primary.Outcome, Is.EqualTo(SingleInstanceOutcome.Primary));
            Assert.That(second.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
        }
    }

    [Test]
    public void Create_TwoInstancesWithDifferentCustomFormats_BothArePrimary() {
        using SingleInstanceCoordinator first = SingleInstanceCoordinator.Create(CreateOptions("a"));

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions("b"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(first.Outcome, Is.EqualTo(SingleInstanceOutcome.Primary));
            Assert.That(second.Outcome, Is.EqualTo(SingleInstanceOutcome.Primary));
        }
    }

    [Test]
    public void Create_InvalidMutexFormat_ThrowsBeforeCreatingAnyMutex() {
        SingleInstanceOptions invalid = CreateOptions("a");
        invalid.MutexNameFormat = "Local\\bad\\name";

        Assert.Throws<ArgumentException>(() => SingleInstanceCoordinator.Create(invalid));
        using SingleInstanceCoordinator next = SingleInstanceCoordinator.Create(
            new SingleInstanceOptions { AppId = appId }
        );

        Assert.That(next.Outcome, Is.EqualTo(SingleInstanceOutcome.Primary));
    }

    [Test]
    public void Create_InvalidPipeFormat_ThrowsBeforeCreatingAnyMutex() {
        SingleInstanceOptions invalid = CreateOptions("a");
        invalid.PipeNameFormat = "{Unknown}";

        Assert.Throws<ArgumentException>(() => SingleInstanceCoordinator.Create(invalid));
        using SingleInstanceCoordinator next = SingleInstanceCoordinator.Create(CreateOptions("a"));

        Assert.That(next.Outcome, Is.EqualTo(SingleInstanceOutcome.Primary));
    }

    private SingleInstanceOptions CreateOptions(string tag) {
        return new SingleInstanceOptions {
            AppId = appId,
            MutexNameFormat = "Local\\Test.Mutex." + tag + ".{AppId}.{Sid}",
            PipeNameFormat = "test-pipe-" + tag + "-{AppId}-{Sid}-{SessionId}",
            NegotiationTimeout = TimeSpan.FromSeconds(5),
            AttemptTimeout = TimeSpan.FromSeconds(2)
        };
    }
}
