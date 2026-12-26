using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class BlazorWebViewHostRebuildTests {
    [Test]
    public void RequestRebuild_TwoArgumentOverload_HasSkipDelayBooleanParameter() {
        MethodInfo? twoArguments = typeof(BlazorWebViewHost).GetMethod(
            nameof(BlazorWebViewHost.RequestRebuild),
            [typeof(string), typeof(bool)]
        );
        MethodInfo? oneArgument = typeof(BlazorWebViewHost).GetMethod(
            nameof(BlazorWebViewHost.RequestRebuild),
            [typeof(string)]
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(twoArguments, Is.Not.Null);
            Assert.That(twoArguments!.GetParameters().Select(p => p.Name), Is.EqualTo(new[] { "reason", "skipDelay" }));
            Assert.That(oneArgument, Is.Not.Null);
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    public void RequestRebuild_BlankReason_ThrowsArgumentException(string reason) {
        using BlazorWebViewHost sut = CreateSut();

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentException>(() => sut.RequestRebuild(reason));
            Assert.Throws<ArgumentException>(() => sut.RequestRebuild(reason, true));
        }
    }

    [Test]
    public void RequestRebuild_AfterDispose_DoesNotThrow() {
        BlazorWebViewHost sut = CreateSut();
        sut.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.DoesNotThrow(() => sut.RequestRebuild("a"));
            Assert.DoesNotThrow(() => sut.RequestRebuild("a", true));
        }
    }

    [Test]
    public void Constructor_WithoutFileDropRegistry_DoesNotTouchContainer() {
        Grid container = new();
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();

        using BlazorWebViewHost sut = new(container, services, new WebViewHostOptions { RootComponentType = typeof(FakeRootComponent) });

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsReceivingFileDrop, Is.False);
            Assert.That(container.ReadLocalValue(UIElement.AllowDropProperty), Is.EqualTo(DependencyProperty.UnsetValue));
        }
    }

    [Test]
    public void FileDropTarget_AttachedAndReleased_RestoresContainer() {
        Grid container = new();
        using ServiceProvider services = new ServiceCollection().AddDesktopKitFileDrop().BuildServiceProvider();
        IFileDropRegistry registry = services.GetRequiredService<IFileDropRegistry>();
        using BlazorWebViewHost sut = new(container, services, new WebViewHostOptions { RootComponentType = typeof(FakeRootComponent) });
        object beforeAttach = container.ReadLocalValue(UIElement.AllowDropProperty);

        IDisposable registration = registry.Attach(Substitute.For<IFileDropTarget>());
        bool whileAttached = sut.IsReceivingFileDrop;
        bool allowDropWhileAttached = container.AllowDrop;
        registration.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(beforeAttach, Is.EqualTo(DependencyProperty.UnsetValue));
            Assert.That(whileAttached, Is.True);
            Assert.That(allowDropWhileAttached, Is.True);
            Assert.That(sut.IsReceivingFileDrop, Is.False);
            Assert.That(container.ReadLocalValue(UIElement.AllowDropProperty), Is.EqualTo(DependencyProperty.UnsetValue));
        }
    }

    [Test]
    public void Dispose_WithAttachedFileDropTarget_RestoresExplicitAllowDropValue() {
        Grid container = new() { AllowDrop = false };
        using ServiceProvider services = new ServiceCollection().AddDesktopKitFileDrop().BuildServiceProvider();
        services.GetRequiredService<IFileDropRegistry>().Attach(Substitute.For<IFileDropTarget>());
        BlazorWebViewHost sut = new(container, services, new WebViewHostOptions { RootComponentType = typeof(FakeRootComponent) });

        sut.Dispose();

        Assert.That(container.ReadLocalValue(UIElement.AllowDropProperty), Is.EqualTo(false));
    }

    [Test]
    public void DragOver_FileData_IsHandledAsCopy() {
        using ReceiverFixture fixture = new();
        DragEventArgs args = fixture.Raise(UIElement.PreviewDragOverEvent, FileData(), DragDropEffects.Copy | DragDropEffects.Move);

        using (Assert.EnterMultipleScope()) {
            Assert.That(args.Handled, Is.True);
            Assert.That(args.Effects, Is.EqualTo(DragDropEffects.Copy));
        }
    }

    [Test]
    public void DragOver_SourceDisallowsCopy_HasNoEffect() {
        using ReceiverFixture fixture = new();
        DragEventArgs args = fixture.Raise(UIElement.PreviewDragOverEvent, FileData(), DragDropEffects.Move);

        using (Assert.EnterMultipleScope()) {
            Assert.That(args.Handled, Is.True);
            Assert.That(args.Effects, Is.EqualTo(DragDropEffects.None));
        }
    }

    [Test]
    public void DragOver_NonFileData_IsNotHandled() {
        using ReceiverFixture fixture = new();
        DragEventArgs args = fixture.Raise(
            UIElement.PreviewDragOverEvent,
            new DataObject(DataFormats.UnicodeText, "x"),
            DragDropEffects.Copy
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(args.Handled, Is.False);
            Assert.That(args.Effects, Is.EqualTo(DragDropEffects.None));
        }
    }

    [Test]
    public void DragOver_AlreadyHandledByApp_IsLeftAlone() {
        using ReceiverFixture fixture = new();
        DragEventArgs args = fixture.Create(FileData(), DragDropEffects.Move);
        args.RoutedEvent = UIElement.PreviewDragOverEvent;
        args.Effects = DragDropEffects.Move;
        args.Handled = true;

        fixture.Container.RaiseEvent(args);

        Assert.That(args.Effects, Is.EqualTo(DragDropEffects.Move));
    }

    [Test]
    public void DragOver_AfterTargetsDetached_IsNotHandled() {
        using ReceiverFixture fixture = new();
        fixture.Registry.DetachAll();

        DragEventArgs args = fixture.Raise(UIElement.PreviewDragOverEvent, FileData(), DragDropEffects.Copy);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fixture.Receiver.IsAttached, Is.False);
            Assert.That(args.Handled, Is.False);
        }
    }

    [Test]
    public async Task Drop_FileData_DeliversToHitTargetWithRatioAsync() {
        using ReceiverFixture fixture = new();
        TaskCompletionSource<FileDropData> delivered = new();
        fixture.Target.HitTestAsync(Arg.Any<double>(), Arg.Any<double>()).Returns(Task.FromResult(true));
        fixture.Target.DropAsync(Arg.Do<FileDropData>(data => delivered.TrySetResult(data))).Returns(Task.CompletedTask);

        fixture.Raise(UIElement.PreviewDropEvent, FileData(), DragDropEffects.Copy);
        FileDropData result = await delivered.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Items.Single().Path, Is.EqualTo(@"C:\data\a.txt"));
            await fixture.Target.Received().HitTestAsync(0.25, 0.5).ConfigureAwait(false);
        }
    }

    [Test]
    public async Task Drop_LastHitTestMissed_ReportsNoEffectAndStillDeliversByDropPositionAsync() {
        using ReceiverFixture fixture = new();
        TaskCompletionSource<FileDropData> delivered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        // 只有右半邊命中，仍在執行中的拖曳經過判定不會改變放開位置的結果。
        fixture.Target.HitTestAsync(Arg.Any<double>(), Arg.Any<double>())
            .Returns(call => Task.FromResult(call.ArgAt<double>(0) > 0.5));
        fixture.Target.DropAsync(Arg.Do<FileDropData>(data => delivered.TrySetResult(data))).Returns(Task.CompletedTask);
        DragEventArgs over = fixture.Raise(UIElement.PreviewDragOverEvent, FileData(), DragDropEffects.Copy);
        for (int i = 0; i < 500 && over.Effects != DragDropEffects.None; i++) {
            Thread.Sleep(10);
            over = fixture.Raise(UIElement.PreviewDragOverEvent, FileData(), DragDropEffects.Copy);
        }

        DragEventArgs drop = fixture.Raise(UIElement.PreviewDropEvent, FileData(), DragDropEffects.Copy, new Point(75, 50));
        DragDropEffects reported = drop.Effects;
        FileDropData result = await delivered.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);

        using (Assert.EnterMultipleScope()) {
            Assert.That(over.Effects, Is.EqualTo(DragDropEffects.None));
            Assert.That(reported, Is.EqualTo(DragDropEffects.None));
            Assert.That(result.Items.Single().Path, Is.EqualTo(@"C:\data\a.txt"));
        }
    }

    private static DataObject FileData() {
        return new DataObject(DataFormats.FileDrop, new[] { @"C:\data\a.txt" });
    }

    internal static BlazorWebViewHost CreateSut() {
        WebViewHostOptions options = new() { RootComponentType = typeof(FakeRootComponent) };
        return new BlazorWebViewHost(new Grid(), Substitute.For<IServiceProvider>(), options);
    }

    private sealed class ReceiverFixture : IDisposable {
        private readonly ServiceProvider provider = new ServiceCollection().AddDesktopKitFileDrop().BuildServiceProvider();

        public ReceiverFixture() {
            Registry = provider.GetRequiredService<IFileDropRegistry>();
            Border view = new();
            Container = new Grid();
            Container.Children.Add(view);
            Container.Measure(new Size(100, 100));
            Container.Arrange(new Rect(0, 0, 100, 100));
            Target = Substitute.For<IFileDropTarget>();
            Registry.Attach(Target);
            Receiver = new WebViewFileDropReceiver(Container, () => view, Registry, NullLogger.Instance);
        }

        public Grid Container { get; }

        public IFileDropRegistry Registry { get; }

        public IFileDropTarget Target { get; }

        public WebViewFileDropReceiver Receiver { get; }

        public DragEventArgs Create(IDataObject data, DragDropEffects allowedEffects, Point? position = null) {
            return (DragEventArgs)Activator.CreateInstance(
                typeof(DragEventArgs),
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                [data, DragDropKeyStates.LeftMouseButton, allowedEffects, Container, position ?? new Point(25, 50)],
                null
            )!;
        }

        public DragEventArgs Raise(
            RoutedEvent routedEvent,
            IDataObject data,
            DragDropEffects allowedEffects,
            Point? position = null
        ) {
            DragEventArgs args = Create(data, allowedEffects, position);
            args.RoutedEvent = routedEvent;
            Container.RaiseEvent(args);
            return args;
        }

        public void Dispose() {
            Receiver.Dispose();
            provider.Dispose();
        }
    }
}
