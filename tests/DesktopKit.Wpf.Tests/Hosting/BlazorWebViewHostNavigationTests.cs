using System.Windows.Threading;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class BlazorWebViewHostNavigationTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    [Test]
    public void NavigateToAsync_BeforeStart_ThrowsInvalidOperationException() {
        using BlazorWebViewHost sut = BlazorWebViewHostRebuildTests.CreateSut();

        Assert.Throws<InvalidOperationException>(() => sut.NavigateToAsync("claude"));
    }

    [Test]
    public async Task NavigateToAsync_AfterDispose_ReturnsFalseAsync() {
        BlazorWebViewHost sut = BlazorWebViewHostRebuildTests.CreateSut();
        sut.Dispose();

        bool result = await sut.NavigateToAsync("claude");

        Assert.That(result, Is.False);
    }

    [Test]
    public async Task NavigateToAsync_NeverStartedThenDisposed_ReturnsFalseAsync() {
        BlazorWebViewHost sut = BlazorWebViewHostRebuildTests.CreateSut();
        sut.Dispose();

        Task<bool> task = sut.NavigateToAsync("claude");

        using (Assert.EnterMultipleScope()) {
            Assert.That(task.IsCompleted, Is.True);
            Assert.That(await task, Is.False);
        }
    }

    [TestCase("")]
    [TestCase("https://example.com/a")]
    [TestCase("javascript:alert(1)")]
    public void NavigateToAsync_InvalidRoute_ThrowsArgumentExceptionSynchronously(string route) {
        using BlazorWebViewHost sut = BlazorWebViewHostRebuildTests.CreateSut();

        Assert.Throws<ArgumentException>(() => sut.NavigateToAsync(route));
    }

    [Test]
    public async Task RunOnDispatcherAsync_DispatcherShutDown_ReturnsFalseAsync() {
        (Dispatcher dispatcher, Thread thread) = StartDispatcherThread();
        dispatcher.InvokeShutdown();
        thread.Join(WaitLimit);

        bool result = await BlazorWebViewHost.RunOnDispatcherAsync(dispatcher, () => Task.FromResult(true));

        Assert.That(result, Is.False);
    }

    [Test]
    public async Task RunOnDispatcherAsync_LiveDispatcherFromOtherThread_RunsWorkOnDispatcherThreadAsync() {
        (Dispatcher dispatcher, Thread thread) = StartDispatcherThread();
        int workThread = 0;

        bool result;
        try {
            result = await BlazorWebViewHost.RunOnDispatcherAsync(dispatcher, () => {
                workThread = Environment.CurrentManagedThreadId;
                return Task.FromResult(true);
            });
        } finally {
            dispatcher.InvokeShutdown();
            thread.Join(WaitLimit);
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(workThread, Is.EqualTo(thread.ManagedThreadId));
        }
    }

    [Test]
    public async Task RunOnDispatcherAsync_AlreadyOnDispatcherThread_RunsWorkDirectlyAsync() {
        int callerThread = Environment.CurrentManagedThreadId;
        int workThread = 0;

        bool result = await BlazorWebViewHost.RunOnDispatcherAsync(Dispatcher.CurrentDispatcher, () => {
            workThread = Environment.CurrentManagedThreadId;
            return Task.FromResult(true);
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(workThread, Is.EqualTo(callerThread));
        }
    }

    private static (Dispatcher Dispatcher, Thread Thread) StartDispatcherThread() {
        Dispatcher? dispatcher = null;
        using ManualResetEventSlim ready = new();
        Thread thread = new(() => {
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        Assert.That(ready.Wait(WaitLimit), Is.True);
        return (dispatcher!, thread);
    }
}
