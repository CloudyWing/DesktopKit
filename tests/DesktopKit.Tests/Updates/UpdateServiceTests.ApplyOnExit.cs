using CloudyWing.DesktopKit.Updates;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

public sealed partial class UpdateServiceTests {
    [Test]
    public async Task ApplyOnExitAsync_EnabledAndReady_CallsEngineOnce() {
        options.ApplyUpdateOnExit = true;
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Started));
        engine.Received(1).ApplyOnExit(Arg.Is<UpdateOffer?>(offer => offer != null && offer.Version == "1.2.3"));
    }

    [Test]
    public async Task ApplyOnExitAsync_EnabledAndPendingUpdateFromEarlierRun_CallsEngineOnce() {
        options.ApplyUpdateOnExit = true;
        engine.HasPendingUpdate.Returns(true);
        UpdateService service = CreateService();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Started));
        engine.Received(1).ApplyOnExit(null);
    }

    [Test]
    public async Task ApplyOnExitAsync_Disabled_SkipsWithoutCallingEngine() {
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Skipped));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [Test]
    public async Task ApplyOnExitAsync_NotInstalled_SkipsWithoutCallingEngine() {
        options.ApplyUpdateOnExit = true;
        engine.IsInstalled.Returns(false);
        UpdateService service = CreateService();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Skipped));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [Test]
    public async Task ApplyOnExitAsync_NoDownloadedUpdate_SkipsWithoutCallingEngine() {
        options.ApplyUpdateOnExit = true;
        UpdateService service = CreateService();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Skipped));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [Test]
    public async Task ApplyOnExitAsync_ApplyAlreadyStarted_SkipsWithoutCallingEngine() {
        options.ApplyUpdateOnExit = true;
        UpdateService service = await CreateReadyServiceAsync();
        await service.ApplyAndRestartAsync();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Skipped));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [Test]
    public async Task ApplyOnExitAsync_GateDenies_ReturnsBlockedWithoutCallingEngine() {
        options.ApplyUpdateOnExit = true;
        UpdateService service = await CreateReadyServiceAsync();
        gate.GetAvailability().Returns(new UpdateApplyAvailability { CanApply = false, Reason = "匯出進行中" });

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Blocked));
            Assert.That(result.Reason, Is.EqualTo("匯出進行中"));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [Test]
    public async Task ApplyOnExitAsync_HookFails_ReturnsHookFailedWithoutCallingEngine() {
        options.ApplyUpdateOnExit = true;
        CreateHook(UpdateHookResult.Failure("尚有未儲存的資料"));
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.HookFailed));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [TestCase("https://other.example/")]
    [TestCase("http://insecure.example/")]
    public async Task ApplyOnExitAsync_ReadyAndSourceChanged_ReturnsSourceChangedWithoutCallingEngineAsync(string current) {
        options.ApplyUpdateOnExit = true;
        UpdateService service = await CreateReadyServiceAsync();
        feedProvider.GetCustomFeedUrl().Returns(current);

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.SourceChanged));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [Test]
    public async Task ApplyOnExitAsync_FeedProviderThrows_ReturnsFailedWithoutCallingEngineAsync() {
        options.ApplyUpdateOnExit = true;
        UpdateService service = await CreateReadyServiceAsync();
        feedProvider.GetCustomFeedUrl().Returns(_ => throw new InvalidOperationException("broken"));

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Failed));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [Test]
    public async Task ApplyOnExitAsync_PendingFromEarlierRunAndInvalidSource_SkipsWithoutCallingEngineAsync() {
        options.ApplyUpdateOnExit = true;
        engine.HasPendingUpdate.Returns(true);
        feedProvider.GetCustomFeedUrl().Returns("http://insecure.example/");
        UpdateService service = CreateService();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Skipped));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [Test]
    public async Task ApplyOnExitAsync_SourceChangesDuringHook_ReturnsSourceChangedWithoutCallingEngineAsync() {
        options.ApplyUpdateOnExit = true;
        IUpdateApplyHook hook = Substitute.For<IUpdateApplyHook>();
        hook.BeforeApplyAsync(Arg.Any<CancellationToken>()).Returns(_ => {
            feedProvider.GetCustomFeedUrl().Returns("https://other.example/");
            return ValueTask.FromResult(UpdateHookResult.Success);
        });
        hooks.Add(hook);
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.SourceChanged));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }
}
