using System.IO;
using System.IO.Pipes;
using System.Runtime.CompilerServices;
using System.Windows;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Wpf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class WpfDesktopAppRuntimeSingleInstanceTests {
    private const string CoordinatorCategory = "CloudyWing.DesktopKit.Wpf.SingleInstanceCoordinator";

    private string temporaryDirectory = null!;
    private RecordingLoggerProvider provider = null!;
    private DesktopApp app = null!;
    private WpfDesktopAppRuntime runtime = null!;
    private SingleInstanceOptions options = null!;

    [SetUp]
    public void SetUp() {
        temporaryDirectory = HostTestHelpers.CreateTemporaryDirectory();
        provider = new RecordingLoggerProvider();
        app = HostTestHelpers.CreateApp(appOptions => appOptions.ConfigureHost = (builder, _) => builder.Logging.AddProvider(provider));
        app.TestSupport = HostTestHelpers.Environment(temporaryDirectory);

        // 受測的兩個步驟不存取 Application；真正建立 Application 會在測試程序留下無法移除的 Application.Current。
        runtime = new WpfDesktopAppRuntime((Application)RuntimeHelpers.GetUninitializedObject(typeof(Application)));
        options = new() {
            AppId = "Test.Host." + Guid.NewGuid().ToString("N"),
            PipeNameFormat = "CloudyWing.DesktopKit.Tests.{AppId}"
        };
    }

    [TearDown]
    public void TearDown() {
        runtime.DisposeSingleInstance();
        if (runtime.IsHostBuilt) {
            runtime.DisposeHost();
        }

        if (Directory.Exists(temporaryDirectory)) {
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    [Test]
    public void BuildHost_PipeServerFailedDuringNegotiation_WarningReachesContainerLogger() {
        using NamedPipeServerStream occupied = new("CloudyWing.DesktopKit.Tests." + options.AppId, PipeDirection.InOut, 1);
        runtime.NegotiateSingleInstance(app, options);

        runtime.BuildHost(app);

        Assert.That(Warnings().Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4202 }));
    }

    [Test]
    public void BuildHost_ActivationHandlerThrowsAfterwards_WarningReachesContainerLogger() {
        // Mutex 只能由建立它的執行緒釋放，因此這裡的測試都維持同步方法。
        runtime.NegotiateSingleInstance(app, options);
        runtime.BuildHost(app);
        app.SingleInstance!.ActivationRequested += (_, _) => throw new InvalidOperationException("boom");

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(second.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
            Assert.That(Warnings().Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4203 }));
        }
    }

    [Test]
    public void BuildHost_ActivationHandlerThrowsBeforehand_WarningReachesContainerLogger() {
        runtime.NegotiateSingleInstance(app, options);
        app.SingleInstance!.ActivationRequested += (_, _) => throw new InvalidOperationException("boom");

        // 通知管道在處理常式返回後才回覆，Create 返回時 4203 已經寫出。
        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(options);
        int warningsBeforeBuild = Warnings().Count;
        runtime.BuildHost(app);

        using (Assert.EnterMultipleScope()) {
            Assert.That(second.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
            Assert.That(warningsBeforeBuild, Is.Zero);
            Assert.That(Warnings().Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4203 }));
        }
    }

    [Test]
    public void BuildHost_TruncatedArgumentsReceivedAfterwards_WarningReachesContainerLogger() {
        runtime.NegotiateSingleInstance(app, options);
        runtime.BuildHost(app);
        bool? isTruncated = null;
        app.SingleInstance!.ActivationRequested += (_, e) => isTruncated = e.IsTruncated;

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(OptionsWithExcessArguments());

        using (Assert.EnterMultipleScope()) {
            Assert.That(second.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
            Assert.That(isTruncated, Is.True);
            Assert.That(Warnings().Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4206 }));
            Assert.That(Warnings().Select(entry => entry.Message), Has.All.Contains("32"));
        }
    }

    [Test]
    public void BuildHost_TruncatedArgumentsReceivedBeforehand_WarningReachesContainerLogger() {
        runtime.NegotiateSingleInstance(app, options);

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(OptionsWithExcessArguments());
        int warningsBeforeBuild = Warnings().Count;
        runtime.BuildHost(app);

        using (Assert.EnterMultipleScope()) {
            Assert.That(second.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
            Assert.That(warningsBeforeBuild, Is.Zero);
            Assert.That(Warnings().Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4206 }));
            Assert.That(Warnings().Select(entry => entry.Message), Has.All.Contains("32"));
        }
    }

    private SingleInstanceOptions OptionsWithExcessArguments() {
        return new SingleInstanceOptions {
            AppId = options.AppId,
            PipeNameFormat = options.PipeNameFormat,
            ActivationArguments = [.. Enumerable.Range(0, 33).Select(index => "a" + index)]
        };
    }

    private IReadOnlyList<ListLogger<object>.LogEntry> Warnings() {
        return provider.Get(CoordinatorCategory).Of(LogLevel.Warning);
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, ListLogger<object>> loggers = new(StringComparer.Ordinal);

        public ILogger CreateLogger(string categoryName) {
            return Get(categoryName);
        }

        public ListLogger<object> Get(string categoryName) {
            return loggers.GetOrAdd(categoryName, _ => new ListLogger<object>());
        }

        public void Dispose() {
        }
    }
}
