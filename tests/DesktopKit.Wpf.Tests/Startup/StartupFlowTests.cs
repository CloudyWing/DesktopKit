using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
public sealed class StartupFlowTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    private FakeTimeProvider time = null!;
    private ListLogger<StartupFlowTests> logger = null!;
    private StartupGuardOptions options = null!;
    private List<string> events = null!;
    private List<(string Title, string Message)> shown = null!;
    private List<int> exits = null!;
    private int logCountAtShow;
    private Exception? showFailure;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        logger = new ListLogger<StartupFlowTests>();
        options = new StartupGuardOptions();
        events = [];
        shown = [];
        exits = [];
        logCountAtShow = 0;
        showFailure = null;
    }

    [Test]
    public void Run_StartupSucceeds_ReturnsTrueAndDoesNotShowOrExit() {
        StartupFlow sut = CreateSut();

        bool result = sut.Run(() => { });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(events, Is.Empty);
        }
    }

    [Test]
    public async Task RunAsync_StartupCompletes_ReturnsTrueAndDoesNotShowOrExitAsync() {
        StartupFlow sut = CreateSut();

        bool result = await sut.RunAsync(_ => Task.CompletedTask);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(events, Is.Empty);
        }
    }

    [Test]
    public void Run_StartupThrows_LogsThenShowsFailureMessageThenExitsAndReturnsFalse() {
        StartupFlow sut = CreateSut();

        bool result = sut.Run(() => throw new InvalidOperationException("boom"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(events, Is.EqualTo(new[] { "show", "exit" }));
            Assert.That(logCountAtShow, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error)[0].EventId.Id, Is.EqualTo(4601));
            Assert.That(logger.Of(LogLevel.Error)[0].Exception, Is.TypeOf<InvalidOperationException>());
            Assert.That(shown[0], Is.EqualTo((options.FailureTitle, options.FailureMessage)));
            Assert.That(exits, Is.EqualTo(new[] { options.ExitCode }));
        }
    }

    [Test]
    public async Task RunAsync_StartupThrowsAfterAwait_ShowsFailureMessageAndExitsAsync() {
        StartupFlow sut = CreateSut();

        bool result = await sut.RunAsync(async _ => {
            await Task.Yield();
            throw new InvalidOperationException("boom");
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(shown[0].Message, Is.EqualTo(options.FailureMessage));
            Assert.That(exits, Is.EqualTo(new[] { options.ExitCode }));
        }
    }

    [Test]
    public void Run_CustomTitleMessageAndExitCode_UsesOptionValues() {
        options.FailureTitle = "標題";
        options.FailureMessage = "訊息";
        options.ExitCode = 7;
        StartupFlow sut = CreateSut();

        sut.Run(() => throw new InvalidOperationException("boom"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(shown[0], Is.EqualTo(("標題", "訊息")));
            Assert.That(exits, Is.EqualTo(new[] { 7 }));
        }
    }

    [Test]
    public async Task RunAsync_TimeoutNull_DoesNotTimeOutAfterLongTimeAsync() {
        TaskCompletionSource completion = new();
        StartupFlow sut = CreateSut();

        Task<bool> run = sut.RunAsync(_ => completion.Task);
        time.Advance(TimeSpan.FromHours(1));
        completion.SetResult();
        bool result = await run.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(events, Is.Empty);
        }
    }

    [Test]
    public async Task RunAsync_TimeoutElapsedAndStartupHonorsToken_ShowsTimedOutMessageAndExitsAsync() {
        options.Timeout = TimeSpan.FromSeconds(3);
        StartupFlow sut = CreateSut();

        Task<bool> run = sut.RunAsync(async token => await Task.Delay(Timeout.Infinite, token));
        time.Advance(TimeSpan.FromSeconds(3));
        bool result = await run.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(shown[0], Is.EqualTo((options.FailureTitle, options.TimedOutMessage)));
            Assert.That(exits, Is.EqualTo(new[] { options.ExitCode }));
            Assert.That(logger.Of(LogLevel.Error).Any(entry => entry.EventId.Id == 4602), Is.True);
        }
    }

    [Test]
    public async Task RunAsync_TimeoutElapsedAndStartupIgnoresToken_StillReturnsFalseAndExitsAsync() {
        options.Timeout = TimeSpan.FromSeconds(3);
        TaskCompletionSource never = new();
        StartupFlow sut = CreateSut();

        Task<bool> run = sut.RunAsync(_ => never.Task);
        time.Advance(TimeSpan.FromSeconds(3));
        bool result = await run.WaitAsync(WaitLimit);
        never.SetException(new InvalidOperationException("late failure"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(shown[0].Message, Is.EqualTo(options.TimedOutMessage));
            Assert.That(exits, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task RunAsync_StartupCompletesBeforeTimeout_ReturnsTrueWithoutTimeoutMessageAsync() {
        options.Timeout = TimeSpan.FromSeconds(3);
        TaskCompletionSource completion = new();
        StartupFlow sut = CreateSut();

        Task<bool> run = sut.RunAsync(_ => completion.Task);
        time.Advance(TimeSpan.FromSeconds(2));
        completion.SetResult();
        bool result = await run.WaitAsync(WaitLimit);
        time.Advance(TimeSpan.FromSeconds(10));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(events, Is.Empty);
        }
    }

    [Test]
    public async Task RunAsync_TimeoutElapsed_CancelsTokenPassedToStartupAsync() {
        options.Timeout = TimeSpan.FromSeconds(3);
        CancellationToken captured = default;
        TaskCompletionSource never = new();
        StartupFlow sut = CreateSut();

        Task<bool> run = sut.RunAsync(token => {
            captured = token;
            return never.Task;
        });
        bool cancelledBefore = captured.IsCancellationRequested;
        time.Advance(TimeSpan.FromSeconds(3));
        await run.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(cancelledBefore, Is.False);
            Assert.That(captured.IsCancellationRequested, Is.True);
        }
    }

    [Test]
    public void Run_FailureMessage_DoesNotContainExceptionMessageOrTypeName() {
        StartupFlow sut = CreateSut();

        sut.Run(() => throw new InvalidOperationException("secret-detail"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(shown[0].Message, Does.Not.Contain("secret-detail"));
            Assert.That(shown[0].Message, Does.Not.Contain(nameof(InvalidOperationException)));
            Assert.That(shown[0].Title, Does.Not.Contain("secret-detail"));
        }
    }

    [Test]
    public async Task RunAsync_StartupCancelsItselfWithoutTimeout_IsTreatedAsFailureNotTimeoutAsync() {
        options.Timeout = TimeSpan.FromSeconds(3);
        StartupFlow sut = CreateSut();

        bool result = await sut.RunAsync(_ => Task.FromCanceled(new CancellationToken(true)));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(shown[0].Message, Is.EqualTo(options.FailureMessage));
            Assert.That(logger.Of(LogLevel.Error).All(entry => entry.EventId.Id == 4601), Is.True);
        }
    }

    [Test]
    public async Task RunAsync_StartupThrowsItsOwnTimeoutException_IsTreatedAsFailureNotTimeoutAsync() {
        options.Timeout = TimeSpan.FromSeconds(3);
        StartupFlow sut = CreateSut();

        bool result = await sut.RunAsync(_ => Task.FromException(new TimeoutException("own")));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(shown[0].Message, Is.EqualTo(options.FailureMessage));
            Assert.That(logger.Of(LogLevel.Error).All(entry => entry.EventId.Id == 4601), Is.True);
        }
    }

    [Test]
    public async Task RunAsync_TimeoutElapsedThenAbandonedStartupFaults_IsTimeoutAndFaultObservedAsync() {
        options.Timeout = TimeSpan.FromSeconds(3);
        TaskCompletionSource never = new();
        Task? abandoned = null;
        StartupFlow sut = CreateSut();

        Task<bool> run = sut.RunAsync(_ => abandoned = never.Task);
        time.Advance(TimeSpan.FromSeconds(3));
        bool result = await run.WaitAsync(WaitLimit);
        never.SetException(new InvalidOperationException("late failure"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(shown[0].Message, Is.EqualTo(options.TimedOutMessage));
            Assert.That(logger.Of(LogLevel.Error).Any(entry => entry.EventId.Id == 4602), Is.True);
            Assert.That(abandoned!.IsFaulted, Is.True);
        }
    }

    [Test]
    public async Task RunAsync_SynchronousSegmentConsumesTimeoutAndStartupIgnoresToken_TimesOutWithoutWaitingAnotherTimeoutAsync() {
        options.Timeout = TimeSpan.FromSeconds(3);
        TaskCompletionSource never = new();
        StartupFlow sut = CreateSut();

        Task<bool> run = sut.RunAsync(_ => {
            // 同步段耗盡整個時間上限，委派之後回傳不配合取消的工作。
            time.Advance(TimeSpan.FromSeconds(3));
            return never.Task;
        });
        bool result = await run.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(shown[0].Message, Is.EqualTo(options.TimedOutMessage));
            Assert.That(logger.Of(LogLevel.Error).Any(entry => entry.EventId.Id == 4602), Is.True);
        }
    }

    [Test]
    public void Run_PresenterThrows_StillExitsAndLogsWarning() {
        showFailure = new InvalidOperationException("ui failed");
        StartupFlow sut = CreateSut();

        bool result = sut.Run(() => throw new InvalidOperationException("boom"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(exits, Is.EqualTo(new[] { options.ExitCode }));
            Assert.That(logger.Of(LogLevel.Warning).Any(entry => entry.EventId.Id == 4603), Is.True);
        }
    }

    private StartupFlow CreateSut() {
        return new StartupFlow(
            options,
            (title, message) => {
                logCountAtShow = logger.Entries.Count;
                events.Add("show");
                shown.Add((title, message));
                if (showFailure is not null) {
                    throw showFailure;
                }
            },
            code => {
                events.Add("exit");
                exits.Add(code);
            },
            time,
            logger
        );
    }
}
