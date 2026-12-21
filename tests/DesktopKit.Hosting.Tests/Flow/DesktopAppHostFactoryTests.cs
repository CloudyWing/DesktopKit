using System.IO;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using CloudyWing.DesktopKit.Wpf;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class DesktopAppHostFactoryTests {
    private readonly List<string> temporaryDirectories = [];

    [TearDown]
    public void TearDown() {
        foreach (string directory in temporaryDirectories) {
            if (Directory.Exists(directory)) {
                Directory.Delete(directory, recursive: true);
            }
        }

        temporaryDirectories.Clear();
    }

    [Test]
    public void Build_NoHostedService_RegistersNoLoggerProviders() {
        DesktopApp app = HostTestHelpers.CreateApp();

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        Assert.That(host.Services.GetServices<ILoggerProvider>(), Is.Empty);
    }

    [Test]
    public async Task Build_HostedServiceRegistered_StartsOnStartAndStopsOnStopAsync() {
        RecordingHostedService service = new();
        DesktopApp app = HostTestHelpers.CreateApp(options => options.ConfigureHost = (builder, _) => builder.Services.AddHostedService(_ => service));
        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        await host.StartAsync();
        bool startedAfterStart = service.Started;
        bool stoppedAfterStart = service.Stopped;
        await host.StopAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(startedAfterStart, Is.True);
            Assert.That(stoppedAfterStart, Is.False);
            Assert.That(service.Stopped, Is.True);
        }
    }

    [Test]
    public void Build_UICultureServiceAssigned_RegistersThatInstance() {
        DesktopApp app = HostTestHelpers.CreateApp();
        string directory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        temporaryDirectories.Add(directory);
        UICultureService service = new(new AtomicFileStore(directory), System.Globalization.CultureInfo.GetCultureInfo("zh-TW"));
        app.UICultureService = service;

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        Assert.That(host.Services.GetRequiredService<IUICultureService>(), Is.SameAs(service));
    }

    [Test]
    public void Build_UICultureServiceNotAssigned_DoesNotRegisterService() {
        DesktopApp app = HostTestHelpers.CreateApp();

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        Assert.That(host.Services.GetService<IUICultureService>(), Is.Null);
    }

    [Test]
    public void Build_Always_UsesDesktopHostLifetime() {
        DesktopApp app = HostTestHelpers.CreateApp();

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        Assert.That(host.Services.GetRequiredService<IHostLifetime>(), Is.TypeOf<DesktopHostLifetime>());
    }

    [Test]
    public void Build_Always_ContentRootIsAppBaseDirectory() {
        DesktopApp app = HostTestHelpers.CreateApp();

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        string contentRoot = host.Services.GetRequiredService<IHostEnvironment>().ContentRootPath;
        Assert.That(Path.TrimEndingDirectorySeparator(contentRoot), Is.EqualTo(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)));
    }

    [Test]
    public void Build_Always_RegistersDesktopAppInstance() {
        DesktopApp app = HostTestHelpers.CreateApp();

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        Assert.That(host.Services.GetRequiredService<DesktopApp>(), Is.SameAs(app));
    }

    [Test]
    public void Build_RedirectUnset_UserDataDirectoryUnderLocalAppDataWithStorageAppName() {
        DesktopApp app = HostTestHelpers.CreateApp(options => options.StorageAppName = "Test.Storage");

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Test.Storage.Data");
        Assert.That(host.Services.GetRequiredService<UserDataDirectory>().FullPath, Is.EqualTo(expected));
    }

    [Test]
    public void Build_RedirectSet_UserDataDirectoryIsRedirect() {
        string redirect = CreateTemporaryDirectory();
        DesktopApp app = HostTestHelpers.CreateApp();

        using IHost host = DesktopAppHostFactory.Build(app, HostTestHelpers.Environment(userDataDirectory: redirect));

        Assert.That(host.Services.GetRequiredService<UserDataDirectory>().FullPath, Is.EqualTo(redirect));
    }

    [Test]
    public void Build_RedirectSetAndAppSetsRootOverride_RedirectWins() {
        string redirect = CreateTemporaryDirectory();
        string appRoot = CreateTemporaryDirectory();
        DesktopApp app = HostTestHelpers.CreateApp(options => options.ConfigureDataDirectory = directory => directory.RootOverride = appRoot);

        using IHost host = DesktopAppHostFactory.Build(app, HostTestHelpers.Environment(userDataDirectory: redirect));

        Assert.That(host.Services.GetRequiredService<UserDataDirectory>().FullPath, Is.EqualTo(redirect));
    }

    [Test]
    public void Build_RedirectSetAndAppRegistersUserDataDirectory_RedirectWins() {
        string redirect = CreateTemporaryDirectory();
        string appRoot = CreateTemporaryDirectory();
        DesktopApp app = HostTestHelpers.CreateApp(options => options.ConfigureHost = (builder, _) =>
            builder.Services.AddSingleton(_ => new UserDataDirectory("Other", new UserDataDirectoryOptions { RootOverride = appRoot })));

        using IHost host = DesktopAppHostFactory.Build(app, HostTestHelpers.Environment(userDataDirectory: redirect));

        Assert.That(host.Services.GetRequiredService<UserDataDirectory>().FullPath, Is.EqualTo(redirect));
    }

    [Test]
    public void Build_RedirectUnsetAndAppRegistersUserDataDirectory_AppRegistrationKept() {
        string appRoot = CreateTemporaryDirectory();
        DesktopApp app = HostTestHelpers.CreateApp(options => options.ConfigureHost = (builder, _) =>
            builder.Services.AddSingleton(_ => new UserDataDirectory("Other", new UserDataDirectoryOptions { RootOverride = appRoot })));

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        Assert.That(host.Services.GetRequiredService<UserDataDirectory>().FullPath, Is.EqualTo(appRoot));
    }

    [Test]
    public void Build_AppCallsAddDesktopKitStorage_EntryAppNameKept() {
        DesktopApp app = HostTestHelpers.CreateApp(options => {
            options.StorageAppName = "Entry.Storage";
            options.ConfigureHost = (builder, _) => builder.Services.AddDesktopKitStorage("App.Storage");
        });

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        Assert.That(host.Services.GetRequiredService<UserDataDirectory>().FullPath, Does.EndWith("Entry.Storage.Data"));
    }

    [Test]
    public void Build_AppAlsoCallsAddDesktopKitWpf_BuildsAndResolvesBlazorWebViewServices() {
        DesktopApp app = HostTestHelpers.CreateApp(options => options.ConfigureHost = (builder, _) => builder.Services.AddDesktopKitWpf());

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        using IServiceScope scope = host.Services.CreateScope();
        Assert.That(scope.ServiceProvider.GetService<NavigationManager>(), Is.Not.Null);
    }

    [Test]
    public void Build_ConfigureHostThrows_ExceptionPropagates() {
        DesktopApp app = HostTestHelpers.CreateApp(options => options.ConfigureHost = (_, _) => throw new InvalidOperationException("設定失敗"));

        Assert.Throws<InvalidOperationException>(() => DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled));
    }

    [Test]
    public void Build_Default_IgnoresBackgroundServiceExceptionsAndShutdownTimeoutIsFiveSeconds() {
        DesktopApp app = HostTestHelpers.CreateApp();

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        HostOptions hostOptions = host.Services.GetRequiredService<IOptions<HostOptions>>().Value;
        using (Assert.EnterMultipleScope()) {
            Assert.That(hostOptions.BackgroundServiceExceptionBehavior, Is.EqualTo(BackgroundServiceExceptionBehavior.Ignore));
            Assert.That(hostOptions.ShutdownTimeout, Is.EqualTo(TimeSpan.FromSeconds(5)));
        }
    }

    [Test]
    public void Build_AppConfiguresHostOptions_AppValuesWin() {
        DesktopApp app = HostTestHelpers.CreateApp(options => options.ConfigureHost = (builder, _) => builder.Services.Configure<HostOptions>(hostOptions => {
            hostOptions.ShutdownTimeout = TimeSpan.FromSeconds(20);
            hostOptions.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.StopHost;
        }));

        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);

        HostOptions hostOptions = host.Services.GetRequiredService<IOptions<HostOptions>>().Value;
        using (Assert.EnterMultipleScope()) {
            Assert.That(hostOptions.ShutdownTimeout, Is.EqualTo(TimeSpan.FromSeconds(20)));
            Assert.That(hostOptions.BackgroundServiceExceptionBehavior, Is.EqualTo(BackgroundServiceExceptionBehavior.StopHost));
        }
    }

    [Test]
    public async Task Build_BackgroundServiceThrows_HostKeepsRunningAsync() {
        ThrowingBackgroundService service = new();
        DesktopApp app = HostTestHelpers.CreateApp(options => options.ConfigureHost = (builder, _) => builder.Services.AddHostedService(_ => service));
        using IHost host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);
        IHostApplicationLifetime lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
        TaskCompletionSource stopping = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration registration = lifetime.ApplicationStopping.Register(() => stopping.TrySetResult());

        await host.StartAsync();
        await service.Thrown.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Host 在背景服務的 Task 失敗之後才依 BackgroundServiceExceptionBehavior 處理，等待一段時間讓 StopHost 有機會觸發。
        Task completed = await Task.WhenAny(stopping.Task, Task.Delay(TimeSpan.FromSeconds(1)));
        bool stoppingRequested = completed == stopping.Task;
        await host.StopAsync();

        Assert.That(stoppingRequested, Is.False);
    }

    private string CreateTemporaryDirectory() {
        string path = HostTestHelpers.CreateTemporaryDirectory();
        temporaryDirectories.Add(path);
        return path;
    }

    private sealed class RecordingHostedService : IHostedService {
        public bool Started { get; private set; }

        public bool Stopped { get; private set; }

        public Task StartAsync(CancellationToken cancellationToken) {
            Started = true;
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) {
            Stopped = true;
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingBackgroundService : BackgroundService {
        public TaskCompletionSource Thrown { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
            await Task.Yield();
            Thrown.TrySetResult();
            throw new InvalidOperationException("背景服務失敗");
        }
    }
}
