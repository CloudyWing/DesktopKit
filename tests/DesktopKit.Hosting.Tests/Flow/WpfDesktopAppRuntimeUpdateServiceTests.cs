using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Updates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class WpfDesktopAppRuntimeUpdateServiceTests {
    private string temporaryDirectory = null!;
    private ListLogger<object> logger = null!;
    private Action<IServiceCollection>? registerUpdateService;
    private DesktopApp app = null!;
    private WpfDesktopAppRuntime runtime = null!;

    [SetUp]
    public void SetUp() {
        temporaryDirectory = HostTestHelpers.CreateTemporaryDirectory();
        logger = new ListLogger<object>();
        registerUpdateService = null;
        app = HostTestHelpers.CreateApp(appOptions => appOptions.ConfigureHost = (builder, _) => {
            builder.Logging.AddProvider(new SingleLoggerProvider(logger));
            registerUpdateService?.Invoke(builder.Services);
        });
        app.TestSupport = HostTestHelpers.Environment(temporaryDirectory);

        // 受測的步驟不存取 Application；真正建立 Application 會在測試程序留下無法移除的 Application.Current。
        runtime = new WpfDesktopAppRuntime((Application)RuntimeHelpers.GetUninitializedObject(typeof(Application)));
    }

    [TearDown]
    public void TearDown() {
        if (runtime.IsHostBuilt) {
            runtime.DisposeHost();
        }

        if (Directory.Exists(temporaryDirectory)) {
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    [Test]
    public void StartUpdateService_ServiceRegistered_StartsService() {
        IUpdateService service = Substitute.For<IUpdateService>();
        registerUpdateService = services => services.AddSingleton(service);
        runtime.BuildHost(app);

        runtime.StartUpdateService();

        service.Received(1).Start();
    }

    [Test]
    public void StartUpdateService_ServiceNotRegistered_DoesNothing() {
        runtime.BuildHost(app);

        using (Assert.EnterMultipleScope()) {
            Assert.That(app.Services.GetService<IUpdateService>(), Is.Null);
            Assert.That(runtime.StartUpdateService, Throws.Nothing);
            Assert.That(logger.Of(LogLevel.Error), Is.Empty);
        }
    }

    [Test]
    public void StartUpdateService_HostNotBuilt_DoesNothing() {
        Assert.That(runtime.StartUpdateService, Throws.Nothing);
    }

    [Test]
    public void StartUpdateService_StartThrows_LogsErrorWithoutThrowing() {
        InvalidOperationException failure = new("boom");
        IUpdateService service = Substitute.For<IUpdateService>();
        service.When(item => item.Start()).Throw(failure);
        registerUpdateService = services => services.AddSingleton(service);
        runtime.BuildHost(app);

        using (Assert.EnterMultipleScope()) {
            Assert.That(runtime.StartUpdateService, Throws.Nothing);
            Assert.That(logger.Of(LogLevel.Error).Select(entry => entry.Exception), Is.EqualTo(new[] { failure }));
        }
    }

    [Test]
    public void StartUpdateService_ResolutionThrows_LogsErrorWithoutThrowing() {
        InvalidOperationException failure = new("boom");
        registerUpdateService = services => services.AddSingleton<IUpdateService>(_ => throw failure);
        runtime.BuildHost(app);

        using (Assert.EnterMultipleScope()) {
            Assert.That(runtime.StartUpdateService, Throws.Nothing);
            Assert.That(logger.Of(LogLevel.Error).Select(entry => entry.Exception), Is.EqualTo(new[] { failure }));
        }
    }

    private sealed class SingleLoggerProvider : ILoggerProvider {
        private readonly ILogger logger;

        public SingleLoggerProvider(ILogger logger) {
            this.logger = logger;
        }

        public ILogger CreateLogger(string categoryName) {
            return categoryName == typeof(DesktopApp).FullName ? logger : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        }

        public void Dispose() {
        }
    }
}
