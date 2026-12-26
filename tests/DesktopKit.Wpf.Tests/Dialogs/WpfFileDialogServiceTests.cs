using System.Collections.Concurrent;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Dialogs;

[TestFixture]
public sealed class WpfFileDialogServiceTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private FakeUiAsyncDispatcher dispatcher = null!;
    private FakeRunner runner = null!;
    private WpfFileDialogService sut = null!;

    [SetUp]
    public void SetUp() {
        dispatcher = new FakeUiAsyncDispatcher();
        runner = new FakeRunner();
        sut = new WpfFileDialogService(dispatcher, runner, path => path == @"C:\exists");
    }

    [TearDown]
    public void TearDown() {
        dispatcher.Dispose();
    }

    [Test]
    public async Task PickFileAsync_CalledFromBackgroundThread_RunsRunnerOnUiThreadAsync() {
        int callerThread = await Task.Run(() => Environment.CurrentManagedThreadId);

        await Task.Run(() => sut.PickFileAsync(new FilePickerOptions())).WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(runner.ThreadIds.Single(), Is.EqualTo(dispatcher.UiThreadId));
            Assert.That(runner.ThreadIds.Single(), Is.Not.EqualTo(callerThread));
        }
    }

    [Test]
    public async Task PickFileAsync_CalledOnUiThread_RunsInlineAsync() {
        await dispatcher.InvokeAsync(() => sut.PickFileAsync(new FilePickerOptions()).GetAwaiter().GetResult()).WaitAsync(Timeout);

        Assert.That(runner.ThreadIds.Single(), Is.EqualTo(dispatcher.UiThreadId));
    }

    [Test]
    public async Task PickFileAsync_OptionsConverted_FilterTitleAndExistingInitialDirectoryPassedAsync() {
        FilePickerOptions options = new() {
            Title = "選檔案",
            Filters = [new FileTypeFilter { Description = "JSON", Extensions = [".json"] }],
            InitialDirectory = @"C:\exists"
        };

        await sut.PickFileAsync(options);

        Assert.That(runner.OpenRequests.Single(), Is.EqualTo(new OpenFileDialogRequest("選檔案", "JSON|*.json", @"C:\exists", null)));
    }

    [TestCase("a.json")]
    [TestCase(null)]
    public async Task PickFileAsync_SuggestedFileName_IsPassedUnchangedAsync(string? suggestedFileName) {
        await sut.PickFileAsync(new FilePickerOptions { SuggestedFileName = suggestedFileName });

        Assert.That(runner.OpenRequests.Single().SuggestedFileName, Is.EqualTo(suggestedFileName));
    }

    [Test]
    public async Task PickSaveFileAsync_OptionsConverted_SuggestedNameAndDefaultExtensionWithoutDotPassedAsync() {
        SaveFilePickerOptions options = new() {
            Title = "另存",
            Filters = [new FileTypeFilter { Description = "JSON", Extensions = [".json"] }],
            SuggestedFileName = "a.json",
            DefaultExtension = ".json"
        };

        await sut.PickSaveFileAsync(options);

        Assert.That(runner.SaveRequests.Single(), Is.EqualTo(new SaveFileDialogRequest("另存", "JSON|*.json", null, "a.json", "json", true)));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task PickSaveFileAsync_OverwritePromptOption_IsPassedToRunnerAsync(bool isOverwritePromptEnabled) {
        await sut.PickSaveFileAsync(new SaveFilePickerOptions { IsOverwritePromptEnabled = isOverwritePromptEnabled });

        Assert.That(runner.SaveRequests.Single().IsOverwritePromptEnabled, Is.EqualTo(isOverwritePromptEnabled));
    }

    [Test]
    public async Task PickFolderAsync_OptionsConverted_TitleAndInitialDirectoryPassedAsync() {
        await sut.PickFolderAsync(new FolderPickerOptions { Title = "選資料夾", InitialDirectory = @"C:\exists" });

        Assert.That(runner.FolderRequests.Single(), Is.EqualTo(new FolderDialogRequest("選資料夾", @"C:\exists")));
    }

    [Test]
    public async Task PickFileAsync_UserCancels_ReturnsNullAsync() {
        runner.Result = null;

        string? result = await sut.PickFileAsync(new FilePickerOptions());

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task PickFileAsync_ReturnsPickedPathAsync() {
        runner.Result = @"C:\data\a.json";

        string? result = await sut.PickFileAsync(new FilePickerOptions());

        Assert.That(result, Is.EqualTo(@"C:\data\a.json"));
    }

    [Test]
    public void PickFileAsync_InvalidFilter_ThrowsArgumentExceptionBeforeDispatching() {
        FilePickerOptions options = new() { Filters = [new FileTypeFilter {
            Description = "JSON",
            Extensions = ["json"]
        }] };

        Assert.Throws<ArgumentException>(() => sut.PickFileAsync(options));
        Assert.That(dispatcher.InvokeCalls, Is.EqualTo(0));
    }

    [Test]
    public void PickSaveFileAsync_InvalidDefaultExtension_ThrowsArgumentExceptionBeforeDispatching() {
        SaveFilePickerOptions options = new() { DefaultExtension = "json" };

        Assert.Throws<ArgumentException>(() => sut.PickSaveFileAsync(options));
        Assert.That(dispatcher.InvokeCalls, Is.EqualTo(0));
    }

    [Test]
    public async Task PickFileAsync_NonExistentInitialDirectory_IsNotPassedToRunnerAsync() {
        await sut.PickFileAsync(new FilePickerOptions { InitialDirectory = @"C:\missing" });

        Assert.That(runner.OpenRequests.Single().InitialDirectory, Is.Null);
    }

    [Test]
    public async Task PickFileAsync_TokenAlreadyCancelled_ReturnsCanceledTaskAndDoesNotShowDialogAsync() {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        Task<string?> task = sut.PickFileAsync(new FilePickerOptions(), cancellation.Token);

        using (Assert.EnterMultipleScope()) {
            Assert.That(task.IsCanceled, Is.True);
            Assert.That(runner.OpenRequests, Is.Empty);
        }
    }

    [Test]
    public async Task PickFileAsync_DispatcherAbortsQueuedWork_ReturnsNullAndLogsShutdownAsync() {
        ListLogger<WpfFileDialogService> logger = new();
        sut = new WpfFileDialogService(dispatcher, runner, path => path == @"C:\exists", logger);
        dispatcher.AbortQueuedWork = true;

        string? result = await sut.PickFileAsync(new FilePickerOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(runner.OpenRequests, Is.Empty);
            Assert.That(logger.Of(LogLevel.Debug).Any(entry => entry.EventId.Id == 4821), Is.True);
        }
    }

    [Test]
    public async Task PickFolderAsync_DispatcherAbortsQueuedWork_ReturnsNullAsync() {
        dispatcher.AbortQueuedWork = true;

        string? result = await sut.PickFolderAsync(new FolderPickerOptions());

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task PickFileAsync_DispatcherAbortsWhileTokenCancelled_StillThrowsOperationCanceledExceptionAsync() {
        using CancellationTokenSource cancellation = new();
        dispatcher.BeforeRun = cancellation.Cancel;
        dispatcher.AbortQueuedWork = true;

        await Assert.CatchAsync<OperationCanceledException>(async () => await sut.PickFileAsync(new FilePickerOptions(), cancellation.Token));
    }

    [Test]
    public async Task PickFileAsync_TokenCancelledAfterDispatchBeforeShow_ThrowsOperationCanceledExceptionAsync() {
        using CancellationTokenSource cancellation = new();
        dispatcher.BeforeRun = cancellation.Cancel;

        await Assert.CatchAsync<OperationCanceledException>(async () => await sut.PickFileAsync(new FilePickerOptions(), cancellation.Token));

        Assert.That(runner.OpenRequests, Is.Empty);
    }

    [Test]
    public async Task PickFileAsync_TokenCancelledAfterDialogShown_ReturnsPathNormallyAsync() {
        using CancellationTokenSource cancellation = new();
        runner.Result = @"C:\data\a.json";
        runner.OnShow = cancellation.Cancel;

        string? result = await sut.PickFileAsync(new FilePickerOptions(), cancellation.Token);

        Assert.That(result, Is.EqualTo(@"C:\data\a.json"));
    }

    [Test]
    public async Task PickFileAsync_ShutdownStarted_ReturnsNullAndDoesNotShowDialogAsync() {
        dispatcher.HasShutdownStarted = true;

        string? result = await sut.PickFileAsync(new FilePickerOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(runner.OpenRequests, Is.Empty);
        }
    }

    [Test]
    public void PickFileAsync_NullOptions_ThrowsArgumentNullException() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(() => sut.PickFileAsync(null!));
            Assert.Throws<ArgumentNullException>(() => sut.PickFolderAsync(null!));
            Assert.Throws<ArgumentNullException>(() => sut.PickSaveFileAsync(null!));
        }
    }

    [Test]
    public async Task PickFileAsync_RunnerThrows_ExceptionPropagatesAsync() {
        runner.Failure = new InvalidOperationException("boom");

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await sut.PickFileAsync(new FilePickerOptions()));
    }

    [Test]
    public async Task PickFilesAsync_ThreeFilesPicked_ReturnsThreePathsInOrderAsync() {
        runner.Results = [@"C:\data\報 表 一.xlsx", @"C:\data\報表,二.xlsx", @"C:\data\note three.txt"];

        IReadOnlyList<string> result = await sut.PickFilesAsync(new FilePickerOptions {
            Title = "選檔案",
            InitialDirectory = @"C:\exists"
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(runner.Results));
            Assert.That(runner.OpenFilesRequests.Single(), Is.EqualTo(new OpenFileDialogRequest("選檔案", null, @"C:\exists", null)));
            Assert.That(runner.OpenRequests, Is.Empty);
        }
    }

    [Test]
    public async Task PickFilesAsync_UserCancels_ReturnsEmptyListAsync() {
        runner.Results = null;

        IReadOnlyList<string> result = await sut.PickFilesAsync(new FilePickerOptions());

        Assert.That(result, Is.Empty);
    }

    [Test]
    public async Task PickFilesAsync_ShutdownStarted_ReturnsEmptyListAndDoesNotShowDialogAsync() {
        dispatcher.HasShutdownStarted = true;

        IReadOnlyList<string> result = await sut.PickFilesAsync(new FilePickerOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Empty);
            Assert.That(runner.OpenFilesRequests, Is.Empty);
        }
    }

    [Test]
    public async Task PickFilesAsync_TokenAlreadyCancelled_ReturnsCanceledTaskAndDoesNotShowDialogAsync() {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        Task<IReadOnlyList<string>> task = sut.PickFilesAsync(new FilePickerOptions(), cancellation.Token);

        await Assert.CatchAsync<OperationCanceledException>(async () => await task);
        using (Assert.EnterMultipleScope()) {
            Assert.That(task.IsCanceled, Is.True);
            Assert.That(runner.OpenFilesRequests, Is.Empty);
        }
    }

    [Test]
    public void PickFilesAsync_InvalidFilter_ThrowsArgumentExceptionBeforeDispatching() {
        FilePickerOptions options = new() { Filters = [new FileTypeFilter {
            Description = "JSON",
            Extensions = ["json"]
        }] };

        Assert.Throws<ArgumentException>(() => sut.PickFilesAsync(options));
        Assert.That(dispatcher.InvokeCalls, Is.EqualTo(0));
    }

    [Test]
    public void PickFilesAsync_NullOptions_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => sut.PickFilesAsync(null!));
    }

    [TestCase(true)]
    [TestCase(false)]
    [Apartment(ApartmentState.STA)]
    public void CreateOpenDialog_Multiselect_FollowsArgument(bool multiselect) {
        Microsoft.Win32.OpenFileDialog dialog = WpfDialogRunner.CreateOpenDialog(new OpenFileDialogRequest(null, null, null, null), multiselect);

        Assert.That(dialog.Multiselect, Is.EqualTo(multiselect));
    }

    [TestCase(true)]
    [TestCase(false)]
    [Apartment(ApartmentState.STA)]
    public void CreateSaveDialog_OverwritePrompt_FollowsRequest(bool isOverwritePromptEnabled) {
        SaveFileDialogRequest request = new(null, null, null, null, null, isOverwritePromptEnabled);

        Microsoft.Win32.SaveFileDialog dialog = WpfDialogRunner.CreateSaveDialog(request);

        Assert.That(dialog.OverwritePrompt, Is.EqualTo(isOverwritePromptEnabled));
    }

    private sealed class FakeRunner : IDialogRunner {
        public List<OpenFileDialogRequest> OpenRequests { get; } = [];

        public List<OpenFileDialogRequest> OpenFilesRequests { get; } = [];

        public IReadOnlyList<string>? Results { get; set; } = [@"C:\data\picked"];

        public List<FolderDialogRequest> FolderRequests { get; } = [];

        public List<SaveFileDialogRequest> SaveRequests { get; } = [];

        public List<int> ThreadIds { get; } = [];

        public string? Result { get; set; } = @"C:\data\picked";

        public Action? OnShow { get; set; }

        public Exception? Failure { get; set; }

        public string? ShowOpenFile(OpenFileDialogRequest request) {
            OpenRequests.Add(request);
            return Show();
        }

        public IReadOnlyList<string>? ShowOpenFiles(OpenFileDialogRequest request) {
            OpenFilesRequests.Add(request);
            Show();
            return Results;
        }

        public string? ShowPickFolder(FolderDialogRequest request) {
            FolderRequests.Add(request);
            return Show();
        }

        public string? ShowSaveFile(SaveFileDialogRequest request) {
            SaveRequests.Add(request);
            return Show();
        }

        private string? Show() {
            ThreadIds.Add(Environment.CurrentManagedThreadId);
            if (Failure is not null) {
                throw Failure;
            }

            OnShow?.Invoke();
            return Result;
        }
    }

    /// <summary>
    /// 測試用的 UI 執行緒切換：委派在一條獨立的具名執行緒上依序執行，用來驗證呼叫在 UI 執行緒之外與之內的行為。
    /// </summary>
    private sealed class FakeUiAsyncDispatcher : IUiAsyncDispatcher, IDisposable {
        private readonly BlockingCollection<Action> queue = [];
        private readonly Thread thread;
        private int invokeCalls;

        internal FakeUiAsyncDispatcher() {
            thread = new Thread(() => {
                foreach (Action action in queue.GetConsumingEnumerable()) {
                    action();
                }
            }) {
                IsBackground = true,
                Name = "FakeUiThread"
            };
            thread.Start();
            UiThreadId = thread.ManagedThreadId;
        }

        internal int UiThreadId { get; }

        internal int InvokeCalls => Volatile.Read(ref invokeCalls);

        // 在 UI 執行緒執行委派之前呼叫，讓測試在「已切換、尚未執行」之間插入動作。
        internal Action? BeforeRun { get; set; }

        public bool HasShutdownStarted { get; set; }

        // 模擬 Dispatcher 關閉：排入的委派不會執行，回傳的工作以取消結束。
        internal bool AbortQueuedWork { get; set; }

        public bool CheckAccess() {
            return Environment.CurrentManagedThreadId == UiThreadId;
        }

        public Task<T> InvokeAsync<T>(Func<T> function) {
            Interlocked.Increment(ref invokeCalls);
            if (AbortQueuedWork) {
                BeforeRun?.Invoke();
                return Task.FromCanceled<T>(new CancellationToken(true));
            }

            if (CheckAccess()) {
                try {
                    return Task.FromResult(function());
                } catch (Exception exception) {
                    return Task.FromException<T>(exception);
                }
            }

            TaskCompletionSource<T> source = new(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.Add(() => {
                try {
                    BeforeRun?.Invoke();
                    source.SetResult(function());
                } catch (Exception exception) {
                    source.SetException(exception);
                }
            });
            return source.Task;
        }

        public void Dispose() {
            queue.CompleteAdding();
            thread.Join(TimeSpan.FromSeconds(5));
            queue.Dispose();
        }
    }
}
