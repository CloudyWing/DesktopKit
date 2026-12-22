using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Prompts;

[TestFixture]
public sealed class PromptServiceTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    private ListLogger<PromptService> logger = null!;
    private PromptService sut = null!;

    [SetUp]
    public void SetUp() {
        logger = new ListLogger<PromptService>();
        sut = new PromptService(logger);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ConfirmAsync_PresenterReturnsResult_ReturnsSameResultAsync(bool answer) {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(answer));
        sut.Attach(presenter);

        bool result = await sut.ConfirmAsync("標題", "訊息", new ConfirmOptions { ConfirmText = "刪除", CancelText = "保留" });

        Assert.That(result, Is.EqualTo(answer));
    }

    [Test]
    public async Task ConfirmAsync_CustomTexts_ForwardsThemUnchangedAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(true));
        sut.Attach(presenter);

        await sut.ConfirmAsync("標題", "訊息", new ConfirmOptions { ConfirmText = "刪除", CancelText = "保留" });

        await presenter.Received(1).ConfirmAsync("標題", "訊息", "刪除", "保留");
    }

    [TestCase(null, null)]
    [TestCase("", " ")]
    public async Task ConfirmAsync_BlankTexts_UsesDefaultTextsAsync(string? confirmText, string? cancelText) {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(true));
        sut.Attach(presenter);

        await sut.ConfirmAsync("標題", "訊息", new ConfirmOptions {
            ConfirmText = confirmText,
            CancelText = cancelText
        });

        await presenter.Received(1).ConfirmAsync("標題", "訊息", "確定", "取消");
    }

    [Test]
    public async Task ConfirmAsync_NullOptions_UsesDefaultTextsAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(true));
        sut.Attach(presenter);

        await sut.ConfirmAsync("標題", "訊息", null);

        await presenter.Received(1).ConfirmAsync("標題", "訊息", "確定", "取消");
    }

    [Test]
    public async Task ConfirmAsync_OnlyConfirmText_UsesDefaultCancelTextAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(true));
        sut.Attach(presenter);

        await sut.ConfirmAsync("標題", "訊息", new ConfirmOptions { ConfirmText = "刪除" });

        await presenter.Received(1).ConfirmAsync("標題", "訊息", "刪除", "取消");
    }

    [Test]
    public async Task ConfirmAsync_OnlyCancelText_UsesDefaultConfirmTextAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(true));
        sut.Attach(presenter);

        await sut.ConfirmAsync("標題", "訊息", new ConfirmOptions { CancelText = "保留" });

        await presenter.Received(1).ConfirmAsync("標題", "訊息", "確定", "保留");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ShowMessageAsync_PresenterReturnsResult_ReturnsSameResultAsync(bool answer) {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ShowMessageAsync(default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(answer));
        sut.Attach(presenter);

        bool result = await sut.ShowMessageAsync("提示", "已完成");

        Assert.That(result, Is.EqualTo(answer));
    }

    [Test]
    public async Task ShowMessageAsync_CustomOkText_ForwardsItUnchangedAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ShowMessageAsync(default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(true));
        sut.Attach(presenter);

        await sut.ShowMessageAsync("提示", "已完成", new MessageOptions { OkText = "知道了" });

        await presenter.Received(1).ShowMessageAsync("提示", "已完成", "知道了");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public async Task ShowMessageAsync_BlankOkText_UsesDefaultTextAsync(string? okText) {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ShowMessageAsync(default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(true));
        sut.Attach(presenter);

        await sut.ShowMessageAsync("提示", "已完成", new MessageOptions { OkText = okText });

        await presenter.Received(1).ShowMessageAsync("提示", "已完成", "確定");
    }

    [Test]
    public async Task ShowMessageAsync_NullOptions_UsesDefaultTextAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ShowMessageAsync(default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(true));
        sut.Attach(presenter);

        await sut.ShowMessageAsync("提示", "已完成");

        await presenter.Received(1).ShowMessageAsync("提示", "已完成", "確定");
    }

    [Test]
    public void Notify_ActivePresenter_ForwardsKindAndMessage() {
        IPromptPresenter presenter = CreatePresenter();
        sut.Attach(presenter);

        sut.Notify(StatusKind.Warning, "注意");

        presenter.Received(1).ShowSnackbar(StatusKind.Warning, "注意");
    }

    [Test]
    public void Notify_LastRegisteredPresenterIsActive_AndPreviousReturnsAfterItsRegistrationDisposed() {
        IPromptPresenter first = CreatePresenter();
        IPromptPresenter second = CreatePresenter();
        sut.Attach(first);
        IDisposable secondRegistration = sut.Attach(second);

        sut.Notify(StatusKind.Info, "one");
        secondRegistration.Dispose();
        sut.Notify(StatusKind.Info, "two");

        using (Assert.EnterMultipleScope()) {
            second.Received(1).ShowSnackbar(StatusKind.Info, "one");
            first.DidNotReceive().ShowSnackbar(StatusKind.Info, "one");
            first.Received(1).ShowSnackbar(StatusKind.Info, "two");
            second.DidNotReceive().ShowSnackbar(StatusKind.Info, "two");
        }
    }

    [Test]
    public void AddDesktopKitPrompts_ResolvesServiceAndRegistryAsSameInstance() {
        ServiceCollection services = new();
        services.AddDesktopKitPrompts();
        using ServiceProvider provider = services.BuildServiceProvider();

        IPromptService service = provider.GetRequiredService<IPromptService>();
        IPromptPresenterRegistry registry = provider.GetRequiredService<IPromptPresenterRegistry>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(registry, Is.SameAs(service));
            Assert.That(provider.GetRequiredService<IPromptService>(), Is.SameAs(service));
        }
    }

    [Test]
    public void AddDesktopKitPrompts_AppRegisteredOwnService_DoesNotOverrideIt() {
        IPromptService own = Substitute.For<IPromptService>();
        ServiceCollection services = new();
        services.AddSingleton(own);
        services.AddDesktopKitPrompts();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IPromptService>(), Is.SameAs(own));
    }

    [Test]
    public async Task ConfirmAndShowMessageAsync_NoPresenter_ReturnFalseAndNotifyDoesNotThrowAsync() {
        bool confirmed = await sut.ConfirmAsync("標題", "訊息");
        bool shown = await sut.ShowMessageAsync("標題", "訊息");

        using (Assert.EnterMultipleScope()) {
            Assert.That(confirmed, Is.False);
            Assert.That(shown, Is.False);
            Assert.DoesNotThrow(() => sut.Notify(StatusKind.Info, "訊息"));
            Assert.That(logger.Entries, Is.Empty);
        }
    }

    [Test]
    public async Task ConfirmAsync_PresenterNeverCompletesAndRegistrationDisposed_ReturnsFalseAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(new TaskCompletionSource<bool>().Task);
        IDisposable registration = sut.Attach(presenter);

        Task<bool> pending = sut.ConfirmAsync("標題", "訊息");
        Assert.That(pending.IsCompleted, Is.False);
        registration.Dispose();
        bool result = await pending.WaitAsync(WaitLimit);

        Assert.That(result, Is.False);
    }

    [Test]
    public async Task ShowMessageAsync_PresenterNeverCompletesAndRegistrationDisposed_ReturnsFalseAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ShowMessageAsync(default!, default!, default!)
            .ReturnsForAnyArgs(new TaskCompletionSource<bool>().Task);
        IDisposable registration = sut.Attach(presenter);

        Task<bool> pending = sut.ShowMessageAsync("標題", "訊息");
        Assert.That(pending.IsCompleted, Is.False);
        registration.Dispose();
        bool result = await pending.WaitAsync(WaitLimit);

        Assert.That(result, Is.False);
    }

    [Test]
    public async Task ConfirmAsync_PresenterThrowsSynchronously_ReturnsFalseAndLogsWarningAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!)
            .ThrowsForAnyArgs(new InvalidOperationException("boom"));
        sut.Attach(presenter);

        bool result = await sut.ConfirmAsync("標題", "訊息");

        AssertOneWarning(result);
    }

    [Test]
    public async Task ShowMessageAsync_PresenterThrowsSynchronously_ReturnsFalseAndLogsWarningAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ShowMessageAsync(default!, default!, default!)
            .ThrowsForAnyArgs(new InvalidOperationException("boom"));
        sut.Attach(presenter);

        bool result = await sut.ShowMessageAsync("標題", "訊息");

        AssertOneWarning(result);
    }

    [Test]
    public async Task ConfirmAsync_PresenterTaskFails_ReturnsFalseAndLogsWarningAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(Task.FromException<bool>(new InvalidOperationException("boom")));
        sut.Attach(presenter);

        bool result = await sut.ConfirmAsync("標題", "訊息");

        AssertOneWarning(result);
    }

    [Test]
    public async Task ShowMessageAsync_PresenterTaskFails_ReturnsFalseAndLogsWarningAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ShowMessageAsync(default!, default!, default!)
            .ReturnsForAnyArgs(Task.FromException<bool>(new InvalidOperationException("boom")));
        sut.Attach(presenter);

        bool result = await sut.ShowMessageAsync("標題", "訊息");

        AssertOneWarning(result);
    }

    [Test]
    public async Task ConfirmAsync_PresenterTaskCanceled_ReturnsFalseAndLogsWarningAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(Task.FromCanceled<bool>(new CancellationToken(true)));
        sut.Attach(presenter);

        bool result = await sut.ConfirmAsync("標題", "訊息");

        AssertOneWarning(result);
    }

    [Test]
    public async Task ConfirmAsync_AbandonedPresenterTaskFailsLater_DoesNotSurfaceExceptionAsync() {
        TaskCompletionSource<bool> late = new();
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(late.Task);
        IDisposable registration = sut.Attach(presenter);
        Task<bool> pending = sut.ConfirmAsync("標題", "訊息");
        registration.Dispose();

        bool result = await pending.WaitAsync(WaitLimit);
        late.SetException(new InvalidOperationException("late failure"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(late.Task.IsFaulted, Is.True);
        }
    }

    [Test]
    public async Task ConfirmAndShowMessageAsync_NullTitleOrMessage_ThrowsArgumentNullExceptionAsync() {
        using (Assert.EnterMultipleScope()) {
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await sut.ConfirmAsync(null!, "訊息"));
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await sut.ConfirmAsync("標題", null!));
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await sut.ShowMessageAsync(null!, "訊息"));
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await sut.ShowMessageAsync("標題", null!));
            Assert.Throws<ArgumentNullException>(() => sut.Notify(StatusKind.Info, null!));
            Assert.Throws<ArgumentNullException>(() => sut.Attach(null!));
        }
    }

    [Test]
    public async Task ConfirmAsync_TwoRegistrations_DisposingOneOnlyEndsCallBoundToItAsync() {
        TaskCompletionSource<bool> firstAnswer = new();
        TaskCompletionSource<bool> secondAnswer = new();
        IPromptPresenter first = CreatePresenter();
        IPromptPresenter second = CreatePresenter();
        first.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(firstAnswer.Task);
        second.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(secondAnswer.Task);
        IDisposable firstRegistration = sut.Attach(first);
        Task<bool> firstCall = sut.ConfirmAsync("標題", "第一個");
        IDisposable secondRegistration = sut.Attach(second);
        Task<bool> secondCall = sut.ConfirmAsync("標題", "第二個");

        firstRegistration.Dispose();
        bool firstResult = await firstCall.WaitAsync(WaitLimit);
        bool secondStillPending = !secondCall.IsCompleted;
        secondAnswer.SetResult(true);
        bool secondResult = await secondCall.WaitAsync(WaitLimit);
        secondRegistration.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(firstResult, Is.False);
            Assert.That(secondStillPending, Is.True);
            Assert.That(secondResult, Is.True);
        }
    }

    [Test]
    public void Notify_PresenterThrows_DoesNotThrowAndLogsOneWarning() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.When(item => item.ShowSnackbar(Arg.Any<StatusKind>(), Arg.Any<string>()))
            .Throw(new InvalidOperationException("boom"));
        sut.Attach(presenter);

        Assert.DoesNotThrow(() => sut.Notify(StatusKind.Error, "失敗"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
            Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(logger.Entries[0].EventId.Id, Is.EqualTo(2101));
            Assert.That(logger.Entries[0].Exception, Is.InstanceOf<InvalidOperationException>());
        }
    }

    [Test]
    public void Dispose_RegistrationDisposedTwice_DoesNotThrow() {
        IDisposable registration = sut.Attach(CreatePresenter());

        registration.Dispose();

        Assert.DoesNotThrow(registration.Dispose);
    }

    [Test]
    public async Task DetachAll_PendingConfirm_ReturnsFalseAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ConfirmAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(new TaskCompletionSource<bool>().Task);
        sut.Attach(presenter);
        Task<bool> pending = sut.ConfirmAsync("標題", "訊息");

        sut.DetachAll();
        bool result = await pending.WaitAsync(WaitLimit);

        Assert.That(result, Is.False);
    }

    [Test]
    public async Task DetachAll_PendingShowMessage_ReturnsFalseAsync() {
        IPromptPresenter presenter = CreatePresenter();
        presenter.ShowMessageAsync(default!, default!, default!)
            .ReturnsForAnyArgs(new TaskCompletionSource<bool>().Task);
        sut.Attach(presenter);
        Task<bool> pending = sut.ShowMessageAsync("標題", "訊息");

        sut.DetachAll();
        bool result = await pending.WaitAsync(WaitLimit);

        Assert.That(result, Is.False);
    }

    [Test]
    public async Task DetachAll_TwoRegistrations_BothPendingReturnFalseAsync() {
        IPromptPresenter first = CreatePresenter();
        IPromptPresenter second = CreatePresenter();
        first.ConfirmAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(new TaskCompletionSource<bool>().Task);
        second.ConfirmAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(new TaskCompletionSource<bool>().Task);
        sut.Attach(first);
        Task<bool> firstCall = sut.ConfirmAsync("標題", "第一個");
        sut.Attach(second);
        Task<bool> secondCall = sut.ConfirmAsync("標題", "第二個");

        sut.DetachAll();
        bool firstResult = await firstCall.WaitAsync(WaitLimit);
        bool secondResult = await secondCall.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(firstResult, Is.False);
            Assert.That(secondResult, Is.False);
        }
    }

    [Test]
    public void DetachAll_ThenAttach_NewPresenterIsActive() {
        IPromptPresenter oldPresenter = CreatePresenter();
        IPromptPresenter newPresenter = CreatePresenter();
        sut.Attach(oldPresenter);

        sut.DetachAll();
        sut.Attach(newPresenter);
        sut.Notify(StatusKind.Info, "完成");

        using (Assert.EnterMultipleScope()) {
            newPresenter.Received(1).ShowSnackbar(StatusKind.Info, "完成");
            oldPresenter.DidNotReceiveWithAnyArgs().ShowSnackbar(default, default!);
        }
    }

    [Test]
    public void DetachAll_NoRegistrations_DoesNotThrow() {
        Assert.DoesNotThrow(sut.DetachAll);
    }

    [Test]
    public void DetachAll_Twice_DoesNotThrow() {
        sut.Attach(CreatePresenter());

        Assert.DoesNotThrow(() => {
            sut.DetachAll();
            sut.DetachAll();
        });
    }

    [Test]
    public void DetachAll_ThenDisposeOldRegistration_DoesNotAffectNewPresenter() {
        IPromptPresenter newPresenter = CreatePresenter();
        IDisposable oldRegistration = sut.Attach(CreatePresenter());
        sut.DetachAll();
        sut.Attach(newPresenter);

        Assert.DoesNotThrow(oldRegistration.Dispose);
        sut.Notify(StatusKind.Warning, "仍可通知");

        newPresenter.Received(1).ShowSnackbar(StatusKind.Warning, "仍可通知");
    }

    [Test]
    public async Task DetachAll_NoActivePresenter_PromptsReturnFalseAndNotifyDoesNotThrowAsync() {
        sut.Attach(CreatePresenter());
        sut.DetachAll();

        bool confirmed = await sut.ConfirmAsync("標題", "訊息");
        bool messageShown = await sut.ShowMessageAsync("標題", "訊息");

        using (Assert.EnterMultipleScope()) {
            Assert.That(confirmed, Is.False);
            Assert.That(messageShown, Is.False);
            Assert.DoesNotThrow(() => sut.Notify(StatusKind.Info, "略過"));
        }
    }

    private static IPromptPresenter CreatePresenter() {
        return Substitute.For<IPromptPresenter>();
    }

    private void AssertOneWarning(bool result) {
        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
            Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(logger.Entries[0].Exception, Is.Not.Null);
        }
    }
}
