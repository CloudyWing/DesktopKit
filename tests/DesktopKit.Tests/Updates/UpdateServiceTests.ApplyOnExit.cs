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
}
