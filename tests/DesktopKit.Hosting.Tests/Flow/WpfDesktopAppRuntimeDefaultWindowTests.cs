using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class WpfDesktopAppRuntimeDefaultWindowTests {
    private string temporaryDirectory = null!;
    private ListLogger<object> logger = null!;
    private WpfDesktopAppRuntime runtime = null!;

    [SetUp]
    public void SetUp() {
        temporaryDirectory = HostTestHelpers.CreateTemporaryDirectory();
        logger = new ListLogger<object>();

        // 受測的方法不存取 Application；真正建立 Application 會在測試程序留下無法移除的 Application.Current。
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
    public void MainWindowStepOptions_Defaults_KeepWpfIconAndStartupLocation() {
        MainWindowStepOptions options = HostTestHelpers.CreateApp().Options.MainWindow;

        using (Assert.EnterMultipleScope()) {
            Assert.That(options.IconUri, Is.Null);
            Assert.That(options.StartupLocation, Is.EqualTo(WindowStartupLocation.Manual));
        }
    }

    [Test]
    public void CreateDefaultWindow_DefaultOptions_MatchesPlainWindowIconAndStartupLocation() {
        DesktopApp app = CreateApp();
        Window plain = new();

        Window result = runtime.CreateDefaultWindow(app);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Icon, Is.Null);
            Assert.That(result.WindowStartupLocation, Is.EqualTo(plain.WindowStartupLocation));
            Assert.That(logger.Of(LogLevel.Warning), Is.Empty);
        }
    }

    [TestCase(WindowStartupLocation.CenterScreen)]
    [TestCase(WindowStartupLocation.CenterOwner)]
    public void CreateDefaultWindow_StartupLocationSet_AppliesIt(WindowStartupLocation location) {
        DesktopApp app = CreateApp(options => options.MainWindow.StartupLocation = location);

        Window result = runtime.CreateDefaultWindow(app);

        Assert.That(result.WindowStartupLocation, Is.EqualTo(location));
    }

    [Test]
    public void CreateDefaultWindow_MultiSizeIcon_KeepsAllFrames() {
        string path = CreateIconFile(16, 32, 48);
        DesktopApp app = CreateApp(options => options.MainWindow.IconUri = new Uri(path));

        Window result = runtime.CreateDefaultWindow(app);
        File.Delete(path);

        BitmapFrame icon = (BitmapFrame)result.Icon;
        using (Assert.EnterMultipleScope()) {
            Assert.That(icon.Decoder.Frames.Select(frame => frame.PixelWidth), Is.EquivalentTo(new[] { 16, 32, 48 }));
            Assert.That(logger.Of(LogLevel.Warning), Is.Empty);
        }
    }

    [TestCase("missing.ico", null)]
    [TestCase("broken.ico", "not an image")]
    public void CreateDefaultWindow_IconCannotBeLoaded_LogsWarningAndReturnsWindow(string fileName, string? content) {
        string path = Path.Combine(temporaryDirectory, fileName);
        if (content is not null) {
            File.WriteAllText(path, content);
        }

        DesktopApp app = CreateApp(options => options.MainWindow.IconUri = new Uri(path));

        Window result = runtime.CreateDefaultWindow(app);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Icon, Is.Null);
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.Exception is not null), Is.EqualTo(1));
        }
    }

    [TestCase("/Assets/app.ico", "pack://application:,,,/Assets/app.ico")]
    [TestCase("Assets/app.ico", "pack://application:,,,/Assets/app.ico")]
    [TestCase("/MyApp;component/app.ico", "pack://application:,,,/MyApp;component/app.ico")]
    public void ResolveIconUri_RelativeUri_ResolvesAgainstApplicationResources(string relative, string expected) {
        // 註冊 pack 配置；真正的 App 由 Application 完成。
        _ = System.IO.Packaging.PackUriHelper.UriSchemePack;

        Uri result = WpfDesktopAppRuntime.ResolveIconUri(new Uri(relative, UriKind.Relative));

        Assert.That(result, Is.EqualTo(new Uri(expected)));
    }

    private DesktopApp CreateApp(Action<DesktopAppOptions>? configure = null) {
        DesktopApp app = HostTestHelpers.CreateApp(options => {
            options.ConfigureHost = (builder, _) => builder.Logging.AddProvider(new SingleLoggerProvider(logger));
            configure?.Invoke(options);
        });
        app.TestSupport = HostTestHelpers.Environment(temporaryDirectory);

        // 記錄器在建立服務容器之後才接上。
        runtime.BuildHost(app);
        return app;
    }

    // 每個尺寸以 PNG 存成一個圖示項目。
    private string CreateIconFile(params int[] sizes) {
        byte[][] images = [.. sizes.Select(CreatePng)];
        string path = Path.Combine(temporaryDirectory, "multi.ico");
        using BinaryWriter writer = new(File.Create(path));
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)sizes.Length);

        int offset = 6 + (16 * sizes.Length);
        for (int index = 0; index < sizes.Length; index++) {
            writer.Write((byte)sizes[index]);
            writer.Write((byte)sizes[index]);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(images[index].Length);
            writer.Write(offset);
            offset += images[index].Length;
        }

        foreach (byte[] image in images) {
            writer.Write(image);
        }

        return path;
    }

    private static byte[] CreatePng(int size) {
        byte[] pixels = new byte[size * size * 4];
        Array.Fill(pixels, byte.MaxValue);
        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4)));
        using MemoryStream stream = new();
        encoder.Save(stream);
        return stream.ToArray();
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
