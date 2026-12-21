namespace CloudyWing.DesktopKit.Wpf;

internal sealed record TrayMenuNode(
    TrayMenuNodeKind Kind,
    string Text,
    int CommandId,
    bool IsEnabled,
    bool IsChecked,
    IReadOnlyList<TrayMenuNode> Children
);
