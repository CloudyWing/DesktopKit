using System.IO;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Shell;

[TestFixture]
public sealed class ExternalTargetValidatorTests {
    private static readonly string[] HttpAndHttps = ["http", "https"];
    private static readonly string[] HttpsOnly = ["https"];

    private string tempDirectory = null!;

    [SetUp]
    public void SetUp() {
        tempDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitShellTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(tempDirectory, true);
    }

    [TestCase("http://example.com")]
    [TestCase("HTTPS://Example.com/a?b=1#c")]
    [TestCase("https://example.com:8443/path/to?x=1")]
    public void ValidateUrl_HttpAndHttps_Accepted(string url) {
        UrlValidation result = ExternalTargetValidator.ValidateUrl(url, HttpAndHttps);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Uri, Is.Not.Null);
        }
    }

    [Test]
    public void ValidateUrl_HttpsOnlyScheme_AcceptsHttpsRejectsHttp() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(ExternalTargetValidator.ValidateUrl("https://example.com", HttpsOnly).IsValid, Is.True);
            Assert.That(ExternalTargetValidator.ValidateUrl("http://example.com", HttpsOnly).IsValid, Is.False);
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("ftp://example.com")]
    [TestCase("file:///C:/Windows/notepad.exe")]
    [TestCase("javascript:alert(1)")]
    [TestCase("mailto:a@b.c")]
    [TestCase("ms-settings:")]
    [TestCase("//example.com")]
    [TestCase("example.com")]
    [TestCase("https://user:pass@example.com")]
    [TestCase("https://user@example.com")]
    [TestCase("https://:pass@example.com")]
    [TestCase("https:///nohost")]
    [TestCase("https://example.com/\u0001")]
    [TestCase("https://example.com/\n")]
    public void ValidateUrl_Rejected(string url) {
        UrlValidation result = ExternalTargetValidator.ValidateUrl(url, HttpAndHttps);

        Assert.That(result.IsValid, Is.False);
    }

    [Test]
    public void ValidateFolder_ExistingFullyQualifiedDirectory_Accepted() {
        FolderValidation result = ExternalTargetValidator.ValidateFolder(tempDirectory, Directory.Exists);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(ExternalLaunchStatus.Started));
            Assert.That(result.FullPath, Is.EqualTo(Path.GetFullPath(tempDirectory)));
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase(@"relative\dir")]
    [TestCase(".")]
    [TestCase("C:\\temp\u0001")]
    [TestCase("C:\\temp\\a|b")]
    public void ValidateFolder_Rejected(string path) {
        FolderValidation result = ExternalTargetValidator.ValidateFolder(path, _ => true);

        Assert.That(result.Status, Is.EqualTo(ExternalLaunchStatus.Rejected));
    }

    [Test]
    public void ValidateFolder_MissingDirectory_NotFound() {
        string missing = Path.Combine(tempDirectory, "missing");

        FolderValidation result = ExternalTargetValidator.ValidateFolder(missing, Directory.Exists);

        Assert.That(result.Status, Is.EqualTo(ExternalLaunchStatus.NotFound));
    }

    [Test]
    public void ValidateFolder_PathIsFile_NotFound() {
        string file = Path.Combine(tempDirectory, "a.txt");
        File.WriteAllText(file, "x");

        FolderValidation result = ExternalTargetValidator.ValidateFolder(file, Directory.Exists);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(ExternalLaunchStatus.NotFound));
            Assert.That(result.FullPath, Is.Null);
        }
    }
}
