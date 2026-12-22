using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Wpf.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WebViewRebuilderTests {
    private static readonly IReadOnlyList<string> Reasons = ["test"];

    private SignalingTimeProvider time = null!;
    private ListLogger<WebViewRebuilderTests> logger = null!;
    private FakeSurface surface = null!;
    private List<string> navigations = null!;

    [SetUp]
    public void SetUp() {
        time = new SignalingTimeProvider();
        logger = new ListLogger<WebViewRebuilderTests>();
        surface = new FakeSurface();
        navigations = [];
    }

    [Test]
    public async Task RebuildAsync_RouteCaptured_CallsStepsInFixedOrderAsync() {
        surface.Route = "orders?id=1";
        WebViewRebuilder<FakeView> sut = CreateSut();

        await sut.RebuildAsync(Reasons);

        Assert.That(
            surface.Calls,
            Is.EqualTo(new[] { "Capture", "Create", "Collapse", "DetachPrompts", "TryDispatch", "DisposeAsync", "Remove" })
        );
        Assert.That(navigations, Is.EqualTo(new[] { "orders?id=1" }));
    }

    [Test]
    public async Task RebuildAsync_ReleaseNeverCompletes_RestoresRouteBeforeReleaseFinishesAsync() {
        surface.Route = "orders?id=1";
        surface.DisposeBehavior = () => new ValueTask(new TaskCompletionSource().Task);
        WebViewRebuilder<FakeView> sut = CreateSut();

        Task rebuild = sut.RebuildAsync(Reasons);
        for (int i = 0; i < 500 && navigations.Count == 0; i++) {
            await Task.Delay(10);
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(navigations, Is.EqualTo(new[] { "orders?id=1" }));
            Assert.That(rebuild.IsCompleted, Is.False);
            Assert.That(surface.Calls, Does.Not.Contain("Remove"));
            Assert.That(surface.DispatchedViews, Is.EqualTo(new[] { surface.NewView }));
        }

        await time.AdvanceUntilCompletedAsync(rebuild);
        await rebuild;

        Assert.That(surface.Calls, Does.Contain("ForceDispose"));
    }

    [Test]
    public async Task RebuildAsync_ReleaseCompletesBeforeRestoreFinishes_WaitsForRestoreAsync() {
        surface.Route = "a";
        TaskCompletionSource dispatch = new();
        surface.DispatchBehavior = async work => {
            await dispatch.Task;
            work(new EmptyServiceProvider());
            return true;
        };
        WebViewRebuilder<FakeView> sut = CreateSut();

        Task rebuild = sut.RebuildAsync(Reasons);
        for (int i = 0; i < 500 && !surface.Calls.Contains("Remove"); i++) {
            await Task.Delay(10);
        }

        Assert.That(rebuild.IsCompleted, Is.False);

        dispatch.SetResult();
        await rebuild;

        Assert.That(rebuild.IsCompletedSuccessfully, Is.True);
    }

    [Test]
    public async Task RebuildAsync_ReleaseThrows_StillWaitsForRestoreBeforeThrowingAsync() {
        surface.Route = "a";
        surface.RemoveFailure = new InvalidOperationException("remove");
        TaskCompletionSource dispatch = new();
        surface.DispatchBehavior = async work => {
            await dispatch.Task;
            work(new EmptyServiceProvider());
            return true;
        };
        WebViewRebuilder<FakeView> sut = CreateSut();

        Task rebuild = sut.RebuildAsync(Reasons);
        for (int i = 0; i < 500 && !surface.Calls.Contains("Remove"); i++) {
            await Task.Delay(10);
        }

        bool completedBeforeRestore = rebuild.IsCompleted;
        dispatch.SetResult();
        InvalidOperationException? thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => rebuild);

        using (Assert.EnterMultipleScope()) {
            Assert.That(completedBeforeRestore, Is.False);
            Assert.That(thrown!.Message, Is.EqualTo("remove"));
            Assert.That(navigations, Is.EqualTo(new[] { "a" }));
        }
    }

    [Test]
    public async Task RebuildAsync_CallsStepsWithOldViewForReleaseAndNewViewForRestoreAsync() {
        surface.Route = "a";
        WebViewRebuilder<FakeView> sut = CreateSut();

        await sut.RebuildAsync(Reasons);

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.CollapsedViews, Is.EqualTo(new[] { surface.OldView }));
            Assert.That(surface.RemovedViews, Is.EqualTo(new[] { surface.OldView }));
            Assert.That(surface.DispatchedViews, Is.EqualTo(new[] { surface.NewView }));
        }
    }

    [Test]
    public async Task RebuildAsync_RealPromptServiceAndNeverCompletingRelease_PendingConfirmReturnsFalseRightAfterDetachAsync() {
        (IPromptService prompts, IPromptPresenterRegistry registry) = CreatePromptServices();
        IPromptPresenter presenter = Substitute.For<IPromptPresenter>();
        presenter.ConfirmAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(new TaskCompletionSource<bool>().Task);
        registry.Attach(presenter);
        Task<bool> pendingConfirm = prompts.ConfirmAsync("標題", "訊息");
        surface.OnDetachPrompts = registry.DetachAll;
        surface.DisposeBehavior = () => new ValueTask(new TaskCompletionSource().Task);
        WebViewRebuilder<FakeView> sut = CreateSut();

        Task rebuild = sut.RebuildAsync(Reasons);
        bool confirmed = await pendingConfirm.WaitAsync(TimeSpan.FromSeconds(5));

        using (Assert.EnterMultipleScope()) {
            Assert.That(confirmed, Is.False);
            Assert.That(rebuild.IsCompleted, Is.False);
        }

        await time.AdvanceUntilCompletedAsync(rebuild);
        await rebuild;
    }

    [Test]
    public async Task RebuildAsync_CreateThrows_KeepsOldViewAndDoesNotDetachPromptsAsync() {
        (IPromptService prompts, IPromptPresenterRegistry registry) = CreatePromptServices();
        IPromptPresenter presenter = Substitute.For<IPromptPresenter>();
        presenter.ConfirmAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(new TaskCompletionSource<bool>().Task);
        registry.Attach(presenter);
        Task<bool> pendingConfirm = prompts.ConfirmAsync("標題", "訊息");
        surface.OnDetachPrompts = registry.DetachAll;
        surface.CreateFailure = new InvalidOperationException("create");
        WebViewRebuilder<FakeView> sut = CreateSut();

        await sut.RebuildAsync(Reasons);

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.Calls, Is.EqualTo(new[] { "Capture", "Create", "RemoveHalfBuilt" }));
            Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(1));
            Assert.That(pendingConfirm.IsCompleted, Is.False);
        }
    }

    [Test]
    public async Task RebuildAsync_TargetInvalidAfterRouteCapture_AbortsBeforeCreatingNewViewAsync() {
        surface.Route = "a";
        surface.OldViewValid = false;
        WebViewRebuilder<FakeView> sut = CreateSut();

        await sut.RebuildAsync(Reasons);

        Assert.That(surface.Calls, Is.EqualTo(new[] { "Capture" }));
    }

    [Test]
    public async Task RebuildAsync_TargetBecomesInvalidWhileCapturing_AbortsAsync() {
        TaskCompletionSource<string?> capture = new();
        surface.CaptureBehavior = () => capture.Task;
        WebViewRebuilder<FakeView> sut = CreateSut();

        Task rebuild = sut.RebuildAsync(Reasons);
        surface.OldViewValid = false;
        capture.SetResult("a");
        await rebuild;

        Assert.That(surface.Calls, Is.EqualTo(new[] { "Capture" }));
    }

    [Test]
    public async Task RebuildAsync_RemoveHalfBuiltThrows_DoesNotThrowAndLogsWarningAsync() {
        surface.CreateFailure = new InvalidOperationException("create");
        surface.RemoveHalfBuiltFailure = new InvalidOperationException("remove");
        WebViewRebuilder<FakeView> sut = CreateSut();

        await sut.RebuildAsync(Reasons);

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("https://x.test/a")]
    public async Task RebuildAsync_NoUsableRoute_DoesNotRestoreAsync(string? route) {
        surface.Route = route;
        WebViewRebuilder<FakeView> sut = CreateSut();

        await sut.RebuildAsync(Reasons);

        Assert.That(surface.Calls, Does.Not.Contain("TryDispatch"));
    }

    [Test]
    public async Task RebuildAsync_CaptureThrows_ContinuesRebuildWithoutRestoreAsync() {
        surface.CaptureFailure = new InvalidOperationException("capture");
        WebViewRebuilder<FakeView> sut = CreateSut();

        await sut.RebuildAsync(Reasons);

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.Calls, Does.Contain("Create"));
            Assert.That(surface.Calls, Does.Contain("Remove"));
            Assert.That(surface.Calls, Does.Not.Contain("TryDispatch"));
        }
    }

    [Test]
    public async Task RebuildAsync_CaptureNeverCompletes_ContinuesAfterOneSecondWithoutRestoreAsync() {
        surface.CaptureBehavior = () => new TaskCompletionSource<string?>().Task;
        WebViewRebuilder<FakeView> sut = CreateSut();

        Task rebuild = sut.RebuildAsync(Reasons);
        await time.AdvanceUntilCompletedAsync(rebuild);
        await rebuild;

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.Calls, Does.Contain("Create"));
            Assert.That(surface.Calls, Does.Not.Contain("TryDispatch"));
        }
    }

    [Test]
    public async Task RebuildAsync_RestoreFails_FinishesNormallyWithOneWarningAsync() {
        surface.Route = "a";
        surface.DispatchResult = false;
        WebViewRebuilder<FakeView> sut = CreateSut();

        Task rebuild = sut.RebuildAsync(Reasons);
        await time.AdvanceUntilCompletedAsync(rebuild);
        await rebuild;

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuild.IsCompletedSuccessfully, Is.True);
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
            Assert.That(surface.Calls, Does.Contain("Remove"));
        }
    }

    [Test]
    public async Task RebuildAsync_DisposeFails_ForceDisposesAndStillRestoresRouteAsync() {
        surface.Route = "a";
        surface.DisposeBehavior = () => throw new InvalidOperationException("dispose");
        WebViewRebuilder<FakeView> sut = CreateSut();

        await sut.RebuildAsync(Reasons);

        Assert.That(
            surface.Calls,
            Is.EqualTo(new[] { "Capture", "Create", "Collapse", "DetachPrompts", "TryDispatch", "DisposeAsync", "ForceDispose", "Remove" })
        );
    }

    [Test]
    public async Task RebuildAsync_NullReasons_ThrowsArgumentNullExceptionAsync() {
        WebViewRebuilder<FakeView> sut = CreateSut();

        await Assert.ThrowsAsync<ArgumentNullException>(() => sut.RebuildAsync(null!));
    }

    private static (IPromptService Prompts, IPromptPresenterRegistry Registry) CreatePromptServices() {
        ServiceCollection services = new();
        services.AddDesktopKitPrompts();
        ServiceProvider provider = services.BuildServiceProvider();
        return (provider.GetRequiredService<IPromptService>(), provider.GetRequiredService<IPromptPresenterRegistry>());
    }

    private WebViewRebuilder<FakeView> CreateSut() {
        return new WebViewRebuilder<FakeView>(
            surface,
            new WebViewReleaser(TimeSpan.FromSeconds(5), time, logger),
            new WebViewRouteRestorer(time, logger, (_, route) => navigations.Add(route)),
            time,
            logger
        );
    }

    private sealed class FakeView {
        internal FakeView(string name) {
            Name = name;
        }

        internal string Name { get; }
    }

    private sealed class FakeSurface : IWebViewSurface<FakeView> {
        public FakeView OldView { get; } = new("old");

        public FakeView NewView { get; } = new("new");

        public List<string> Calls { get; } = [];

        public List<FakeView> CollapsedViews { get; } = [];

        public List<FakeView> RemovedViews { get; } = [];

        public List<FakeView> DispatchedViews { get; } = [];

        public string? Route { get; set; }

        public Exception? CaptureFailure { get; set; }

        public Func<Task<string?>>? CaptureBehavior { get; set; }

        public Exception? CreateFailure { get; set; }

        public Exception? RemoveHalfBuiltFailure { get; set; }

        public Exception? RemoveFailure { get; set; }

        public Func<ValueTask>? DisposeBehavior { get; set; }

        public Action? OnDetachPrompts { get; set; }

        public bool DispatchResult { get; set; } = true;

        public Func<Action<IServiceProvider>, Task<bool>>? DispatchBehavior { get; set; }

        public bool OldViewValid { get; set; } = true;

        public FakeView Current => OldView;

        public Task<string?> CaptureRouteAsync(FakeView view) {
            Calls.Add("Capture");
            if (CaptureFailure is not null) {
                throw CaptureFailure;
            }

            return CaptureBehavior?.Invoke() ?? Task.FromResult(Route);
        }

        public FakeView CreateAndAttachNew() {
            Calls.Add("Create");
            if (CreateFailure is not null) {
                throw CreateFailure;
            }

            return NewView;
        }

        public void RemoveHalfBuilt() {
            Calls.Add("RemoveHalfBuilt");
            if (RemoveHalfBuiltFailure is not null) {
                throw RemoveHalfBuiltFailure;
            }
        }

        public void Collapse(FakeView view) {
            Calls.Add("Collapse");
            CollapsedViews.Add(view);
        }

        public void DetachPrompts() {
            Calls.Add("DetachPrompts");
            OnDetachPrompts?.Invoke();
        }

        public ValueTask DisposeAsync(FakeView view) {
            Calls.Add("DisposeAsync");
            return DisposeBehavior?.Invoke() ?? ValueTask.CompletedTask;
        }

        public bool ForceDispose(FakeView view) {
            Calls.Add("ForceDispose");
            return true;
        }

        public void Remove(FakeView view) {
            Calls.Add("Remove");
            RemovedViews.Add(view);
            if (RemoveFailure is not null) {
                throw RemoveFailure;
            }
        }

        public Task<bool> TryDispatchAsync(FakeView view, Action<IServiceProvider> work) {
            Calls.Add("TryDispatch");
            DispatchedViews.Add(view);
            if (DispatchBehavior is not null) {
                return DispatchBehavior(work);
            }

            if (DispatchResult) {
                work(new EmptyServiceProvider());
            }

            return Task.FromResult(DispatchResult);
        }

        public bool IsTargetValid(FakeView view) {
            return ReferenceEquals(view, OldView) ? OldViewValid : true;
        }
    }

    private sealed class EmptyServiceProvider : IServiceProvider {
        public object? GetService(Type serviceType) {
            return null;
        }
    }
}
