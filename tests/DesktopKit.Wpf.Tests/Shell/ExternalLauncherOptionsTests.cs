using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Shell;

[TestFixture]
public sealed class ExternalLauncherOptionsTests {
    [Test]
    public async Task Constructor_Default_AllowsHttpAndHttpsAsync() {
        FakeStarter starter = new();
        ShellExternalLauncher sut = new(starter, _ => true);

        ExternalLaunchStatus http = await sut.OpenUrlAsync("http://example.com");
        ExternalLaunchStatus https = await sut.OpenUrlAsync("https://example.com");

        using (Assert.EnterMultipleScope()) {
            Assert.That(http, Is.EqualTo(ExternalLaunchStatus.Started));
            Assert.That(https, Is.EqualTo(ExternalLaunchStatus.Started));
        }
    }

    [Test]
    public async Task Constructor_HttpsOnly_IsAcceptedAsync() {
        FakeStarter starter = new();
        ShellExternalLauncher sut = new(starter, _ => true, new ExternalLauncherOptions { AllowedUrlSchemes = ["https"] });

        ExternalLaunchStatus http = await sut.OpenUrlAsync("http://example.com");
        ExternalLaunchStatus https = await sut.OpenUrlAsync("https://example.com");

        using (Assert.EnterMultipleScope()) {
            Assert.That(http, Is.EqualTo(ExternalLaunchStatus.Rejected));
            Assert.That(https, Is.EqualTo(ExternalLaunchStatus.Started));
        }
    }

    [Test]
    public async Task Constructor_MixedCaseAndDuplicates_AreNormalizedAsync() {
        FakeStarter starter = new();
        ShellExternalLauncher sut = new(starter, _ => true, new ExternalLauncherOptions { AllowedUrlSchemes = ["HTTPS", "Https", "https"] });

        ExternalLaunchStatus https = await sut.OpenUrlAsync("https://example.com");
        ExternalLaunchStatus http = await sut.OpenUrlAsync("http://example.com");

        using (Assert.EnterMultipleScope()) {
            Assert.That(https, Is.EqualTo(ExternalLaunchStatus.Started));
            Assert.That(http, Is.EqualTo(ExternalLaunchStatus.Rejected));
        }
    }

    [Test]
    public void Constructor_PublicOverload_AcceptsDefaultOptions() {
        Assert.That(() => new ShellExternalLauncher(), Throws.Nothing);
    }

    [TestCaseSource(nameof(InvalidSchemes))]
    public void Constructor_InvalidSchemes_ThrowsArgumentException(string[] schemes) {
        ExternalLauncherOptions options = new() { AllowedUrlSchemes = schemes };

        Assert.Throws<ArgumentException>(() => new ShellExternalLauncher(options));
    }

    [Test]
    public void AllowedFileExtensions_Default_IsEmpty() {
        Assert.That(new ExternalLauncherOptions().AllowedFileExtensions, Is.Empty);
    }

    [TestCase("txt")]
    [TestCase(".")]
    [TestCase("")]
    [TestCase("*.txt")]
    [TestCase(".t xt")]
    [TestCase(".a;b")]
    [TestCase(".a\\b")]
    [TestCase(".exe")]
    [TestCase(".EXE")]
    [TestCase(".bat")]
    [TestCase(".ps1")]
    [TestCase(".lnk")]
    [TestCase(".msix")]
    [TestCase(".chm")]
    [TestCase(".msixbundle")]
    [TestCase(".appxbundle")]
    [TestCase(".appref-ms")]
    [TestCase(".settingcontent-ms")]
    public void Constructor_UnsafeOrMalformedFileExtension_ThrowsArgumentException(string extension) {
        ExternalLauncherOptions options = new() { AllowedFileExtensions = [".txt", extension] };

        Assert.Throws<ArgumentException>(() => new ShellExternalLauncher(options));
    }

    [Test]
    public async Task Constructor_FileExtensions_AreCopiedAsync() {
        List<string> extensions = [".txt"];
        FakeStarter starter = new();
        ShellExternalLauncher sut = new(
            starter,
            _ => false,
            new ExternalLauncherOptions { AllowedFileExtensions = extensions },
            fileExists: _ => true
        );

        extensions.Add(".zip");
        ExternalLaunchStatus result = await sut.OpenFileAsync(@"C:\a.zip");

        Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Rejected));
    }

    private static IEnumerable<TestCaseData> InvalidSchemes() {
        yield return new TestCaseData((object)Array.Empty<string>()).SetArgDisplayNames("Empty");
        yield return new TestCaseData((object)new[] { "ftp" }).SetArgDisplayNames("Ftp");
        yield return new TestCaseData((object)new[] { "https", "mailto" }).SetArgDisplayNames("HttpsAndMailto");
        yield return new TestCaseData((object)new[] { "" }).SetArgDisplayNames("EmptyString");
        yield return new TestCaseData((object)new[] { "http s" }).SetArgDisplayNames("WithSpace");
    }

    private sealed class FakeStarter : IShellProcessStarter {
        public void Start(string target) {
        }
    }
}
