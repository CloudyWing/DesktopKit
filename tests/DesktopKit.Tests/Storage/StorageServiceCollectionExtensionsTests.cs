using System.Text;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class StorageServiceCollectionExtensionsTests {
    private string workDirectory = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public async Task AddDesktopKitStorage_RootOverride_ResolvesWithoutIoAndCreatesDirectoryOnFirstWriteAsync() {
        string path = Path.Combine(workDirectory, "data");
        ServiceCollection services = new();
        services.AddDesktopKitStorage("DesktopKitTests.App", options => options.RootOverride = path);
        using ServiceProvider provider = services.BuildServiceProvider();

        UserDataDirectory directory = provider.GetRequiredService<UserDataDirectory>();
        AtomicFileStore store = provider.GetRequiredService<AtomicFileStore>();
        bool existedAfterResolve = Directory.Exists(path);
        AtomicWriteResult result = await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(directory.FullPath, Is.EqualTo(path));
            Assert.That(existedAfterResolve, Is.False);
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.Exists(Path.Combine(path, "a.json")), Is.True);
            Assert.That(provider.GetRequiredService<AtomicFileStore>(), Is.SameAs(store));
            Assert.That(provider.GetRequiredService<UserDataDirectory>(), Is.SameAs(directory));
        }
    }

    [Test]
    public void AddDesktopKitStorage_AppNameOnly_UsesLocalApplicationDataWithoutCreatingDirectory() {
        ServiceCollection services = new();
        services.AddDesktopKitStorage("DesktopKitTests.NeverCreated");
        using ServiceProvider provider = services.BuildServiceProvider();

        UserDataDirectory directory = provider.GetRequiredService<UserDataDirectory>();
        _ = provider.GetRequiredService<AtomicFileStore>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(
                directory.FullPath,
                Is.EqualTo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopKitTests.NeverCreated.Data"))
            );
            Assert.That(Directory.Exists(directory.FullPath), Is.False);
        }
    }

    [Test]
    public void AddDesktopKitStorage_AppRegisteredOwnStore_DoesNotOverrideIt() {
        AtomicFileStore own = new(Path.Combine(workDirectory, "own"));
        ServiceCollection services = new();
        services.AddSingleton(own);
        services.AddDesktopKitStorage("DesktopKitTests.App", options => options.RootOverride = Path.Combine(workDirectory, "data"));
        using ServiceProvider provider = services.BuildServiceProvider();

        AtomicFileStore resolved = provider.GetRequiredService<AtomicFileStore>();

        Assert.That(resolved, Is.SameAs(own));
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase("a/b")]
    public void AddDesktopKitStorage_InvalidAppName_ThrowsArgumentException(string appName) {
        ServiceCollection services = new();

        Assert.Throws<ArgumentException>(() => services.AddDesktopKitStorage(appName));
    }

    [Test]
    public void AddDesktopKitStorage_NullServices_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => CoreServiceCollectionExtensions.AddDesktopKitStorage(null!, "App"));
    }
}
