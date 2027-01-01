using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.FileOperations;

[TestFixture]
public sealed class FileOperationHistoryReaderTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan BatchDependentLimit = TimeSpan.FromSeconds(20);

    private string workDirectory = null!;
    private string dataDirectory = null!;
    private string demoDirectory = null!;
    private AtomicFileStore store = null!;
    private ListLogger<FileOperationService> logger = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        dataDirectory = Path.Combine(workDirectory, "data");
        demoDirectory = Path.Combine(workDirectory, "demo");
        Directory.CreateDirectory(dataDirectory);
        Directory.CreateDirectory(demoDirectory);
        store = new AtomicFileStore(dataDirectory);
        logger = new ListLogger<FileOperationService>();
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, true);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task GetHistoryAsync_OneOfTwoFirstReadsCanceled_OtherReceivesHistoryAsync(bool isLoadingCallerCanceled) {
        await SeedHistoryAsync();
        using ManualResetEventSlim release = new();
        LoadTimeProvider time = new(release);
        FileOperationService service = CreateService(time);
        using CancellationTokenSource loading = new();
        using CancellationTokenSource queued = new();
        Task<IReadOnlyList<FileOperationGroup>> first;
        Task<IReadOnlyList<FileOperationGroup>> second;
        try {
            first = service.GetHistoryAsync(loading.Token);
            await time.Entered.WaitAsync(WaitLimit);
            second = service.GetHistoryAsync(queued.Token);
            Assert.That(first.IsCompleted || second.IsCompleted, Is.False);

            await (isLoadingCallerCanceled ? loading : queued).CancelAsync();

            await Assert.CatchAsync<OperationCanceledException>(
                () => (isLoadingCallerCanceled ? first : second).WaitAsync(WaitLimit)
            );
        } finally {
            release.Set();
        }

        IReadOnlyList<FileOperationGroup> history = await (isLoadingCallerCanceled ? second : first).WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(history.Select(group => group.DisplayName), Is.EqualTo(new[] { "second", "first" }));
            Assert.That(time.LoadCount, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task GetHistoryAsync_ConcurrentWithGetHistory_LoadsOnceAsync() {
        await SeedHistoryAsync();
        using ManualResetEventSlim release = new();
        LoadTimeProvider time = new(release);
        FileOperationService service = CreateService(time);
        Task<IReadOnlyList<FileOperationGroup>> asynchronous;
        Task<IReadOnlyList<FileOperationGroup>> synchronous;
        try {
            asynchronous = service.GetHistoryAsync();
            await time.Entered.WaitAsync(WaitLimit);
            synchronous = StartBlockedRead(service);
        } finally {
            release.Set();
        }

        IReadOnlyList<FileOperationGroup> first = await asynchronous.WaitAsync(WaitLimit);
        IReadOnlyList<FileOperationGroup> second = await synchronous.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first.Select(group => group.Id), Is.EqualTo(second.Select(group => group.Id)));
            Assert.That(first, Has.Count.EqualTo(2));
            Assert.That(time.LoadCount, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task GetHistory_BatchStartedBeforeLoad_BothEntryPointsReturnBeforeBatchEndsAsync() {
        await SeedHistoryAsync();
        using ManualResetEventSlim releaseLoad = new();
        using ManualResetEventSlim releaseItem = new();
        FakeRecycleBin recycleBin = new(Path.Combine(workDirectory, "bin")) {
            AfterRecycle = () => releaseItem.Wait(WaitLimit)
        };
        LoadTimeProvider time = new(releaseLoad);
        FileOperationService service = CreateService(time, recycleBin);
        FileOperationRequest request = CreateDeleteRequest();
        Task<FileOperationGroup> batch;
        try {
            batch = service.ExecuteAsync(request);
            await time.Entered.WaitAsync(WaitLimit);
            Task<IReadOnlyList<FileOperationGroup>> synchronous = StartBlockedRead(service);
            Task<IReadOnlyList<FileOperationGroup>> asynchronous = service.GetHistoryAsync();
            releaseLoad.Set();

            // 上限短於項目的阻塞上限，讀取若等到批次結束會在這裡逾時。
            IReadOnlyList<FileOperationGroup>[] results = await Task
                .WhenAll(synchronous, asynchronous)
                .WaitAsync(BatchDependentLimit);

            using (Assert.EnterMultipleScope()) {
                Assert.That(batch.IsCompleted, Is.False);
                Assert.That(results.Select(result => result.Count), Is.All.EqualTo(2));
            }
        } finally {
            releaseLoad.Set();
            releaseItem.Set();
        }

        await batch.WaitAsync(WaitLimit);
    }

    [Test]
    public async Task GetHistory_OnUiThreadRightAfterExecute_BatchStillCompletesAsync() {
        await SeedHistoryAsync();
        using ManualResetEventSlim releaseLoad = new();
        using ManualResetEventSlim reading = new();
        using SingleThreadContext ui = new();
        LoadTimeProvider time = new(releaseLoad);
        FileOperationService service = CreateService(time, new ContextRecycleBin(ui));
        FileOperationRequest request = CreateDeleteRequest();
        TaskCompletionSource<Task<FileOperationGroup>> started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try {
            ui.Post(
                _ => {
                    Task<FileOperationGroup> batch = service.ExecuteAsync(request);
                    reading.Set();
                    service.GetHistory();
                    started.SetResult(batch);
                },
                null
            );
            await time.Entered.WaitAsync(WaitLimit);
            Assert.That(reading.Wait(WaitLimit), Is.True);
            WaitUntilBlocked(ui.Thread);
        } finally {
            releaseLoad.Set();
        }

        Task<FileOperationGroup> execution = await started.Task.WaitAsync(WaitLimit);
        FileOperationGroup group = await execution.WaitAsync(WaitLimit);

        Assert.That(group.SucceededCount, Is.EqualTo(1));
    }

    [Test]
    public async Task GetHistoryAsync_AfterClear_BothEntryPointsReturnEmptyAsync() {
        await SeedHistoryAsync();
        FileOperationService service = CreateService();

        await service.ClearHistoryAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(await service.GetHistoryAsync(), Is.Empty);
            Assert.That(service.GetHistory(), Is.Empty);
        }
    }

    [Test]
    public async Task GetHistoryAsync_AlreadyLoaded_ReturnsCompletedTaskAsync() {
        FileOperationService service = CreateService();
        service.GetHistory();

        Task<IReadOnlyList<FileOperationGroup>> result = service.GetHistoryAsync();

        Assert.That(result.IsCompletedSuccessfully, Is.True);
        Assert.That(await result, Is.Empty);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task GetHistoryAsync_TokenAlreadyCanceled_ThrowsAsync(bool isLoaded) {
        FileOperationService service = CreateService();
        if (isLoaded) {
            service.GetHistory();
        }

        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        Task<IReadOnlyList<FileOperationGroup>> result = service.GetHistoryAsync(cancellation.Token);

        await Assert.CatchAsync<OperationCanceledException>(() => result);
    }

    [Test]
    public async Task GetHistoryAsync_FirstLoadFails_NextCallReadsAgainAsync() {
        await SeedHistoryAsync();
        LoadTimeProvider time = new() { Failure = new InvalidOperationException("clock") };
        FileOperationService service = CreateService(time);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetHistoryAsync());
        time.Failure = null;
        IReadOnlyList<FileOperationGroup> history = await service.GetHistoryAsync();

        Assert.That(history, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task GetHistoryAsync_DamagedGroupAndTwoReaders_LogsSkipOnceAsync() {
        await SeedHistoryAsync();
        string journal = Path.Combine(dataDirectory, "file-operations.json");
        JsonNode root = JsonNode.Parse(await File.ReadAllTextAsync(journal))!;
        root["Groups"]!.AsArray().Add(new JsonObject());
        await File.WriteAllTextAsync(journal, root.ToJsonString());
        FileOperationService service = CreateService();

        IReadOnlyList<FileOperationGroup>[] results = await Task
            .WhenAll(service.GetHistoryAsync(), service.GetHistoryAsync())
            .WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(results.Select(result => result.Count), Is.All.EqualTo(2));
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4932), Is.EqualTo(1));
        }
    }

    [Test]
    public void AddDesktopKitFileOperations_Default_ResolvesOneInstanceForAllTypes() {
        ServiceCollection services = CreateServices();

        services.AddDesktopKitFileOperations();
        using ServiceProvider provider = services.BuildServiceProvider();

        FileOperationService service = provider.GetRequiredService<FileOperationService>();
        using (Assert.EnterMultipleScope()) {
            Assert.That(provider.GetRequiredService<IFileOperationService>(), Is.SameAs(service));
            Assert.That(provider.GetRequiredService<IFileOperationHistoryReader>(), Is.SameAs(service));
        }
    }

    [Test]
    public void AddDesktopKitFileOperations_CalledTwice_AddsNoRegistration() {
        ServiceCollection services = CreateServices();
        services.AddDesktopKitFileOperations();
        int count = services.Count;

        services.AddDesktopKitFileOperations();

        Assert.That(services, Has.Count.EqualTo(count));
    }

    [Test]
    public void AddDesktopKitFileOperations_CustomServiceRegisteredFirst_SkipsBuiltInRegistrations() {
        ServiceCollection services = CreateServices();
        IFileOperationService custom = Substitute.For<IFileOperationService>();
        services.AddSingleton(custom);

        services.AddDesktopKitFileOperations();
        using ServiceProvider provider = services.BuildServiceProvider();

        using (Assert.EnterMultipleScope()) {
            Assert.That(provider.GetRequiredService<IFileOperationService>(), Is.SameAs(custom));
            Assert.That(provider.GetService<FileOperationService>(), Is.Null);
            Assert.That(provider.GetService<IFileOperationHistoryReader>(), Is.Null);
        }
    }

    [Test]
    public void AddDesktopKitFileOperations_KeyedServiceRegisteredFirst_RegistersBuiltInService() {
        ServiceCollection services = CreateServices();
        services.AddKeyedSingleton("custom", Substitute.For<IFileOperationService>());

        services.AddDesktopKitFileOperations();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IFileOperationService>(), Is.InstanceOf<FileOperationService>());
    }

    [Test]
    public void AddDesktopKitFileOperations_ReaderRegisteredByApp_KeepsAppRegistration() {
        ServiceCollection services = CreateServices();
        IFileOperationHistoryReader custom = Substitute.For<IFileOperationHistoryReader>();
        services.AddSingleton(custom);

        services.AddDesktopKitFileOperations();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IFileOperationHistoryReader>(), Is.SameAs(custom));
    }

    private ServiceCollection CreateServices() {
        ServiceCollection services = new();
        services.AddDesktopKitStorage("DesktopKitTests.App", options => options.RootOverride = dataDirectory);
        return services;
    }

    private FileOperationRequest CreateDeleteRequest() {
        string path = Path.Combine(demoDirectory, "delete.txt");
        File.WriteAllText(path, "content");
        return new FileOperationRequest {
            DisplayName = "delete",
            Operations = [FileOperation.Delete(path)]
        };
    }

    private static Task<IReadOnlyList<FileOperationGroup>> StartBlockedRead(FileOperationService service) {
        TaskCompletionSource<IReadOnlyList<FileOperationGroup>> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim reading = new();
        Thread thread = new(() => {
            reading.Set();
            try {
                result.SetResult(service.GetHistory());
            } catch (Exception exception) {
                result.SetException(exception);
            }
        }) {
            IsBackground = true
        };
        thread.Start();
        Assert.That(reading.Wait(WaitLimit), Is.True);
        WaitUntilBlocked(thread);
        return result.Task;
    }

    private static void WaitUntilBlocked(Thread thread) {
        Assert.That(
            SpinWait.SpinUntil(() => (thread.ThreadState & ThreadState.WaitSleepJoin) != 0, WaitLimit),
            Is.True
        );
    }

    private FileOperationService CreateService(TimeProvider? timeProvider = null, IRecycleBin? recycleBin = null) {
        return new FileOperationService(
            store,
            new FileOperationHistoryOptions(),
            recycleBin,
            timeProvider,
            logger: logger
        );
    }

    private async Task SeedHistoryAsync() {
        FileOperationService service = CreateService();
        foreach (string name in new[] { "first", "second" }) {
            await service.ExecuteAsync(new FileOperationRequest {
                DisplayName = name,
                Operations = [FileOperation.CreateFolder(Path.Combine(demoDirectory, name))]
            });
        }
    }

    /// <summary>
    /// 以單一執行緒處理投遞的工作，代替 UI 執行緒。
    /// </summary>
    private sealed class SingleThreadContext : SynchronizationContext, IDisposable {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> queue = [];

        public SingleThreadContext() {
            Thread = new Thread(() => {
                SetSynchronizationContext(this);
                foreach ((SendOrPostCallback callback, object? state) in queue.GetConsumingEnumerable()) {
                    callback(state);
                }
            }) {
                IsBackground = true
            };
            Thread.Start();
        }

        public Thread Thread { get; }

        public override void Post(SendOrPostCallback d, object? state) {
            queue.Add((d, state));
        }

        public void Dispose() {
            queue.CompleteAdding();
            if (Thread.Join(WaitLimit)) {
                queue.Dispose();
            }
        }
    }

    /// <summary>
    /// 模擬刪除前需要 UI 執行緒提供擁有者視窗的資源回收筒。
    /// </summary>
    private sealed class ContextRecycleBin : IRecycleBin {
        private readonly SynchronizationContext context;

        public ContextRecycleBin(SynchronizationContext context) {
            this.context = context;
        }

        public bool IsSupported => true;

        public async Task<RecycleResult> RecycleAsync(string path, CancellationToken cancellationToken = default) {
            TaskCompletionSource posted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            context.Post(_ => posted.SetResult(), null);
            await posted.Task.WaitAsync(BatchDependentLimit, cancellationToken).ConfigureAwait(false);
            File.Delete(path);
            return new RecycleResult { Status = RecycleStatus.Recycled, Token = "token" };
        }

        public Task<RecycleRestoreOutcome> RestoreAsync(
            string token,
            string originalPath,
            CancellationToken cancellationToken = default
        ) {
            throw new NotSupportedException();
        }
    }

    private sealed class LoadTimeProvider : TimeProvider {
        private readonly ManualResetEventSlim? release;
        private readonly TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int loadCount;

        public LoadTimeProvider(ManualResetEventSlim? release = null) {
            this.release = release;
        }

        public Task Entered => entered.Task;

        public int LoadCount => Volatile.Read(ref loadCount);

        public Exception? Failure { get; set; }

        public override DateTimeOffset GetUtcNow() {
            if (Failure is not null) {
                throw Failure;
            }

            // 只讀取紀錄時，本方法只在載入時呼叫一次，因此呼叫次數即載入次數。
            Interlocked.Increment(ref loadCount);
            entered.TrySetResult();
            release?.Wait(WaitLimit);
            return base.GetUtcNow();
        }
    }
}
