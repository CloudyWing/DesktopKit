using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class JsonSettingsVersioningTests {
    private AtomicFileStore fileStore = null!;

    [SetUp]
    public void SetUp() {
        // 建構驗證不做 I/O，根目錄不需要實際存在。
        fileStore = new AtomicFileStore(Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N")));
    }

    [Test]
    public void Defaults_UseSchemaVersionPathAndNoMissingVersion() {
        JsonSettingsVersioning versioning = new(2);

        using (Assert.EnterMultipleScope()) {
            Assert.That(versioning.CurrentVersion, Is.EqualTo(2));
            Assert.That(versioning.VersionPath, Is.EqualTo(new[] { "schemaVersion" }));
            Assert.That(versioning.MissingVersionAs, Is.Null);
        }
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_CurrentVersionLessThanOne_Throws(int currentVersion) {
        Assert.Throws<ArgumentOutOfRangeException>(() => new JsonSettingsVersioning(currentVersion));
    }

    [TestCase(1, 1)]
    [TestCase(2, 1)]
    public void AddStep_ToVersionNotGreaterThanFrom_Throws(int fromVersion, int toVersion) {
        JsonSettingsVersioning versioning = new(3);

        Assert.Throws<ArgumentOutOfRangeException>(() => versioning.AddStep(fromVersion, toVersion, _ => { }));
    }

    [Test]
    public void AddStep_DuplicateFromVersion_Throws() {
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(3).AddStep(1, 2, _ => { });

        Assert.Throws<ArgumentException>(() => versioning.AddStep(1, 3, _ => { }));
    }

    [Test]
    public void AddStep_NegativeFromVersion_Throws() {
        JsonSettingsVersioning versioning = new(3);

        Assert.Throws<ArgumentOutOfRangeException>(() => versioning.AddStep(-1, 1, _ => { }));
    }

    [Test]
    public void AddStep_NullMigrate_Throws() {
        JsonSettingsVersioning versioning = new(3);

        Assert.Throws<ArgumentNullException>(() => versioning.AddStep(1, 2, null!));
    }

    [Test]
    public void AddStep_ValidStep_ReturnsSameInstanceForChaining() {
        JsonSettingsVersioning versioning = new(3);

        JsonSettingsVersioning chained = versioning.AddStep(0, 1, _ => { }).AddStep(1, 3, _ => { });

        Assert.That(chained, Is.SameAs(versioning));
    }

    [Test]
    public void Store_EmptyVersionPath_ThrowsArgumentException() {
        JsonSettingsVersioning versioning = new(2) { VersionPath = [] };

        Assert.That(
            () => CreateStore(versioning),
            Throws.TypeOf<ArgumentException>().With.Property(nameof(ArgumentException.ParamName)).EqualTo("options")
        );
    }

    [TestCase("")]
    [TestCase(" ")]
    public void Store_BlankVersionPathSegment_ThrowsArgumentException(string segment) {
        JsonSettingsVersioning versioning = new(2) { VersionPath = ["meta", segment] };

        Assert.That(
            () => CreateStore(versioning),
            Throws.TypeOf<ArgumentException>().With.Property(nameof(ArgumentException.ParamName)).EqualTo("options")
        );
    }

    [Test]
    public void Store_StepTargetGreaterThanCurrentVersion_ThrowsArgumentException() {
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(2).AddStep(1, 3, _ => { });

        Assert.That(
            () => CreateStore(versioning),
            Throws.TypeOf<ArgumentException>().With.Property(nameof(ArgumentException.ParamName)).EqualTo("options")
        );
    }

    [TestCase(3)]
    [TestCase(-1)]
    public void Store_MissingVersionAsOutOfRange_ThrowsArgumentException(int missingVersionAs) {
        JsonSettingsVersioning versioning = new(2) { MissingVersionAs = missingVersionAs };

        Assert.That(
            () => CreateStore(versioning),
            Throws.TypeOf<ArgumentException>().With.Property(nameof(ArgumentException.ParamName)).EqualTo("options")
        );
    }

    [Test]
    public void Store_ValidVersioning_DoesNotThrow() {
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(2) {
            VersionPath = ["meta", "version"],
            MissingVersionAs = 1
        }.AddStep(1, 2, _ => { });

        Assert.DoesNotThrow(() => CreateStore(versioning));
    }

    [Test]
    public void Store_StepsAddedAfterConstruction_DoNotAffectStore() {
        JsonSettingsVersioning versioning = new(2);
        CreateStore(versioning);

        Assert.DoesNotThrow(() => versioning.AddStep(1, 3, _ => { }));
    }

    private JsonSettingsStore<VersionedSample> CreateStore(JsonSettingsVersioning versioning) {
        return new JsonSettingsStore<VersionedSample>(
            fileStore,
            "settings.json",
            () => new VersionedSample(),
            new JsonSettingsStoreOptions<VersionedSample> { Versioning = versioning }
        );
    }

    public sealed class VersionedSample {
        public string Name { get; set; } = "default";
    }
}
