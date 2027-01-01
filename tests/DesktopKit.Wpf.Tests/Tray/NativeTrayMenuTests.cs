using System.Windows.Interop;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Tray;

[TestFixture]
public sealed class NativeTrayMenuTests {
    private nint menu;

    [TearDown]
    public void TearDown() {
        if (menu != 0) {
            MenuReadBack.DestroyMenu(menu);
            menu = 0;
        }
    }

    [Test]
    public void BuildMenu_NoEntries_HasOpenAndExitWithCommandIds() {
        menu = NativeTrayMenu.BuildMenu(TrayMenuLayout.Build(null, null, []));

        using (Assert.EnterMultipleScope()) {
            Assert.That(MenuReadBack.GetMenuItemCount(menu), Is.EqualTo(2));
            Assert.That(MenuReadBack.GetText(menu, 0), Is.EqualTo("開啟"));
            Assert.That(MenuReadBack.GetText(menu, 1), Is.EqualTo("結束"));
            Assert.That(MenuReadBack.GetMenuItemID(menu, 0), Is.EqualTo(1u));
            Assert.That(MenuReadBack.GetMenuItemID(menu, 1), Is.EqualTo(2u));
        }
    }

    [Test]
    public void BuildMenu_WithEntries_ReadsBackTextStateAndCommandIds() {
        TrayMenuEntry[] entries = [
            new TrayMenuItem("Disabled") { IsEnabled = false },
            new TrayMenuItem("Checked") { IsChecked = true },
            new TrayMenuSeparator(),
            new TrayMenuItem("Plain")
        ];

        menu = NativeTrayMenu.BuildMenu(TrayMenuLayout.Build(null, null, entries));

        using (Assert.EnterMultipleScope()) {
            Assert.That(MenuReadBack.GetMenuItemCount(menu), Is.EqualTo(6));
            Assert.That(MenuReadBack.GetText(menu, 1), Is.EqualTo("Disabled"));
            Assert.That(MenuReadBack.GetText(menu, 2), Is.EqualTo("Checked"));
            Assert.That(MenuReadBack.GetText(menu, 4), Is.EqualTo("Plain"));
            Assert.That(State(1) & MenuReadBack.MfGrayed, Is.EqualTo(MenuReadBack.MfGrayed));
            Assert.That(State(2) & MenuReadBack.MfGrayed, Is.EqualTo(0u));
            Assert.That(State(2) & MenuReadBack.MfChecked, Is.EqualTo(MenuReadBack.MfChecked));
            Assert.That(State(4) & (MenuReadBack.MfGrayed | MenuReadBack.MfChecked), Is.EqualTo(0u));
            Assert.That(State(3) & MenuReadBack.MfSeparator, Is.EqualTo(MenuReadBack.MfSeparator));
            Assert.That(MenuReadBack.GetMenuItemID(menu, 1), Is.EqualTo(3u));
            Assert.That(MenuReadBack.GetMenuItemID(menu, 2), Is.EqualTo(4u));
            Assert.That(MenuReadBack.GetMenuItemID(menu, 4), Is.EqualTo(5u));
        }
    }

    [Test]
    public void BuildMenu_HiddenEntry_IsAbsentAndOthersKeepTextAndCommandIds() {
        TrayMenuEntry[] entries = [
            new TrayMenuItem("First"),
            new TrayMenuItem("Hidden") { IsVisible = false },
            new TrayMenuItem("Last")
        ];

        menu = NativeTrayMenu.BuildMenu(TrayMenuLayout.Build(null, null, entries));

        using (Assert.EnterMultipleScope()) {
            Assert.That(MenuReadBack.GetMenuItemCount(menu), Is.EqualTo(4));
            Assert.That(MenuReadBack.GetText(menu, 1), Is.EqualTo("First"));
            Assert.That(MenuReadBack.GetText(menu, 2), Is.EqualTo("Last"));
            Assert.That(MenuReadBack.GetMenuItemID(menu, 1), Is.EqualTo(3u));
            Assert.That(MenuReadBack.GetMenuItemID(menu, 2), Is.EqualTo(4u));
        }
    }

