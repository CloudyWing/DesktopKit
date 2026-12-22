using System.Text;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class AtomicFileStoreReentryTests {
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

    private string workDirectory = null!;
    private string rootDirectory = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        rootDirectory = Path.Combine(workDirectory, "root");
        Directory.CreateDirectory(rootDirectory);
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public async Task WriteAsync_ValidateReentersSameStore_ThrowsInvalidOperationExceptionInsteadOfWaitingAsync() {
        AtomicFileStore store = new(rootDirectory);
        List<Exception?> caught = [];
        AtomicWriteOptions options = new() {
            Validate = _ => {
                caught.Add(Capture(() => store.Read("a.json")));
                caught.Add(Capture(() => store.ReadAsync("a.json").GetAwaiter().GetResult()));
                caught.Add(Capture(() => store.WriteAsync("b.json", Bytes("x")).GetAwaiter().GetResult()));
                caught.Add(Capture(() => Task.Run(() => store.Read("a.json")).GetAwaiter().GetResult()));
                return true;
            }
        };

        AtomicWriteResult result = await Task.Run(() => store.WriteAsync("a.json", Bytes("hello"), options))
            .WaitAsync(TestTimeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(caught, Has.Count.EqualTo(4));
            Assert.That(caught, Has.All.TypeOf<InvalidOperationException>());
            Assert.That(File.Exists(Path.Combine(rootDirectory, "b.json")), Is.False);
            Assert.That(File.ReadAllText(Path.Combine(rootDirectory, "a.json")), Is.EqualTo("hello"));
        }
    }

    [Test]
    public async Task WriteAsync_ValidateReentryExceptionEscapes_WriteFailsAndStoreStaysUsableAsync() {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteOptions options = new() { Validate = _ => store.Read("a.json").Exists };

        InvalidOperationException? thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await Task.Run(() => store.WriteAsync("a.json", Bytes("hello"), options)).WaitAsync(TestTimeout)
        );
        AtomicWriteResult next = await store.WriteAsync("a.json", Bytes("again")).WaitAsync(TestTimeout);
        FileReadResult read = await store.ReadAsync("a.json").WaitAsync(TestTimeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(thrown, Is.Not.Null);
            Assert.That(next.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(Encoding.UTF8.GetString(read.Content), Is.EqualTo("again"));
        }
    }

    [Test]
    public async Task WriteAsync_ValidateUsesDifferentStore_IsAllowedAsync() {
        AtomicFileStore store = new(rootDirectory);
        string otherRoot = Path.Combine(workDirectory, "other");
        Directory.CreateDirectory(otherRoot);
        File.WriteAllText(Path.Combine(otherRoot, "ref.json"), "ref");
        AtomicFileStore other = new(otherRoot);
        string? otherContent = null;
        AtomicWriteOptions options = new() {
            Validate = _ => {
                otherContent = Encoding.UTF8.GetString(other.Read("ref.json").Content);
                return true;
            }
        };

        AtomicWriteResult result = await Task.Run(() => store.WriteAsync("a.json", Bytes("hello"), options))
            .WaitAsync(TestTimeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(otherContent, Is.EqualTo("ref"));
        }
    }

    [Test]
    public async Task ReadAsync_TaskStartedByValidateTouchesStoreAfterWriteCompleted_IsNotRejectedAsync() {
        AtomicFileStore store = new(rootDirectory);
        TaskCompletionSource writeCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<FileReadResult>? lateRead = null;
        AtomicWriteOptions options = new() {
            Validate = _ => {
                lateRead = Task.Run(async () => {
                    await writeCompleted.Task;
                    return await store.ReadAsync("a.json");
                });
                return true;
            }
        };

        AtomicWriteResult result = await Task.Run(() => store.WriteAsync("a.json", Bytes("hello"), options))
            .WaitAsync(TestTimeout);
        writeCompleted.SetResult();
        FileReadResult read = await lateRead!.WaitAsync(TestTimeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(read.Exists, Is.True);
        }
    }

    private static Exception? Capture(Action action) {
        try {
            action();
            return null;
        } catch (Exception exception) {
            return exception;
        }
    }

    private static byte[] Bytes(string text) {
        return Encoding.UTF8.GetBytes(text);
    }
}
