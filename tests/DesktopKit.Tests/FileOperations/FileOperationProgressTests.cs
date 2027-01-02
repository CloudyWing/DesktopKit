using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.FileOperations;

[TestFixture]
public sealed class FileOperationProgressTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    private string workDirectory = null!;
    private string demoDirectory = null!;
    private AtomicFileStore store = null!;
    private FakeRecycleBin recycleBin = null!;
    private ListLogger<FileOperationService> logger = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        demoDirectory = Path.Combine(workDirectory, "demo");
        string dataDirectory = Path.Combine(workDirectory, "data");
        Directory.CreateDirectory(dataDirectory);
        Directory.CreateDirectory(demoDirectory);
        store = new AtomicFileStore(dataDirectory);
        recycleBin = new FakeRecycleBin(Path.Combine(workDirectory, "bin"));
        logger = new ListLogger<FileOperationService>();
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, true);
    }

    [Test]
    public async Task ExecuteAsync_SecondEntryFails_ReportsEachResultAsync() {
        FileOperationService service = CreateService();
        RecordingProgress progress = new();

        await service.ExecuteAsync(ThreeEntriesWithSecondFailing(progress));

        using (Assert.EnterMultipleScope()) {
            Assert.That(
                progress.Reports.Select(report => (report.ProcessedCount, report.SucceededCount, report.FailedCount)),
                Is.EqualTo(new[] { (0, 0, 0), (1, 1, 0), (2, 1, 1), (3, 2, 1) })
            );
            Assert.That(progress.Reports.Select(report => report.TotalCount), Is.All.EqualTo(3));
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ExecuteAsync_ReceiverThrows_RunsAllEntriesAndLogsOnceAsync(bool isCancellationException) {
        FileOperationService service = CreateService();
        RecordingProgress progress = new(_ => throw (isCancellationException
            ? new OperationCanceledException()
            : new InvalidOperationException("receiver")
        ));

        FileOperationGroup group = await service.ExecuteAsync(ThreeEntriesWithSecondFailing(progress));

        using (Assert.EnterMultipleScope()) {
            Assert.That(progress.Reports, Has.Count.EqualTo(4));
            Assert.That(group.SucceededCount, Is.EqualTo(2));
            Assert.That(group.FailedCount, Is.EqualTo(1));
            Assert.That(Directory.Exists(Demo("third")), Is.True);
            Assert.That(service.GetHistory(), Has.Count.EqualTo(1));
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4937), Is.EqualTo(1));
            Assert.That(logger.Entries.Single(entry => entry.EventId.Id == 4937).Level, Is.EqualTo(LogLevel.Warning));
        }
    }

    [Test]
    public async Task ExecuteAsync_CanceledAfterFirstEntry_StopsReportingAtOneAsync() {
        FileOperationService service = CreateService();
        using CancellationTokenSource cancellation = new();
        RecordingProgress progress = new(report => {
            if (report.ProcessedCount == 1) {
                cancellation.Cancel();
            }
        });

        await Assert.CatchAsync<OperationCanceledException>(
            () => service.ExecuteAsync(ThreeEntriesWithSecondFailing(progress), cancellation.Token)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(progress.Reports.Select(report => report.ProcessedCount), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(service.GetHistory(), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task ExecuteAsync_TokenAlreadyCanceled_ReportsNothingAsync() {
        FileOperationService service = CreateService();
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();
        RecordingProgress progress = new();

        await Assert.CatchAsync<OperationCanceledException>(
            () => service.ExecuteAsync(ThreeEntriesWithSecondFailing(progress), cancellation.Token)
        );

        Assert.That(progress.Reports, Is.Empty);
    }

    [Test]
    public async Task ExecuteAsync_CanceledWhileWaitingForGate_ReportsNothingAsync() {
        FileOperationService service = CreateService();
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenSource cancellation = new();
        RecordingProgress waiting = new();
        Task<FileOperationGroup> first = service.ExecuteAsync(Request(BlockingProgress(entered, release), "first"));
        try {
            await entered.Task.WaitAsync(WaitLimit);
            Task<FileOperationGroup> second = service.ExecuteAsync(Request(waiting, "second"), cancellation.Token);

            await cancellation.CancelAsync();

            await Assert.CatchAsync<OperationCanceledException>(() => second.WaitAsync(WaitLimit));
            Assert.That(waiting.Reports, Is.Empty);
        } finally {
            release.Set();
        }

        await first.WaitAsync(WaitLimit);
    }

    [Test]
    public async Task ExecuteAsync_IdleGateOnContextThread_RunsEntriesAndReportsElsewhereAsync() {
        FileOperationService service = CreateService();
        using ManualResetEventSlim release = new();
        string source = Demo("a.txt");
        await File.WriteAllTextAsync(source, "a");
        int entryThreadId = 0;
        List<int> reportThreadIds = [];
        recycleBin.AfterRecycle = () => {
            entryThreadId = Environment.CurrentManagedThreadId;
            release.Wait(WaitLimit);
        };
        RecordingProgress progress = new(_ => reportThreadIds.Add(Environment.CurrentManagedThreadId));
        TaskCompletionSource<(Task<FileOperationGroup> Execution, bool IsCompleted, int ThreadId)> returned
            = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread caller = new(() => {
            SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
            Task<FileOperationGroup> execution = service.ExecuteAsync(new FileOperationRequest {
                DisplayName = "刪除",
                Operations = [FileOperation.Delete(source)],
                Progress = progress
            });
            returned.SetResult((execution, execution.IsCompleted, Environment.CurrentManagedThreadId));
        }) {
            IsBackground = true
        };

        (Task<FileOperationGroup> Execution, bool IsCompleted, int ThreadId) call;
        try {
            caller.Start();
            call = await returned.Task.WaitAsync(WaitLimit);
        } finally {
            release.Set();
        }

        await call.Execution.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(call.IsCompleted, Is.False);
            Assert.That(entryThreadId, Is.Not.Zero.And.Not.EqualTo(call.ThreadId));
            Assert.That(reportThreadIds, Has.Count.EqualTo(2));
            Assert.That(reportThreadIds, Has.None.EqualTo(call.ThreadId));
        }
    }

    [Test]
    public async Task ExecuteAsync_ListClearedAfterReturn_RunsAllEntriesAsync() {
        FileOperationService service = CreateService();
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<FileOperation> operations = [
            FileOperation.CreateFolder(Demo("x")),
            FileOperation.CreateFolder(Demo("y"))
        ];
        Task<FileOperationGroup> first = service.ExecuteAsync(Request(BlockingProgress(entered, release), "first"));
        Task<FileOperationGroup> second;
        try {
            await entered.Task.WaitAsync(WaitLimit);

            // 第二次呼叫還在等待執行權時清空清單。
            second = service.ExecuteAsync(new FileOperationRequest { DisplayName = "清單", Operations = operations });
            operations.Clear();
        } finally {
            release.Set();
        }

        await first.WaitAsync(WaitLimit);
        FileOperationGroup group = await second.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries, Has.Count.EqualTo(2));
            Assert.That(group.SucceededCount, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task ExecuteAsync_InvalidRequest_ThrowsWithoutReportAsync() {
        FileOperationService service = CreateService();
        RecordingProgress progress = new();
        FileOperation[] operations = [FileOperation.CreateFolder(Demo("x"))];

        using (Assert.EnterMultipleScope()) {
            await Assert.ThrowsAsync<ArgumentNullException>(() => service.ExecuteAsync(null!));
            await Assert.ThrowsAsync<ArgumentException>(() => service.ExecuteAsync(
                new FileOperationRequest { DisplayName = " ", Operations = operations, Progress = progress }
            ));
            await Assert.ThrowsAsync<ArgumentNullException>(() => service.ExecuteAsync(
                new FileOperationRequest { DisplayName = null!, Operations = operations, Progress = progress }
            ));
            await Assert.ThrowsAsync<ArgumentException>(() => service.ExecuteAsync(
                new FileOperationRequest { DisplayName = "空", Operations = [], Progress = progress }
            ));
            await Assert.ThrowsAsync<ArgumentException>(() => service.ExecuteAsync(
                new FileOperationRequest { DisplayName = "空", Operations = null!, Progress = progress }
            ));
            Assert.That(progress.Reports, Is.Empty);
        }
    }

    private static RecordingProgress BlockingProgress(TaskCompletionSource entered, ManualResetEventSlim release) {
        return new RecordingProgress(_ => {
            entered.TrySetResult();
            release.Wait(WaitLimit);
        });
    }

    private FileOperationService CreateService() {
        return new FileOperationService(store, new FileOperationHistoryOptions(), recycleBin, logger: logger);
    }

    private string Demo(string name) {
        return Path.Combine(demoDirectory, name);
    }

    private FileOperationRequest Request(IProgress<FileOperationProgress> progress, string folder) {
        return new FileOperationRequest {
            DisplayName = folder,
            Operations = [FileOperation.CreateFolder(Demo(folder))],
            Progress = progress
        };
    }

    private FileOperationRequest ThreeEntriesWithSecondFailing(IProgress<FileOperationProgress> progress) {
        return new FileOperationRequest {
            DisplayName = "三項",
            Operations = [
                FileOperation.CreateFolder(Demo("first")),
                FileOperation.Move(Demo("missing.txt"), Demo("moved.txt")),
                FileOperation.CreateFolder(Demo("third"))
            ],
            Progress = progress
        };
    }

    private sealed class RecordingProgress : IProgress<FileOperationProgress> {
        private readonly Action<FileOperationProgress>? onReport;
        private readonly List<FileOperationProgress> reports = [];

        public RecordingProgress(Action<FileOperationProgress>? onReport = null) {
            this.onReport = onReport;
        }

        public IReadOnlyList<FileOperationProgress> Reports {
            get {
                lock (reports) {
                    return [.. reports];
                }
            }
        }

        public void Report(FileOperationProgress value) {
            lock (reports) {
                reports.Add(value);
            }

            onReport?.Invoke(value);
        }
    }
}
