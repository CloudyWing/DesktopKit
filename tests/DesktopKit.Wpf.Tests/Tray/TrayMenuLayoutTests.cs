using System.Globalization;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Tray;

[TestFixture]
public sealed class TrayMenuLayoutTests {
    [Test]
    public void Build_NoEntries_HasOnlyOpenAndExit() {
        TrayMenuLayout sut = TrayMenuLayout.Build(null, null, []);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Nodes.Select(node => node.Text), Is.EqualTo(new[] { "開啟", "結束" }));
            Assert.That(sut.Nodes.Select(node => node.CommandId), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(sut.Nodes.Select(node => node.Kind), Is.All.EqualTo(TrayMenuNodeKind.Command));
            Assert.That(sut.Nodes.Select(node => node.IsEnabled), Is.All.True);
            Assert.That(sut.Nodes.Select(node => node.IsChecked), Is.All.False);
        }
    }

    [Test]
    public void Build_WithEntries_KeepsOpenFirstExitLastAndOrderInBetween() {
        TrayMenuEntry[] entries = [new TrayMenuItem("A"), new TrayMenuSeparator(), new TrayMenuItem("B")];

        TrayMenuLayout sut = TrayMenuLayout.Build(null, null, entries);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Nodes.Select(node => node.Text), Is.EqualTo(new[] { "開啟", "A", "", "B", "結束" }));
            Assert.That(
                sut.Nodes.Select(node => node.Kind),
                Is.EqualTo(new[] {
                    TrayMenuNodeKind.Command,
                    TrayMenuNodeKind.Command,
                    TrayMenuNodeKind.Separator,
                    TrayMenuNodeKind.Command,
                    TrayMenuNodeKind.Command
                })
            );
            Assert.That(sut.Nodes[^1].CommandId, Is.EqualTo(TrayMenuLayout.ExitCommandId));
        }
    }

    [Test]
    public void Build_CommandIds_StartAtThreeAndIncreaseDepthFirst() {
        TrayMenuItem first = new("1");
        TrayMenuItem child1 = new("c1");
        TrayMenuItem child2 = new("c2");
        TrayMenuItem parent = new("P", [child1, new TrayMenuSeparator(), child2]);
        TrayMenuItem last = new("L");

        TrayMenuLayout sut = TrayMenuLayout.Build(null, null, [first, parent, last]);

        TrayMenuNode submenu = sut.Nodes[2];
        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Nodes[1].CommandId, Is.EqualTo(3));
            Assert.That(submenu.Kind, Is.EqualTo(TrayMenuNodeKind.Submenu));
            Assert.That(submenu.CommandId, Is.EqualTo(0));
            Assert.That(submenu.Children.Select(node => node.Kind), Is.EqualTo(new[] {
                TrayMenuNodeKind.Command,
                TrayMenuNodeKind.Separator,
                TrayMenuNodeKind.Command
            }));
            Assert.That(submenu.Children[0].CommandId, Is.EqualTo(4));
            Assert.That(submenu.Children[2].CommandId, Is.EqualTo(5));
            Assert.That(sut.Nodes[3].CommandId, Is.EqualTo(6));
        }
    }

    [Test]
    public void Build_DisabledAndCheckedItems_ReflectedInNodes() {
        TrayMenuItem disabled = new("D") { IsEnabled = false };
        TrayMenuItem isChecked = new("C") { IsChecked = true };
        TrayMenuItem parent = new("P", [new TrayMenuItem("x")]) { IsEnabled = false, IsChecked = true };

        TrayMenuLayout sut = TrayMenuLayout.Build(null, null, [disabled, isChecked, parent]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Nodes[1].IsEnabled, Is.False);
            Assert.That(sut.Nodes[1].IsChecked, Is.False);
            Assert.That(sut.Nodes[2].IsEnabled, Is.True);
            Assert.That(sut.Nodes[2].IsChecked, Is.True);
            Assert.That(sut.Nodes[3].IsEnabled, Is.False);
            Assert.That(sut.Nodes[3].IsChecked, Is.True);
        }
    }

    [Test]
    public void Build_NoAppTexts_FollowsCultureEachTime() {
        TrayMenuLayout before = TrayMenuLayout.Build(null, null, []);

        DesktopKitLocalization.UICulture = CultureInfo.GetCultureInfo("en-US");
        TrayMenuLayout after = TrayMenuLayout.Build(null, null, []);

        using (Assert.EnterMultipleScope()) {
            Assert.That(before.Nodes.Select(node => node.Text), Is.EqualTo(new[] { "開啟", "結束" }));
            Assert.That(after.Nodes.Select(node => node.Text), Is.EqualTo(new[] { "Open", "Exit" }));
        }
    }

    [Test]
    public void Build_AppSpecifiedTexts_StayAfterCultureSwitch() {
        DesktopKitLocalization.UICulture = CultureInfo.GetCultureInfo("en-US");

        TrayMenuLayout sut = TrayMenuLayout.Build("Show", "Quit", []);

        Assert.That(sut.Nodes.Select(node => node.Text), Is.EqualTo(new[] { "Show", "Quit" }));
    }

    [Test]
    public void Build_OnlyOneTextSpecified_OtherFollowsCulture() {
        DesktopKitLocalization.UICulture = CultureInfo.GetCultureInfo("en-US");

        TrayMenuLayout sut = TrayMenuLayout.Build("Show", null, []);

        Assert.That(sut.Nodes.Select(node => node.Text), Is.EqualTo(new[] { "Show", "Exit" }));
    }

    [Test]
    public void Resolve_KnownIds_ReturnMatchingCommands() {
        TrayMenuItem item = new("A");
        TrayMenuItem child = new("c");
        TrayMenuItem parent = new("P", [child]);
        TrayMenuLayout sut = TrayMenuLayout.Build(null, null, [item, parent]);

        TrayMenuCommand open = sut.Resolve(1);
        TrayMenuCommand exit = sut.Resolve(2);
        TrayMenuCommand first = sut.Resolve(3);
        TrayMenuCommand nested = sut.Resolve(4);

        using (Assert.EnterMultipleScope()) {
            Assert.That(open.Kind, Is.EqualTo(TrayMenuCommandKind.Open));
            Assert.That(exit.Kind, Is.EqualTo(TrayMenuCommandKind.Exit));
            Assert.That(first.Kind, Is.EqualTo(TrayMenuCommandKind.Item));
            Assert.That(first.Item, Is.SameAs(item));
            Assert.That(nested.Kind, Is.EqualTo(TrayMenuCommandKind.Item));
            Assert.That(nested.Item, Is.SameAs(child));
        }
    }

    [TestCase(0)]
    [TestCase(999)]
    [TestCase(-1)]
    public void Resolve_UnknownIds_ReturnNone(int commandId) {
        TrayMenuLayout sut = TrayMenuLayout.Build(null, null, [new TrayMenuItem("A")]);

        TrayMenuCommand command = sut.Resolve(commandId);

        using (Assert.EnterMultipleScope()) {
            Assert.That(command.Kind, Is.EqualTo(TrayMenuCommandKind.None));
            Assert.That(command.Item, Is.Null);
        }
    }

    [Test]
    public void Build_SameItemAtTwoPositions_GetsTwoCommandIdsResolvingToSameItem() {
        TrayMenuItem shared = new("S");

        TrayMenuLayout sut = TrayMenuLayout.Build(null, null, [shared, shared]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Nodes[1].CommandId, Is.EqualTo(3));
            Assert.That(sut.Nodes[2].CommandId, Is.EqualTo(4));
            Assert.That(sut.Resolve(3).Item, Is.SameAs(shared));
            Assert.That(sut.Resolve(4).Item, Is.SameAs(shared));
        }
    }

    [TestCase("A - - B", "A:3 - - B:4", TestName = "Build_Visibility_C01")]
    [TestCase("A - (B) - C", "A:3 - C:4", TestName = "Build_Visibility_C02")]
    [TestCase("- (A) -", "-", TestName = "Build_Visibility_C03")]
    [TestCase("- (A) B -", "- B:3 -", TestName = "Build_Visibility_C04")]
    [TestCase("(A) (B)", "", TestName = "Build_Visibility_C05")]
    [TestCase("(A) - B", "- B:3", TestName = "Build_Visibility_C06")]
    [TestCase("A (-) B", "A:3 B:4", TestName = "Build_Visibility_C07")]
    [TestCase("A - - (-) B", "A:3 - B:4", TestName = "Build_Visibility_C08")]
    [TestCase("A - - (B) - C - - D", "A:3 - C:4 - - D:5", TestName = "Build_Visibility_C09")]
    [TestCase("P[(A) - B]", "P[B:3]", TestName = "Build_Visibility_C10")]
    [TestCase("P[A - (B)]", "P[A:3]", TestName = "Build_Visibility_C11")]
    [TestCase("P[- (A) - B]", "P[- B:3]", TestName = "Build_Visibility_C12")]
    [TestCase("P[A - (B) - C]", "P[A:3 - C:4]", TestName = "Build_Visibility_C13")]
    [TestCase("P[(A) (B)]", "", TestName = "Build_Visibility_C14")]
    [TestCase("P[- (A)]", "", TestName = "Build_Visibility_C15")]
    [TestCase("A - P[(x)] - B", "A:3 - B:4", TestName = "Build_Visibility_C16")]
    [TestCase("(X) A (X)", "A:3", TestName = "Build_Visibility_C17")]
    [TestCase("(P[x y]) A", "A:3", TestName = "Build_Visibility_C18")]
    public void Build_HiddenEntries_ProducesExpectedNodes(string entries, string expected) {
        // 記法："-" 為分隔線，"(x)" 為隱藏，"P[...]" 為子選單，同名項目是同一個執行個體；輸出的 ":3" 為命令 ID。
        int position = 0;
        List<TrayMenuEntry> parsed = Parse(entries, ref position, []);

        TrayMenuLayout sut = TrayMenuLayout.Build("Open", "Exit", parsed);

        Assert.That(Describe(sut.Nodes.Skip(1).SkipLast(1)), Is.EqualTo(expected));
    }

    private static List<TrayMenuEntry> Parse(string text, ref int position, Dictionary<string, TrayMenuItem> cache) {
        List<TrayMenuEntry> entries = [];
        while (position < text.Length && text[position] != ']') {
            if (text[position] == ' ') {
                position++;
                continue;
            }

            bool isHidden = text[position] == '(';
            if (isHidden) {
                position++;
            }

            TrayMenuEntry entry;
            char symbol = text[position++];
            if (symbol == '-') {
                entry = new TrayMenuSeparator();
            } else {
                string name = symbol.ToString();
                if (position < text.Length && text[position] == '[') {
                    position++;
                    List<TrayMenuEntry> children = Parse(text, ref position, cache);
                    position++;
                    entry = new TrayMenuItem(name, children);
                } else {
                    if (!cache.TryGetValue(name, out TrayMenuItem? item)) {
                        cache[name] = item = new TrayMenuItem(name);
                    }

                    entry = item;
                }
            }

            if (isHidden) {
                entry.IsVisible = false;
                position++;
            }

            entries.Add(entry);
        }

        return entries;
    }

    private static string Describe(IEnumerable<TrayMenuNode> nodes) {
        return string.Join(' ', nodes.Select(node => node.Kind switch {
            TrayMenuNodeKind.Separator => "-",
            TrayMenuNodeKind.Submenu when node.CommandId == 0 => $"{node.Text}[{Describe(node.Children)}]",
            TrayMenuNodeKind.Command => $"{node.Text}:{node.CommandId}",
            _ => $"非預期的節點 {node.Kind} {node.CommandId}"
        }));
    }
}
