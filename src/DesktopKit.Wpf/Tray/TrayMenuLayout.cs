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
        nodes.AddRange(ToNodes(entries, items, ref nextCommandId));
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

    private static List<TrayMenuNode> ToNodes(
        IReadOnlyList<TrayMenuEntry> entries,
        Dictionary<int, TrayMenuItem> items,
        ref int nextCommandId
    ) {
        List<TrayMenuNode> nodes = [];
        foreach (TrayMenuEntry entry in entries) {
            switch (entry) {
                case TrayMenuSeparator:
                    nodes.Add(new(TrayMenuNodeKind.Separator, "", 0, true, false, []));
                    break;
                case TrayMenuItem { Items.Count: > 0 } parent:
                    nodes.Add(new(
                        TrayMenuNodeKind.Submenu,
                        parent.Text,
                        0,
                        parent.IsEnabled,
                        parent.IsChecked,
                        ToNodes(parent.Items, items, ref nextCommandId)
                    ));
                    break;
                case TrayMenuItem item:
                    int commandId = nextCommandId++;
                    items[commandId] = item;
                    nodes.Add(new(TrayMenuNodeKind.Command, item.Text, commandId, item.IsEnabled, item.IsChecked, []));
                    break;
            }
        }

        return nodes;
    }
}
