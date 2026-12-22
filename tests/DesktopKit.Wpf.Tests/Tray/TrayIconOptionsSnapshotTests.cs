using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Tray;

[TestFixture]
public sealed class TrayIconOptionsSnapshotTests {
    [Test]
    public void Snapshot_AllMembers_CopiesValues() {
        Action opening = () => { };
        TrayIconOptions options = new() {
            ToolTip = "提示",
            IconUri = new Uri("icons/a.ico", UriKind.Relative),
            OpenText = "Show",
            ExitText = "Quit",
            MenuOpening = opening
        };
        TrayMenuItem item = new("A");
        options.MenuItems.Add(item);

        TrayIconOptions snapshot = options.Snapshot();

        using (Assert.EnterMultipleScope()) {
            Assert.That(snapshot, Is.Not.SameAs(options));
            Assert.That(snapshot.ToolTip, Is.EqualTo("提示"));
            Assert.That(snapshot.IconUri, Is.EqualTo(options.IconUri));
            Assert.That(snapshot.OpenText, Is.EqualTo("Show"));
            Assert.That(snapshot.ExitText, Is.EqualTo("Quit"));
            Assert.That((object?)snapshot.MenuOpening, Is.SameAs(opening));
            Assert.That(snapshot.MenuItems, Is.EqualTo(new TrayMenuEntry[] { item }));
        }
    }

    [Test]
    public void Snapshot_ItemsAddedToSourceAfterwards_NotVisibleInSnapshot() {
        TrayIconOptions options = new() { ToolTip = "T" };
        options.MenuItems.Add(new TrayMenuItem("A"));
        TrayIconOptions snapshot = options.Snapshot();

        options.MenuItems.Add(new TrayMenuItem("B"));
        options.MenuItems.RemoveAt(0);

        Assert.That(snapshot.MenuItems, Has.Count.EqualTo(1));
    }

    [Test]
    public void Snapshot_SharedItemTextChanged_VisibleInSnapshot() {
        TrayIconOptions options = new() { ToolTip = "T" };
        TrayMenuItem item = new("A");
        options.MenuItems.Add(item);
        TrayIconOptions snapshot = options.Snapshot();

        item.Text = "B";
        item.IsChecked = true;

        using (Assert.EnterMultipleScope()) {
            Assert.That(snapshot.MenuItems[0], Is.SameAs(item));
            Assert.That(((TrayMenuItem)snapshot.MenuItems[0]).Text, Is.EqualTo("B"));
            Assert.That(((TrayMenuItem)snapshot.MenuItems[0]).IsChecked, Is.True);
        }
    }

    [Test]
    public void Snapshot_NoMenuItems_ReturnsEmptyList() {
        TrayIconOptions options = new() { ToolTip = "T" };

        TrayIconOptions snapshot = options.Snapshot();

        Assert.That(snapshot.MenuItems, Is.Empty);
    }

    [Test]
    public void Snapshot_MenuItemsContainNull_ThrowsArgumentException() {
        TrayIconOptions options = new() { ToolTip = "T" };
        options.MenuItems.Add(new TrayMenuItem("A"));
        options.MenuItems.Add(null!);

        ArgumentException? exception = Assert.Throws<ArgumentException>(() => options.Snapshot());

        Assert.That(exception!.ParamName, Is.EqualTo("options.MenuItems"));
    }
}