    [Test]
    public void BuildMenu_Submenu_ReadsBackChildren() {
        TrayMenuItem parent = new("Language", [new TrayMenuItem("English") { IsChecked = true }, new TrayMenuItem("中文")]) {
            IsEnabled = false
        };

        menu = NativeTrayMenu.BuildMenu(TrayMenuLayout.Build(null, null, [parent]));

        nint submenu = MenuReadBack.GetSubMenu(menu, 1);
        using (Assert.EnterMultipleScope()) {
            Assert.That(MenuReadBack.GetText(menu, 1), Is.EqualTo("Language"));
            Assert.That(State(1) & MenuReadBack.MfPopup, Is.EqualTo(MenuReadBack.MfPopup));
            Assert.That(State(1) & MenuReadBack.MfGrayed, Is.EqualTo(MenuReadBack.MfGrayed));
            Assert.That(submenu, Is.Not.EqualTo((nint)0));
            Assert.That(MenuReadBack.GetMenuItemCount(submenu), Is.EqualTo(2));
            Assert.That(MenuReadBack.GetText(submenu, 0), Is.EqualTo("English"));
            Assert.That(MenuReadBack.GetText(submenu, 1), Is.EqualTo("中文"));
            Assert.That(MenuReadBack.GetMenuState(submenu, 0, MenuReadBack.MfByPosition) & MenuReadBack.MfChecked, Is.EqualTo(MenuReadBack.MfChecked));
            Assert.That(MenuReadBack.GetMenuItemID(submenu, 0), Is.EqualTo(3u));
            Assert.That(MenuReadBack.GetMenuItemID(submenu, 1), Is.EqualTo(4u));
        }
    }

    [Test]
    public void BuildMenu_AccessKeyText_PassesTextToWindowsUnchanged() {
        menu = NativeTrayMenu.BuildMenu(TrayMenuLayout.Build(null, null, [new TrayMenuItem("&Tools && more")]));

        // GetMenuString 回傳原始文字；存取鍵與 && 的解讀由 Windows 在繪製時處理。
        Assert.That(MenuReadBack.GetText(menu, 1), Is.EqualTo("&Tools && more"));
    }

    [Test]
    public void Dispose_NeverShown_DoesNotThrowAndSecondCallDoesNothing() {
        NativeTrayMenu sut = new();

        Assert.DoesNotThrow(sut.Dispose);
        Assert.DoesNotThrow(sut.Dispose);
    }

    [Test]
    public void ShowMenu_AfterDispose_ThrowsObjectDisposedException() {
        NativeTrayMenu sut = new();
        sut.Dispose();

        Assert.Throws<ObjectDisposedException>(() => sut.ShowMenu(TrayMenuLayout.Build(null, null, [])));
    }

    [Test]
    [Apartment(ApartmentState.STA)]
    public void EnsureOwner_OwnerDestroyedExternally_CreatesNewOwner() {
        using NativeTrayMenu sut = new();
        nint first = sut.EnsureOwner();
        HwndSource.FromHwnd(first).Dispose();

        nint second = sut.EnsureOwner();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.Not.Zero);
            Assert.That(second, Is.Not.Zero);
            Assert.That(HwndSource.FromHwnd(second), Is.Not.Null.And.Property(nameof(HwndSource.IsDisposed)).False);
        }
    }

    [Test]
    [Apartment(ApartmentState.STA)]
    public void EnsureOwner_CalledTwice_ReusesOwner() {
        using NativeTrayMenu sut = new();

        Assert.That(sut.EnsureOwner(), Is.EqualTo(sut.EnsureOwner()));
    }

    private uint State(int position) {
        return MenuReadBack.GetMenuState(menu, (uint)position, MenuReadBack.MfByPosition);
    }
}
