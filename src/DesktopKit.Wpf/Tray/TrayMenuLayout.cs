namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣選單的節點樹：固定頭尾的「開啟」「結束」與 App 的自訂項目，並把使用者選到的命令 ID 對回命令。
/// 只有純邏輯，不涉及原生選單，因此可在不建立視窗的情況下驗證。
/// </summary>
internal sealed class TrayMenuLayout {
    internal const int OpenCommandId = 1;
    internal const int ExitCommandId = 2;
    private const int FirstItemCommandId = 3;

    private readonly Dictionary<int, TrayMenuItem> items;

    private TrayMenuLayout(IReadOnlyList<TrayMenuNode> nodes, Dictionary<int, TrayMenuItem> items) {
        Nodes = nodes;
        this.items = items;
    }

    internal IReadOnlyList<TrayMenuNode> Nodes { get; }

    /// <summary>
    /// 依選項組出節點樹。「開啟」固定在最上方、「結束」固定在最下方；不自動插入分隔線。
    /// <see cref="TrayMenuEntry.IsVisible" /> 為 <see langword="false" /> 的項目不列入，因隱藏而相鄰的分隔線合併為一條。
    /// </summary>
    /// <param name="openText">「開啟」的文字；為 <see langword="null" /> 時取目前 UI 語系的內建文字。</param>
    /// <param name="exitText">「結束」的文字；為 <see langword="null" /> 時取目前 UI 語系的內建文字。</param>
    /// <param name="entries">自訂項目。</param>
    /// <returns>節點樹。</returns>
    internal static TrayMenuLayout Build(string? openText, string? exitText, IReadOnlyList<TrayMenuEntry> entries) {
        ArgumentNullException.ThrowIfNull(entries);

        Dictionary<int, TrayMenuItem> items = [];
        int nextCommandId = FirstItemCommandId;
        List<TrayMenuNode> nodes = [
            new(TrayMenuNodeKind.Command, openText ?? WpfTexts.TrayOpen, OpenCommandId, true, false, [])
        ];
        nodes.AddRange(ToNodes(Classify(entries), false, items, ref nextCommandId));
        nodes.Add(new(TrayMenuNodeKind.Command, exitText ?? WpfTexts.TrayExit, ExitCommandId, true, false, []));

        return new TrayMenuLayout(nodes, items);
    }

    /// <summary>
    /// 把原生選單回傳的命令 ID 對回命令。
    /// </summary>
    /// <param name="commandId">被選的命令 ID；0 表示沒有選任何項目。</param>
    /// <returns>對應的命令；未知的 ID 視同沒有選。</returns>
    internal TrayMenuCommand Resolve(int commandId) {
        return commandId switch {
            OpenCommandId => new TrayMenuCommand(TrayMenuCommandKind.Open, null),
            ExitCommandId => new TrayMenuCommand(TrayMenuCommandKind.Exit, null),
            _ => items.TryGetValue(commandId, out TrayMenuItem? item)
                ? new TrayMenuCommand(TrayMenuCommandKind.Item, item)
                : new TrayMenuCommand(TrayMenuCommandKind.None, null)
        };
    }

    private static List<Slot> Classify(IReadOnlyList<TrayMenuEntry> entries) {
        // 每個位置的 IsVisible 只在這裡讀一次，之後的判斷與輸出都依同一份結果。
        List<Slot> slots = [];
        foreach (TrayMenuEntry entry in entries) {
            if (!entry.IsVisible) {
                slots.Add(new(entry, SlotKind.Hidden, null));
            } else if (entry is TrayMenuSeparator) {
                slots.Add(new(entry, SlotKind.Separator, null));
            } else if (entry is TrayMenuItem { Items.Count: > 0 } parent) {
                // 有子項目被隱藏且沒有任何可顯示的項目時，整個子選單視為隱藏，不轉為一般命令。
                List<Slot> children = Classify(parent.Items);
                bool isEmptied = children.Exists(child => child.Kind == SlotKind.Hidden)
                    && !children.Exists(child => child.Kind == SlotKind.Item);
                slots.Add(new(entry, isEmptied ? SlotKind.Hidden : SlotKind.Item, children));
            } else {
                slots.Add(new(entry, SlotKind.Item, null));
            }
        }

        return slots;
    }

    private static List<TrayMenuNode> ToNodes(
        List<Slot> slots,
        bool isSubmenu,
        Dictionary<int, TrayMenuItem> items,
        ref int nextCommandId
    ) {
        // 以可顯示的項目切出間隔逐段處理：間隔內沒有隱藏項目時分隔線照原樣輸出，有隱藏項目時至多輸出一條。
        int firstEntryItem = slots.FindIndex(slot => slot.Entry is TrayMenuItem);
        int lastEntryItem = slots.FindLastIndex(slot => slot.Entry is TrayMenuItem);
        List<TrayMenuNode> nodes = [];
        int gapStart = 0;
        while (true) {
            int itemIndex = slots.FindIndex(gapStart, slot => slot.Kind == SlotKind.Item);
            int gapEnd = itemIndex < 0 ? slots.Count : itemIndex;
            AddSeparators(nodes, slots, gapStart, gapEnd, isSubmenu, firstEntryItem, lastEntryItem);
            if (itemIndex < 0) {
                return nodes;
            }

            nodes.Add(ToItemNode(slots[itemIndex], items, ref nextCommandId));
            gapStart = itemIndex + 1;
        }
    }

    private static void AddSeparators(
        List<TrayMenuNode> nodes,
        List<Slot> slots,
        int start,
        int end,
        bool isSubmenu,
        int firstEntryItem,
        int lastEntryItem
    ) {
        bool hasHidden = false;
        for (int i = start; i < end; i++) {
            hasHidden |= slots[i].Kind == SlotKind.Hidden;
        }

        // 子選單頭尾的間隔只保留原本就在頭尾（與邊界之間沒有任何項目，不論是否隱藏）的分隔線。
        bool isHead = isSubmenu && start == 0;
        bool isTail = isSubmenu && end == slots.Count;
        for (int i = start; i < end; i++) {
            if (slots[i].Kind != SlotKind.Separator) {
                continue;
            }

            if (hasHidden
                && (isHead || isTail)
                && !(isHead && i < firstEntryItem)
                && !(isTail && i > lastEntryItem)
            ) {
                continue;
            }

            nodes.Add(new(TrayMenuNodeKind.Separator, "", 0, true, false, []));
            if (hasHidden) {
                return;
            }
        }
    }

    private static TrayMenuNode ToItemNode(Slot slot, Dictionary<int, TrayMenuItem> items, ref int nextCommandId) {
        TrayMenuItem item = (TrayMenuItem)slot.Entry;
        if (slot.Children is not null) {
            return new(
                TrayMenuNodeKind.Submenu,
                item.Text,
                0,
                item.IsEnabled,
                item.IsChecked,
                ToNodes(slot.Children, true, items, ref nextCommandId)
            );
        }

        int commandId = nextCommandId++;
        items[commandId] = item;
        return new(TrayMenuNodeKind.Command, item.Text, commandId, item.IsEnabled, item.IsChecked, []);
    }

    private enum SlotKind {
        Item,
        Separator,
        Hidden
    }

    private readonly record struct Slot(TrayMenuEntry Entry, SlotKind Kind, List<Slot>? Children);
}
