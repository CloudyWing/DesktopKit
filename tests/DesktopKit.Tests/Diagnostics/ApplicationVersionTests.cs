using System.Reflection;
using System.Reflection.Emit;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Diagnostics;

[TestFixture]
public sealed class ApplicationVersionTests {
    [TestCase("1.2.3+abc123def", "1.2.3")]
    [TestCase("1.2.3-beta.1+abc123", "1.2.3-beta.1")]
    [TestCase("2.0.0", "2.0.0")]
    public void FromAssembly_InformationalWithMetadata_StripsMetadata(string informational, string expected) {
        Assembly assembly = CreateAssembly(new Version(9, 9, 9, 9), informational);

        string version = ApplicationVersion.FromAssembly(assembly);

        Assert.That(version, Is.EqualTo(expected));
    }

    [Test]
    public void FromAssembly_NoInformationalVersion_UsesFirstThreeSegmentsOfAssemblyVersion() {
        Assembly assembly = CreateAssembly(new Version(3, 4, 5, 6), null);

        string version = ApplicationVersion.FromAssembly(assembly);

        Assert.That(version, Is.EqualTo("3.4.5"));
    }

    [Test]
    public void FromAssembly_BlankInformationalVersion_UsesAssemblyVersion() {
        Assembly assembly = CreateAssembly(new Version(3, 4, 5, 6), "  ");

        string version = ApplicationVersion.FromAssembly(assembly);

        Assert.That(version, Is.EqualTo("3.4.5"));
    }

    [Test]
    public void FromAssembly_TwoSegmentAssemblyVersion_UsesAllSegmentsWithoutThrowing() {
        // 動態組件會把兩段版本補成四段，改用只回報 AssemblyName 的替身組件。
        Assembly assembly = new TwoSegmentVersionAssembly();

        string version = ApplicationVersion.FromAssembly(assembly);

        Assert.That(version, Is.EqualTo("1.2"));
    }

    [TestCase("+abc123")]
    [TestCase(" +abc123")]
    public void FromAssembly_InformationalVersionOnlyMetadata_UsesAssemblyVersion(string informational) {
        Assembly assembly = CreateAssembly(new Version(3, 4, 5, 6), informational);

        string version = ApplicationVersion.FromAssembly(assembly);

        Assert.That(version, Is.EqualTo("3.4.5"));
    }

    [Test]
    public void FromAssembly_TestAssembly_ReturnsNonEmpty() {
        string version = ApplicationVersion.FromAssembly(typeof(ApplicationVersionTests).Assembly);

        Assert.That(version, Is.Not.Empty);
    }

    [Test]
    public void FromAssembly_Null_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => ApplicationVersion.FromAssembly(null!));
    }

    private static AssemblyBuilder CreateAssembly(Version version, string? informational) {
        AssemblyBuilder builder = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("DesktopKit.VersionProbe." + Guid.NewGuid().ToString("N")) { Version = version },
            AssemblyBuilderAccess.Run
        );

        if (informational is not null) {
            ConstructorInfo constructor = typeof(AssemblyInformationalVersionAttribute).GetConstructor([typeof(string)])!;
            builder.SetCustomAttribute(new CustomAttributeBuilder(constructor, [informational]));
        }

        return builder;
    }

    private sealed class TwoSegmentVersionAssembly : Assembly {
        public override AssemblyName GetName() {
            return new AssemblyName("DesktopKit.TwoSegmentProbe") { Version = new Version(1, 2) };
        }

        public override object[] GetCustomAttributes(Type attributeType, bool inherit) {
            return (object[])Array.CreateInstance(attributeType, 0);
        }
    }
}
