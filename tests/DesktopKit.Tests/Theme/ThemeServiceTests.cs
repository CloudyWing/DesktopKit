using CloudyWing.DesktopKit.MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Theme;

[TestFixture]
public sealed class ThemeServiceTests {
    private IThemePreferenceStore store = null!;

    [SetUp]
    public void SetUp() {
        store = Substitute.For<IThemePreferenceStore>();
        store.Load().Returns(ThemeMode.System);
        store.SaveAsync(Arg.Any<ThemeMode>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
    }

    [Test]
    public void Constructor_StoreHasPreference_LoadsItSynchronously() {
        store.Load().Returns(ThemeMode.Dark);

        ThemeService service = new(store);

        Assert.That(service.Mode, Is.EqualTo(ThemeMode.Dark));
    }

    [Test]
    public void Constructor_StoreThrows_UsesSystem() {
        store.Load().Throws(new IOException("broken"));

        ThemeService service = new(store);

        Assert.That(service.Mode, Is.EqualTo(ThemeMode.System));
    }

    [Test]
    public void Constructor_StoreReturnsUndefinedValue_UsesSystem() {
        store.Load().Returns((ThemeMode)42);

        ThemeService service = new(store);

        Assert.That(service.Mode, Is.EqualTo(ThemeMode.System));
    }

    [Test]
    public async Task SetModeAsync_NewMode_SavesOnceAndRaisesChanged() {
        ThemeService service = new(store);
        int changed = 0;
        service.Changed += () => changed++;

        await service.SetModeAsync(ThemeMode.Dark);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.Mode, Is.EqualTo(ThemeMode.Dark));
            Assert.That(changed, Is.EqualTo(1));
            Assert.That(service.SaveErrorMessage, Is.Null);
        }
        await store.Received(1).SaveAsync(ThemeMode.Dark, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SetModeAsync_SameMode_DoesNothing() {
        ThemeService service = new(store);
        int changed = 0;
        service.Changed += () => changed++;

        await service.SetModeAsync(ThemeMode.System);

        Assert.That(changed, Is.EqualTo(0));
        await store.DidNotReceiveWithAnyArgs().SaveAsync(default, default);
    }

    [Test]
    public async Task SetModeAsync_SaveThrows_KeepsModeAndSetsFixedErrorMessage() {
        store.SaveAsync(Arg.Any<ThemeMode>(), Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("access denied to secret path"));
        ThemeService service = new(store);
        int changed = 0;
        service.Changed += () => changed++;

        await service.SetModeAsync(ThemeMode.Light);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.Mode, Is.EqualTo(ThemeMode.Light));
            Assert.That(service.SaveErrorMessage, Is.EqualTo("無法儲存主題設定。"));
            Assert.That(service.SaveErrorMessage, Does.Not.Contain("secret"));
            Assert.That(changed, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task SetModeAsync_SaveSucceedsAfterFailure_ClearsErrorMessageAndRaisesChanged() {
        store.SaveAsync(ThemeMode.Light, Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("fail"));
        ThemeService service = new(store);
        await service.SetModeAsync(ThemeMode.Light);
        List<string?> messagesSeenByListeners = [];
        service.Changed += () => messagesSeenByListeners.Add(service.SaveErrorMessage);

        await service.SetModeAsync(ThemeMode.Dark);

        Assert.That(service.SaveErrorMessage, Is.Null);
        Assert.That(messagesSeenByListeners, Is.EqualTo(new string?[] { "無法儲存主題設定。", null }));
    }

    [Test]
    public async Task SetModeAsync_SaveSucceedsWithoutPreviousError_RaisesChangedOnce() {
        ThemeService service = new(store);
        int changed = 0;
        service.Changed += () => changed++;

        await service.SetModeAsync(ThemeMode.Dark);

        Assert.That(changed, Is.EqualTo(1));
    }
}
