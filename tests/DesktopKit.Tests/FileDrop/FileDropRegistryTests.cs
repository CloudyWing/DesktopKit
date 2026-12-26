using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.FileDrop;

[TestFixture]
public sealed class FileDropRegistryTests {
    private ServiceProvider provider = null!;
    private IFileDropRegistry sut = null!;
    private int changes;

    [SetUp]
    public void SetUp() {
        provider = new ServiceCollection().AddDesktopKitFileDrop().BuildServiceProvider();
        sut = provider.GetRequiredService<IFileDropRegistry>();
        changes = 0;
        sut.TargetsChanged += (_, _) => changes++;
    }

    [TearDown]
    public void TearDown() {
        provider.Dispose();
    }

    [Test]
    public void Attach_ThenDisposeTwice_RemovesTargetAndRaisesOncePerChange() {
        IFileDropTarget target = Substitute.For<IFileDropTarget>();

        IDisposable registration = sut.Attach(target);
        IReadOnlyList<IFileDropTarget> attached = sut.Targets;
        registration.Dispose();
        registration.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(attached, Is.EqualTo(new[] { target }));
            Assert.That(sut.Targets, Is.Empty);
            Assert.That(changes, Is.EqualTo(2));
        }
    }

    [Test]
    public void DetachAll_OldRegistrationDisposedAfterwards_DoesNotRemoveNewRegistration() {
        IFileDropTarget target = Substitute.For<IFileDropTarget>();
        IDisposable old = sut.Attach(target);

        sut.DetachAll();
        sut.Attach(target);
        old.Dispose();

        Assert.That(sut.Targets, Is.EqualTo(new[] { target }));
    }

    [Test]
    public void DetachAll_NoTargets_DoesNotRaise() {
        sut.DetachAll();

        Assert.That(changes, Is.EqualTo(0));
    }

    [Test]
    public void Attach_Null_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => sut.Attach(null!));
    }
}
