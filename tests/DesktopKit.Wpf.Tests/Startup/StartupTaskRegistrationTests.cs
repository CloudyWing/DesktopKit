using global::Windows.ApplicationModel;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
public sealed class StartupTaskRegistrationTests {
    private FakeGateway gateway = null!;
    private StartupTaskRegistration sut = null!;

    [SetUp]
    public void SetUp() {
        gateway = new FakeGateway();
        sut = new StartupTaskRegistration("AppStartup", gateway);
    }

    [TestCase(StartupTaskState.Disabled, StartupRegistrationState.NotRegistered)]
    [TestCase(StartupTaskState.Enabled, StartupRegistrationState.Registered)]
    [TestCase(StartupTaskState.DisabledByUser, StartupRegistrationState.DisabledByUser)]
    [TestCase(StartupTaskState.DisabledByPolicy, StartupRegistrationState.DisabledByPolicy)]
    [TestCase(StartupTaskState.EnabledByPolicy, StartupRegistrationState.EnabledByPolicy)]
    public async Task GetStateAsync_WinRtState_MapsToRegistrationStateAsync(StartupTaskState state, StartupRegistrationState expected) {
        gateway.State = state;

        StartupRegistrationState result = await sut.GetStateAsync();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public async Task GetStateAsync_UnknownWinRtValue_ReturnsUnknownAsync() {
        gateway.State = (StartupTaskState)99;

        Assert.That(await sut.GetStateAsync(), Is.EqualTo(StartupRegistrationState.Unknown));
    }

    [Test]
    public async Task GetStateAsync_GatewayThrows_ReturnsUnknownAsync() {
        gateway.Failure = new InvalidOperationException("no task");

        Assert.That(await sut.GetStateAsync(), Is.EqualTo(StartupRegistrationState.Unknown));
    }

    [Test]
    public async Task EnableAsync_Disabled_RequestsEnableAsync() {
        gateway.State = StartupTaskState.Disabled;
        gateway.StateAfterEnable = StartupTaskState.Enabled;

        StartupRegistrationState result = await sut.EnableAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(StartupRegistrationState.Registered));
            Assert.That(gateway.RequestEnableCount, Is.EqualTo(1));
        }
    }

    [TestCase(StartupTaskState.DisabledByUser, StartupRegistrationState.DisabledByUser)]
    [TestCase(StartupTaskState.DisabledByPolicy, StartupRegistrationState.DisabledByPolicy)]
    public async Task EnableAsync_DisabledByUserOrPolicy_DoesNotRequestEnableAsync(StartupTaskState state, StartupRegistrationState expected) {
        gateway.State = state;

        StartupRegistrationState result = await sut.EnableAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(expected));
            Assert.That(gateway.RequestEnableCount, Is.Zero);
        }
    }

    [Test]
    public async Task DisableAsync_Enabled_DisablesAsync() {
        gateway.State = StartupTaskState.Enabled;
        gateway.StateAfterDisable = StartupTaskState.Disabled;

        StartupRegistrationState result = await sut.DisableAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(StartupRegistrationState.NotRegistered));
            Assert.That(gateway.DisableCount, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task DisableAsync_EnabledByPolicy_DoesNotDisableAsync() {
        gateway.State = StartupTaskState.EnabledByPolicy;

        StartupRegistrationState result = await sut.DisableAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(StartupRegistrationState.EnabledByPolicy));
            Assert.That(gateway.DisableCount, Is.Zero);
        }
    }

    [Test]
    public async Task EnableAsync_GatewayThrows_ReturnsUnknownAsync() {
        gateway.Failure = new InvalidOperationException("no task");

        Assert.That(await sut.EnableAsync(), Is.EqualTo(StartupRegistrationState.Unknown));
    }

    [Test]
    public void Constructor_BlankTaskId_ThrowsArgumentException() {
        Assert.Throws<ArgumentException>(() => new StartupTaskRegistration(" ", gateway));
    }

    private sealed class FakeGateway : IStartupTaskGateway {
        public StartupTaskState State { get; set; }

        public StartupTaskState StateAfterEnable { get; set; }

        public StartupTaskState StateAfterDisable { get; set; }

        public Exception? Failure { get; set; }

        public int RequestEnableCount { get; private set; }

        public int DisableCount { get; private set; }

        public Task<StartupTaskState> GetStateAsync(string taskId) {
            return Failure is null ? Task.FromResult(State) : Task.FromException<StartupTaskState>(Failure);
        }

        public Task<StartupTaskState> RequestEnableAsync(string taskId) {
            RequestEnableCount++;
            return Task.FromResult(StateAfterEnable);
        }

        public Task<StartupTaskState> DisableAsync(string taskId) {
            DisableCount++;
            return Task.FromResult(StateAfterDisable);
        }
    }
}
