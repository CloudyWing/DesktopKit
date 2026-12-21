using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Wpf.Tests.Support;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class BlazorWebViewHostDeferredAttachTests {
    [OneTimeSetUp]
    public void OneTimeSetUp() {
        // BlazorWebView 的建構需要 Application.Current。
        _ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
    }

    [Test]
    public void Start_WindowFirstShownMinimized_DefersWebViewAttach() {
        Grid container = new();
        Window window = new() { Content = container, ShowActivated = false, ShowInTaskbar = false, WindowState = WindowState.Minimized };
        using BlazorWebViewHost sut = CreateSut(container);
        sut.Start();
        int childrenBeforeShow = container.Children.Count;

        window.Show();
        Flush(window);
        int childrenWhileMinimized = container.Children.Count;
        bool loadedWhileMinimized = childrenWhileMinimized > 0 && ((FrameworkElement)container.Children[0]).IsLoaded;
        window.Close();

        using (Assert.EnterMultipleScope()) {
            Assert.That(childrenBeforeShow, Is.EqualTo(1));
            Assert.That(childrenWhileMinimized, Is.Zero);
            Assert.That(loadedWhileMinimized, Is.False);
        }
    }

    [Test]
    public void Start_WindowLeavesMinimizedAfterDeferral_AttachesWebViewAgain() {
        UnmeasuredPanel container = new();
        Window window = new() { Content = container, ShowActivated = false, ShowInTaskbar = false, WindowState = WindowState.Minimized };
        using BlazorWebViewHost sut = CreateSut(container);
        sut.Start();
        window.Show();
        Flush(window);
        int childrenWhileMinimized = container.Children.Count;

        // 容器不測量子項，且還原後不執行訊息迴圈，使重新加入的控制項不會套用範本與載入而啟動真實的 WebView2。
        window.WindowState = WindowState.Normal;
        int childrenAfterRestore = container.Children.Count;
        container.Children.Clear();
        window.Close();

        using (Assert.EnterMultipleScope()) {
            Assert.That(childrenWhileMinimized, Is.Zero);
            Assert.That(childrenAfterRestore, Is.EqualTo(1));
        }
    }

    [Test]
    public void RequestRebuild_WhileDeferred_DiscardsRequestWithoutRebuilding() {
        Grid container = new();
        Window window = new() { Content = container, ShowActivated = false, ShowInTaskbar = false, WindowState = WindowState.Minimized };
        ListLogger<BlazorWebViewHost> logger = new();
        using BlazorWebViewHost sut = CreateSut(container, logger);
        sut.Start();
        window.Show();
        Flush(window);

        sut.RequestRebuild("test", true);
        for (int i = 0; i < 100 && !logger.Entries.Any(entry => entry.EventId.Id == RebuildDiscardedEventId); i++) {
            Flush(window);
            Thread.Sleep(10);
        }

        int childrenAfterRequest = container.Children.Count;
        window.Close();

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Entries.Any(entry => entry.EventId.Id == RebuildDiscardedEventId), Is.True);
            Assert.That(logger.Entries.Any(entry => entry.EventId.Id == RebuildStartedEventId), Is.False);
            Assert.That(childrenAfterRequest, Is.Zero);
        }
    }

    [Test]
    public void RequestRebuild_WindowMinimizedAfterShown_PostponesUntilWindowLeavesMinimized() {
        UnmeasuredPanel container = new();
        Window window = new() { Content = container, ShowActivated = false, ShowInTaskbar = false };
        ListLogger<BlazorWebViewHost> logger = new();
        using BlazorWebViewHost sut = CreateSut(container, logger, TimeSpan.FromMilliseconds(20));
        sut.Start();
        window.Show();
        Flush(window);
        window.WindowState = WindowState.Minimized;

        sut.RequestRebuild("test", true);
        PumpFor(window, TimeSpan.FromMilliseconds(300));
        bool startedWhileMinimized = logger.Entries.Any(entry => entry.EventId.Id == RebuildStartedEventId);
        bool discardedWhileMinimized = logger.Entries.Any(entry => entry.EventId.Id == RebuildDiscardedEventId);

        window.WindowState = WindowState.Normal;
        for (int i = 0; i < 200 && !logger.Entries.Any(entry => entry.EventId.Id == RebuildStartedEventId); i++) {
            Flush(window);
            Thread.Sleep(10);
        }

        bool startedAfterRestore = logger.Entries.Any(entry => entry.EventId.Id == RebuildStartedEventId);
        window.Close();
        container.Children.Clear();

        using (Assert.EnterMultipleScope()) {
            Assert.That(startedWhileMinimized, Is.False);
            Assert.That(discardedWhileMinimized, Is.False);
            Assert.That(startedAfterRestore, Is.True);
        }
    }

    [Test]
    public void Start_WindowMinimizedAfterShown_DefersWebViewAttachUntilWindowLeavesMinimized() {
        // 容器不測量子項，且還原後不執行訊息迴圈，使重新加入的控制項不會套用範本與載入而啟動真實的 WebView2。
        UnmeasuredPanel container = new();
        Window window = new() { Content = container, ShowActivated = false, ShowInTaskbar = false };
        ListLogger<BlazorWebViewHost> logger = new();
        using BlazorWebViewHost sut = CreateSut(container, logger);
        window.Show();
        Flush(window);
        window.WindowState = WindowState.Minimized;
        Flush(window);
        bool isVisibleWhileMinimized = window.IsVisible;

        sut.Start();
        Flush(window);
        int childrenWhileMinimized = container.Children.Count;
        bool deferredLogged = logger.Entries.Any(entry => entry.EventId.Id == AttachDeferredEventId);

        window.WindowState = WindowState.Normal;
        int childrenAfterRestore = container.Children.Count;
        container.Children.Clear();
        window.Close();

        using (Assert.EnterMultipleScope()) {
            Assert.That(isVisibleWhileMinimized, Is.True);
            Assert.That(childrenWhileMinimized, Is.Zero);
            Assert.That(deferredLogged, Is.True);
            Assert.That(childrenAfterRestore, Is.EqualTo(1));
        }
    }

    [Test]
    public void Start_WindowMinimizedAfterShownThenClosed_DisposeDoesNotThrow() {
        Grid container = new();
        Window window = new() { Content = container, ShowActivated = false, ShowInTaskbar = false };
        BlazorWebViewHost sut = CreateSut(container);
        window.Show();
        Flush(window);
        window.WindowState = WindowState.Minimized;
        sut.Start();
        Flush(window);

        window.Close();

        Assert.That(sut.Dispose, Throws.Nothing);
    }

    [Test]
    public void Start_WindowClosedWhileDeferred_DisposeDoesNotThrow() {
        Grid container = new();
        Window window = new() { Content = container, ShowActivated = false, ShowInTaskbar = false, WindowState = WindowState.Minimized };
        BlazorWebViewHost sut = CreateSut(container);
        sut.Start();
        window.Show();
        Flush(window);

        window.Close();

        Assert.That(sut.Dispose, Throws.Nothing);
    }

    private const int AttachDeferredEventId = 4011;
    private const int RebuildStartedEventId = 4103;
    private const int RebuildDiscardedEventId = 4104;

    private static void Flush(Window window) {
        window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, () => { });
    }

    private static void PumpFor(Window window, TimeSpan duration) {
        DateTime end = DateTime.UtcNow + duration;
        while (DateTime.UtcNow < end) {
            Flush(window);
            Thread.Sleep(10);
        }
    }

    private static BlazorWebViewHost CreateSut(
        Panel container,
        ILogger<BlazorWebViewHost>? logger = null,
        TimeSpan? busyRecheckDelay = null
    ) {
        WebViewHostOptions options = new() { RootComponentType = typeof(FakeRootComponent) };
        if (busyRecheckDelay is not null) {
            options.Recovery.BusyRecheckDelay = busyRecheckDelay.Value;
        }

        return new BlazorWebViewHost(container, Substitute.For<IServiceProvider>(), options, logger);
    }

    private sealed class UnmeasuredPanel : Panel {
    }
}
