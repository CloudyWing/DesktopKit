using System.IO;
using System.Windows;
using System.Windows.Interop;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Placement;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class WindowPlacementTrackerTests {
    private static readonly MonitorInfo Primary = new(new PixelRect(0, 0, 1920, 1040), 96);

    private string root = null!;
    private AtomicFileStore store = null!;

    [SetUp]
    public void SetUp() {
        root = Path.Combine(Path.GetTempPath(), "DesktopKitTrackerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        store = new AtomicFileStore(new UserDataDirectory("TrackerTests", new UserDataDirectoryOptions { RootOverride = root }));
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(root, true);
    }

    [Test]
    public async Task AttachAsync_NotOnUiThread_ThrowsInvalidOperationExceptionAsync() {
        Window window = new();

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await Task.Run(() => WindowPlacementTracker.AttachAsync(window, store))
        );
    }

    [Test]
    public async Task AttachAsync_NoSavedFile_DoesNotChangeWindowStartupLocationAsync() {
        Window window = new() { WindowStartupLocation = WindowStartupLocation.CenterScreen };

        using WindowPlacementTracker tracker = await WindowPlacementTracker.AttachAsync(window, store);

        Assert.That(window.WindowStartupLocation, Is.EqualTo(WindowStartupLocation.CenterScreen));
    }

    [Test]
    public async Task Dispose_CalledTwice_DoesNotThrowAsync() {
        Window window = new();
        WindowPlacementTracker tracker = await WindowPlacementTracker.AttachAsync(window, store);

        tracker.Dispose();

        Assert.That(() => tracker.Dispose(), Throws.Nothing);
    }

    [Test]
    public async Task AttachAsync_CustomFileNameAndStore_LoadsFromThatFileAsync() {
        JsonSettingsStore<WindowPlacementSettings> seed = new(
            store,
            "custom.json",
            () => new WindowPlacementSettings(),
            new JsonSettingsStoreOptions<WindowPlacementSettings> { Versioning = new JsonSettingsVersioning(1) }
        );
        await seed.SaveAsync(new WindowPlacementSettings { Left = 120, Top = 140, Width = 640, Height = 480, Dpi = 96 }, null);
        Window window = new() { WindowStartupLocation = WindowStartupLocation.CenterScreen };
        new WindowInteropHelper(window).EnsureHandle();

        using WindowPlacementTracker tracker = await WindowPlacementTracker.AttachAsync(
            window,
            store,
            new WindowPlacementOptions { FileName = "custom.json" },
            null,
            new FakeTimeProvider(),
            _ => Primary,
            CancellationToken.None
        );
        NativeMethods.GetWindowRect(new WindowInteropHelper(window).Handle, out NativeMethods.NativeRect rect);

        using (Assert.EnterMultipleScope()) {
            Assert.That(window.WindowStartupLocation, Is.EqualTo(WindowStartupLocation.Manual));
            Assert.That((rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top), Is.EqualTo((120, 140, 640, 480)));
        }

        window.Close();
    }

    [Test]
    public async Task AttachAsync_BeforeFirstShow_RestoresSavedBoundsAndDoesNotOverwriteFileAsync() {
        const string fileName = "first-show.json";
        JsonSettingsStore<WindowPlacementSettings> seed = new(
            store,
            fileName,
            () => new WindowPlacementSettings(),
            new JsonSettingsStoreOptions<WindowPlacementSettings> { Versioning = new JsonSettingsVersioning(1) }
        );
        await seed.SaveAsync(new WindowPlacementSettings { Left = 120, Top = 140, Width = 640, Height = 480, Dpi = 96 }, null);
        Window window = new() {
            Width = 400,
            Height = 300,
            ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };

        // WPF 在第一次顯示建立視窗時，會在 SourceInitialized 之前就引發位置與大小事件，內容是預設位置，不可蓋掉載入的記憶值。
        WindowPlacementTracker tracker = await WindowPlacementTracker.AttachAsync(
            window,
            store,
            new WindowPlacementOptions { FileName = fileName },
            null,
            new FakeTimeProvider(),
            _ => Primary,
            CancellationToken.None
        );
        WindowStartupLocation locationBeforeShow = window.WindowStartupLocation;
        window.Show();
        NativeMethods.GetWindowRect(new WindowInteropHelper(window).Handle, out NativeMethods.NativeRect rect);
        tracker.Dispose();
        window.Close();
        WindowPlacementSettings saved = (await seed.LoadAsync()).Value!;

        using (Assert.EnterMultipleScope()) {
            Assert.That(locationBeforeShow, Is.EqualTo(WindowStartupLocation.CenterScreen));
            Assert.That(window.WindowStartupLocation, Is.EqualTo(WindowStartupLocation.Manual));
            Assert.That((rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top), Is.EqualTo((120, 140, 640, 480)));
            Assert.That((saved.Left, saved.Top, saved.Width, saved.Height), Is.EqualTo((120, 140, 640, 480)));
        }
    }

    [Test]
    public async Task AttachAsync_FirstShownMinimized_AppliesSavedBoundsOnFirstRestoreAndKeepsFileAsync() {
        const string fileName = "minimized.json";
        JsonSettingsStore<WindowPlacementSettings> seed = new(
            store,
            fileName,
            () => new WindowPlacementSettings(),
            new JsonSettingsStoreOptions<WindowPlacementSettings> { Versioning = new JsonSettingsVersioning(1) }
        );
        await seed.SaveAsync(new WindowPlacementSettings { Left = 120, Top = 140, Width = 640, Height = 480, Dpi = 96 }, null);
        Window window = new() {
            Width = 400,
            Height = 300,
            ShowActivated = false,
            WindowState = WindowState.Minimized,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        WindowPlacementTracker tracker = await WindowPlacementTracker.AttachAsync(
            window,
            store,
            new WindowPlacementOptions { FileName = fileName },
            null,
            new FakeTimeProvider(),
            _ => Primary,
            CancellationToken.None
        );

        window.Show();
        window.WindowState = WindowState.Normal;
        NativeMethods.GetWindowRect(new WindowInteropHelper(window).Handle, out NativeMethods.NativeRect rect);
        tracker.Dispose();
        window.Close();
        WindowPlacementSettings saved = (await seed.LoadAsync()).Value!;

        using (Assert.EnterMultipleScope()) {
            Assert.That((rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top), Is.EqualTo((120, 140, 640, 480)));
            Assert.That((saved.Left, saved.Top, saved.Width, saved.Height), Is.EqualTo((120, 140, 640, 480)));
        }
    }

    [Test]
    public async Task AttachAsync_NoSavedFileFirstShownMinimized_CentersOnWorkAreaOnFirstRestoreAsync() {
        MonitorInfo workArea = new(new PixelRect(100, 50, 1600, 900), 96);
        Window window = new() {
            Width = 400,
            Height = 300,
            ShowActivated = false,
            WindowState = WindowState.Minimized,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        WindowPlacementTracker tracker = await WindowPlacementTracker.AttachAsync(
            window,
            store,
            null,
            null,
            new FakeTimeProvider(),
            _ => workArea,
            CancellationToken.None
        );

        window.Show();
        window.WindowState = WindowState.Normal;
        NativeMethods.GetWindowRect(new WindowInteropHelper(window).Handle, out NativeMethods.NativeRect rect);
        tracker.Dispose();
        window.Close();

        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        using (Assert.EnterMultipleScope()) {
            Assert.That(rect.Left, Is.EqualTo(workArea.WorkArea.X + ((workArea.WorkArea.Width - width) / 2)));
            Assert.That(rect.Top, Is.EqualTo(workArea.WorkArea.Y + ((workArea.WorkArea.Height - height) / 2)));
        }
    }

    [Test]
    public async Task AttachAsync_SavedPositionOnNoScreenFirstShownMinimized_CentersOnWorkAreaOnFirstRestoreAsync() {
        const string fileName = "offscreen.json";
        MonitorInfo workArea = new(new PixelRect(100, 50, 1600, 900), 96);
        JsonSettingsStore<WindowPlacementSettings> seed = new(
            store,
            fileName,
            () => new WindowPlacementSettings(),
            new JsonSettingsStoreOptions<WindowPlacementSettings> { Versioning = new JsonSettingsVersioning(1) }
        );
        await seed.SaveAsync(new WindowPlacementSettings { Left = 40000, Top = 40000, Width = 640, Height = 480, Dpi = 96 }, null);
        Window window = new() {
            Width = 400,
            Height = 300,
            ShowActivated = false,
            WindowState = WindowState.Minimized,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        WindowPlacementTracker tracker = await WindowPlacementTracker.AttachAsync(
            window,
            store,
            new WindowPlacementOptions { FileName = fileName },
            null,
            new FakeTimeProvider(),
            rect => rect.X >= 30000 ? null : workArea,
            CancellationToken.None
        );

        window.Show();
        window.WindowState = WindowState.Normal;
        NativeMethods.GetWindowRect(new WindowInteropHelper(window).Handle, out NativeMethods.NativeRect rect);
        tracker.Dispose();
        window.Close();

        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        using (Assert.EnterMultipleScope()) {
            Assert.That(rect.Left, Is.EqualTo(workArea.WorkArea.X + ((workArea.WorkArea.Width - width) / 2)));
            Assert.That(rect.Top, Is.EqualTo(workArea.WorkArea.Y + ((workArea.WorkArea.Height - height) / 2)));
        }
    }

    [Test]
    public async Task AttachAsync_NoSavedFileFirstShownMinimizedWithDeclaredPosition_KeepsDeclaredPositionOnRestoreAsync() {
        MonitorInfo workArea = new(new PixelRect(100, 50, 1600, 900), 96);
        Window window = new() {
            Width = 400,
            Height = 300,
            Left = 300,
            Top = 200,
            ShowActivated = false,
            WindowState = WindowState.Minimized,
            WindowStartupLocation = WindowStartupLocation.Manual
        };
        WindowPlacementTracker tracker = await WindowPlacementTracker.AttachAsync(
            window,
            store,
            null,
            null,
            new FakeTimeProvider(),
            _ => workArea,
            CancellationToken.None
        );

        window.Show();
        window.WindowState = WindowState.Normal;
        NativeMethods.GetWindowRect(new WindowInteropHelper(window).Handle, out NativeMethods.NativeRect rect);
        tracker.Dispose();
        window.Close();

        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        using (Assert.EnterMultipleScope()) {
            Assert.That(rect.Left, Is.Not.EqualTo(workArea.WorkArea.X + ((workArea.WorkArea.Width - width) / 2)));
            Assert.That(rect.Top, Is.Not.EqualTo(workArea.WorkArea.Y + ((workArea.WorkArea.Height - height) / 2)));
        }
    }

    [TestCase("", 1000)]
    [TestCase("   ", 1000)]
    [TestCase(@"C:\abs\window.json", 1000)]
    [TestCase("window.json", -1000)]
    public void Options_InvalidValues_Throw(string fileName, int saveDelayMilliseconds) {
        WindowPlacementOptions options = new() { FileName = fileName, SaveDelay = TimeSpan.FromMilliseconds(saveDelayMilliseconds) };

        Assert.That(options.Validate, Throws.InstanceOf<ArgumentException>());
    }

    [TestCase(4294967295d)]
    [TestCase(1e14)]
    public void Options_SaveDelayAboveTimerLimit_ThrowsArgumentOutOfRangeException(double milliseconds) {
        WindowPlacementOptions options = new() { SaveDelay = TimeSpan.FromMilliseconds(milliseconds) };

        Assert.That(options.Validate, Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Options_SaveDelayAtTimerLimit_DoesNotThrow() {
        WindowPlacementOptions options = new() { SaveDelay = TimeSpan.FromMilliseconds(uint.MaxValue - 1d) };

        Assert.That(options.Validate, Throws.Nothing);
    }

    [Test]
    public void Options_Default_FileNameIsWindowJson() {
        Assert.That(new WindowPlacementOptions().FileName, Is.EqualTo("window.json"));
    }
}
