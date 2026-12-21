using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class SingleInstanceNamesFormatTests {
    [Test]
    public void Create_NullFormats_ReturnsSameNamesAsDefaultOverload() {
        SingleInstanceNames withNulls = SingleInstanceNames.Create("App.X", "S-1-5-21-1", 3, null, null);
        SingleInstanceNames withDefault = SingleInstanceNames.Create("App.X", "S-1-5-21-1", 3);

        using (Assert.EnterMultipleScope()) {
            Assert.That(withNulls.MutexName, Is.EqualTo("Local\\CloudyWing.DesktopKit.App.X-S-1-5-21-1"));
            Assert.That(withNulls.PipeName, Is.EqualTo("CloudyWing.DesktopKit.App.X-S-1-5-21-1-3"));
            Assert.That(withNulls, Is.EqualTo(withDefault));
        }
    }

    [Test]
    public void DefaultFormats_Constants_MatchCurrentLiteralFormats() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(SingleInstanceNames.DefaultMutexFormat, Is.EqualTo("Local\\CloudyWing.DesktopKit.{AppId}-{Sid}"));
            Assert.That(
                SingleInstanceNames.DefaultPipeFormat,
                Is.EqualTo("CloudyWing.DesktopKit.{AppId}-{Sid}-{SessionId}")
            );
        }
    }

    [Test]
    public void Create_CustomMutexFormat_ReplacesAllPlaceholders() {
        SingleInstanceNames result = SingleInstanceNames.Create("App.X", "S-1", 4, "Local\\My.{AppId}.{Sid}", null);

        Assert.That(result.MutexName, Is.EqualTo("Local\\My.App.X.S-1"));
    }

    [Test]
    public void Create_CustomPipeFormat_ReplacesAllPlaceholders() {
        SingleInstanceNames result = SingleInstanceNames.Create("App.X", "S-1", 4, null, "my-pipe-{SessionId}-{AppId}");

        Assert.That(result.PipeName, Is.EqualTo("my-pipe-4-App.X"));
    }

    [Test]
    public void Create_FormatWithoutPlaceholders_UsesLiteralText() {
        SingleInstanceNames result = SingleInstanceNames.Create("App.X", "S-1", 4, "Local\\literal", "literal-pipe");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.MutexName, Is.EqualTo("Local\\literal"));
            Assert.That(result.PipeName, Is.EqualTo("literal-pipe"));
        }
    }

    [Test]
    public void Create_MutexFormatWithGlobalPrefix_IsAccepted() {
        SingleInstanceNames result = SingleInstanceNames.Create("App.X", "S-1", 4, "Global\\{AppId}", null);

        Assert.That(result.MutexName, Is.EqualTo("Global\\App.X"));
    }

    [Test]
    public void Create_PlaceholderRepeated_ReplacesEveryOccurrence() {
        SingleInstanceNames result = SingleInstanceNames.Create("App.X", "S-1", 4, null, "{AppId}-{AppId}-{SessionId}{SessionId}");

        Assert.That(result.PipeName, Is.EqualTo("App.X-App.X-44"));
    }

    [TestCase("{appid}")]
    [TestCase("{Foo}")]
    [TestCase("{AppId")]
    [TestCase("}")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("{S{AppId}id}")]
    [TestCase("{AppId}}")]
    [TestCase("{{AppId}}")]
    [TestCase("a{Sid")]
    [TestCase("pipe\u0001name")]
    public void Create_InvalidPipeFormat_ThrowsArgumentException(string format) {
        Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create("App.X", "S-1", 4, null, format));
    }

    [TestCase("{appid}")]
    [TestCase("{Foo}")]
    [TestCase("{AppId")]
    [TestCase("}")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("{S{AppId}id}")]
    [TestCase("{AppId}}")]
    [TestCase("{{AppId}}")]
    [TestCase("Local\\")]
    [TestCase("Global\\")]
    [TestCase("Local\\a\u0001b")]
    public void Create_InvalidMutexFormat_ThrowsArgumentException(string format) {
        Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create("App.X", "S-1", 4, format, null));
    }

    [Test]
    public void Create_MutexFormatWithMiddleBackslash_ThrowsArgumentException() {
        Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create("App.X", "S-1", 4, "a\\b", null));
    }

    [Test]
    public void Create_MutexFormatWithBackslashAfterPrefix_ThrowsArgumentException() {
        Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create("App.X", "S-1", 4, "Local\\a\\b", null));
    }

    [Test]
    public void Create_MutexNameLengthBoundary_Accepts259AndRejects260() {
        string accepted = "Local\\" + new string('a', 259 - "Local\\".Length);
        string rejected = "Local\\" + new string('a', 260 - "Local\\".Length);

        SingleInstanceNames result = SingleInstanceNames.Create("App.X", "S-1", 4, accepted, null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.MutexName, Has.Length.EqualTo(259));
            Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create("App.X", "S-1", 4, rejected, null));
        }
    }

    [Test]
    public void Create_PipeFormatWithBackslash_ThrowsArgumentException() {
        Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create("App.X", "S-1", 4, null, "a\\b"));
    }

    [Test]
    public void Create_PipeFormatWithSlash_ThrowsArgumentException() {
        Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create("App.X", "S-1", 4, null, "a/b"));
    }

    [TestCase("anonymous")]
    [TestCase("ANONYMOUS")]
    public void Create_PipeFormatIsReservedName_ThrowsArgumentException(string format) {
        Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create("App.X", "S-1", 4, null, format));
    }

    [Test]
    public void Create_PipeNameLengthBoundary_Accepts247AndRejects248() {
        string accepted = new('a', 247);
        string rejected = new('a', 248);

        SingleInstanceNames result = SingleInstanceNames.Create("App.X", "S-1", 4, null, accepted);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.PipeName, Has.Length.EqualTo(247));
            Assert.Throws<ArgumentException>(() => SingleInstanceNames.Create("App.X", "S-1", 4, null, rejected));
        }
    }
}
