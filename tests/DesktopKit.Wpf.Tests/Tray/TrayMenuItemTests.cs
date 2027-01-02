using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Tray;

[TestFixture]
public sealed class TrayMenuItemTests {
    [Test]
    public void Constructor_TextOnly_UsesDefaults() {
        TrayMenuItem sut = new("A");

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Text, Is.EqualTo("A"));
            Assert.That(sut.IsEnabled, Is.True);
            Assert.That(sut.IsChecked, Is.False);
            Assert.That(sut.Items, Is.Empty);
        }
    }

    [Test]
    public void IsVisible_NewEntries_DefaultsToTrue() {
        TrayMenuEntry[] entries = [
            new TrayMenuItem("A"),
            new TrayMenuItem("P", [new TrayMenuItem("1")]),
            new TrayMenuSeparator()
        ];

        Assert.That(entries.Select(entry => entry.IsVisible), Is.All.True);
    }

    [Test]
    public void Constructor_WithItems_KeepsOrder() {
        TrayMenuItem first = new("1");
        TrayMenuSeparator separator = new();
        TrayMenuItem second = new("2");

        TrayMenuItem sut = new("Parent", [first, separator, second]);

        Assert.That(sut.Items, Is.EqualTo(new TrayMenuEntry[] { first, separator, second }));
    }

    [Test]
    public void Items_CastToList_CannotBeModified() {
        TrayMenuItem sut = new("Parent", [new TrayMenuItem("1")]);

        IList<TrayMenuEntry> list = (IList<TrayMenuEntry>)sut.Items;

        Assert.Throws<NotSupportedException>(() => list[0] = new TrayMenuSeparator());
    }

    [Test]
    public void Constructor_SourceListChangedAfterwards_DoesNotAffectItems() {
        List<TrayMenuEntry> source = [new TrayMenuItem("1")];
        TrayMenuItem sut = new("Parent", source);

        source.Add(new TrayMenuItem("2"));

        Assert.That(sut.Items, Has.Count.EqualTo(1));
    }

    [Test]
    public void RaiseClick_Subscribed_RaisesOnceWithItemAsSender() {
        TrayMenuItem sut = new("A");
        List<object?> senders = [];
        sut.Click += (sender, _) => senders.Add(sender);

        sut.RaiseClick();

        Assert.That(senders, Is.EqualTo(new object[] { sut }));
    }

    [Test]
    public void RaiseClick_NoSubscriber_DoesNotThrow() {
        TrayMenuItem sut = new("A");

        Assert.DoesNotThrow(sut.RaiseClick);
    }

    [TestCase("")]
    [TestCase("  ")]
    [TestCase(null)]
    public void Constructor_BlankText_ThrowsArgumentException(string? text) {
        Assert.Catch<ArgumentException>(() => new TrayMenuItem(text!));
        Assert.Catch<ArgumentException>(() => new TrayMenuItem(text!, []));
    }

    [TestCase("")]
    [TestCase("  ")]
    [TestCase(null)]
    public void Text_SetBlank_ThrowsArgumentExceptionAndKeepsValue(string? value) {
        TrayMenuItem sut = new("A");

        Assert.Catch<ArgumentException>(() => sut.Text = value!);

        Assert.That(sut.Text, Is.EqualTo("A"));
    }

    [Test]
    public void Text_SetValid_UpdatesText() {
        TrayMenuItem sut = new("A");

        sut.Text = "B";

        Assert.That(sut.Text, Is.EqualTo("B"));
    }

    [Test]
    public void Constructor_NullItems_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => new TrayMenuItem("A", null!));
    }

    [Test]
    public void Constructor_ItemsContainNull_ThrowsArgumentException() {
        Assert.Throws<ArgumentException>(() => new TrayMenuItem("A", [new TrayMenuItem("1"), null!]));
    }

    [Test]
    public void Constructor_ItemsContainSubmenuItem_ThrowsArgumentException() {
        TrayMenuItem nested = new("N", [new TrayMenuItem("1")]);

        Assert.Throws<ArgumentException>(() => new TrayMenuItem("A", [nested]));
    }

    [Test]
    public void Constructor_ItemsContainEmptySubmenuItemAndSeparator_Accepts() {
        Assert.DoesNotThrow(() => new TrayMenuItem("A", [new TrayMenuItem("1"), new TrayMenuSeparator()]));
    }
}
