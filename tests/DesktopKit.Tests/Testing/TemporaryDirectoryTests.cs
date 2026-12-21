using CloudyWing.DesktopKit.Testing.Components;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Testing;

[TestFixture]
public sealed class TemporaryDirectoryTests {
    [Test]
    public void Create_Default_CreatesDirectoryUnderTempPrefix() {
        using TemporaryDirectory sut = TemporaryDirectory.Create();

        string expectedParent = Path.Combine(Path.GetTempPath(), "DesktopKit.Tests");
        using (Assert.EnterMultipleScope()) {
            Assert.That(Directory.Exists(sut.Path), Is.True);
            Assert.That(Path.GetDirectoryName(sut.Path), Is.EqualTo(expectedParent));
        }
    }

    [Test]
    public void Create_CustomPrefix_UsesPrefixAsParentDirectory() {
        using TemporaryDirectory sut = TemporaryDirectory.Create("DesktopKit.Tests.Custom");

        Assert.That(Path.GetFileName(Path.GetDirectoryName(sut.Path)), Is.EqualTo("DesktopKit.Tests.Custom"));
    }

    [Test]
    public void Dispose_Always_RemovesDirectory() {
        TemporaryDirectory sut = TemporaryDirectory.Create();
        File.WriteAllText(Path.Combine(sut.Path, "sample.txt"), "content");

        sut.Dispose();

        Assert.That(Directory.Exists(sut.Path), Is.False);
    }

    [Test]
    public void Dispose_CalledTwice_DoesNotThrow() {
        TemporaryDirectory sut = TemporaryDirectory.Create();
        sut.Dispose();

        Assert.DoesNotThrow(() => sut.Dispose());
    }

    [Test]
    public void Create_InvalidPrefix_Throws() {
        Assert.Throws<ArgumentException>(() => TemporaryDirectory.Create("bad/prefix"));
    }

    [Test]
    public void Create_BlankPrefix_Throws() {
        Assert.Throws<ArgumentException>(() => TemporaryDirectory.Create(" "));
    }

    [TestCase(".")]
    [TestCase("..")]
    public void Create_DotSegmentPrefix_Throws(string prefix) {
        Assert.Throws<ArgumentException>(() => TemporaryDirectory.Create(prefix));
    }
}
