using System.Text;
using System.Text.Json;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class FileReadResultTests {
    private string workDirectory = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public async Task Parse_ValidJson_ReturnsLoadedWithValueAsync() {
        AtomicFileStore store = new(workDirectory);
        await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{\"Name\":\"abc\"}"));
        FileReadResult read = await store.ReadAsync("a.json");

        ConfigReadResult<Dto> result = read.Parse(content => JsonSerializer.Deserialize<Dto>(content)!);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(ConfigReadStatus.Loaded));
            Assert.That(result.Value!.Name, Is.EqualTo("abc"));
            Assert.That(result.Sha256, Is.EqualTo(read.Sha256));
            Assert.That(result.Error, Is.Null);
        }
    }

    [Test]
    public void Parse_FileDoesNotExist_ReturnsNotFoundAndDoesNotCallDeserialize() {
        AtomicFileStore store = new(workDirectory);
        FileReadResult read = store.Read("missing.json");
        int calls = 0;

        ConfigReadResult<Dto> result = read.Parse(content => {
            calls++;
            return new Dto();
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(ConfigReadStatus.NotFound));
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Sha256, Is.Null);
            Assert.That(result.Error, Is.Null);
            Assert.That(calls, Is.Zero);
        }
    }

    [TestCase("{ not json")]
    [TestCase("")]
    public void Parse_InvalidContent_ReturnsCorruptAndLeavesDirectoryUntouched(string text) {
        byte[] original = Encoding.UTF8.GetBytes(text);
        File.WriteAllBytes(Path.Combine(workDirectory, "a.json"), original);
        AtomicFileStore store = new(workDirectory);
        FileReadResult read = store.Read("a.json");

        ConfigReadResult<Dto> result = read.Parse(content => JsonSerializer.Deserialize<Dto>(content)!);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(ConfigReadStatus.Corrupt));
            Assert.That(result.Error, Is.Not.Null);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(original)));
            Assert.That(
                Directory.GetFileSystemEntries(workDirectory).Select(Path.GetFileName),
                Is.EqualTo(new[] { "a.json" })
            );
            Assert.That(File.ReadAllBytes(Path.Combine(workDirectory, "a.json")), Is.EqualTo(original));
        }
    }

    [Test]
    public void Parse_DeserializeThrowsOperationCanceled_Propagates() {
        FileReadResult read = new() { Exists = true, Content = [1], Sha256 = "00" };

        Assert.Throws<OperationCanceledException>(
            () => read.Parse<Dto>(_ => throw new OperationCanceledException())
        );
    }

    [Test]
    public void Parse_NullDeserialize_ThrowsArgumentNullException() {
        FileReadResult read = new() { Exists = true, Content = [1], Sha256 = "00" };

        Assert.Throws<ArgumentNullException>(() => read.Parse<Dto>(null!));
    }

    private sealed class Dto {
        public string? Name { get; set; }
    }
}
