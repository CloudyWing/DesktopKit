using CloudyWing.DesktopKit.Updates;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

[TestFixture]
public sealed class UpdateSourceResolverTests {
    private const string RepositoryUrl = "https://github.com/example/app";
    private const string InvalidSourceReason = "更新來源必須是 HTTPS 網址，且不可包含帳號密碼。";

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Resolve_BlankCustomFeed_UsesGitHub(string? customFeedUrl) {
        UpdateSourceResolution result = UpdateSourceResolver.Resolve(RepositoryUrl, customFeedUrl);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Selection!.Kind, Is.EqualTo(UpdateSourceKind.GitHub));
            Assert.That(result.Selection.Location.AbsoluteUri, Is.EqualTo("https://github.com/example/app"));
            Assert.That(result.FailureReason, Is.Null);
        }
    }

    [Test]
    public void Resolve_ValidHttpsCustomFeed_UsesCustomFeed() {
        UpdateSourceResolution result = UpdateSourceResolver.Resolve(RepositoryUrl, "https://updates.example.com/app");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Selection!.Kind, Is.EqualTo(UpdateSourceKind.CustomFeed));
            Assert.That(result.Selection.Location.AbsoluteUri, Is.EqualTo("https://updates.example.com/app"));
        }
    }

    [TestCase("http://updates.example.com/app")]
    [TestCase("ftp://updates.example.com/app")]
    [TestCase("/relative/path")]
    [TestCase("updates.example.com/app")]
    [TestCase("https://user:pass@updates.example.com/app")]
    [TestCase("https://user@updates.example.com/app")]
    [TestCase("https://")]
    public void Resolve_InvalidCustomFeed_FailsWithoutFallingBackToGitHub(string customFeedUrl) {
        UpdateSourceResolution result = UpdateSourceResolver.Resolve(RepositoryUrl, customFeedUrl);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Selection, Is.Null);
            Assert.That(result.FailureReason, Is.EqualTo(InvalidSourceReason));
        }
    }

    [TestCase("http://github.com/example/app")]
    [TestCase("https://user:pass@github.com/example/app")]
    [TestCase("github.com/example/app")]
    [TestCase("")]
    public void Resolve_InvalidGitHubUrl_Fails(string repositoryUrl) {
        UpdateSourceResolution result = UpdateSourceResolver.Resolve(repositoryUrl, null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.FailureReason, Is.EqualTo(InvalidSourceReason));
        }
    }
}
