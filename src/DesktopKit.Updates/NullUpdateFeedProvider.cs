namespace CloudyWing.DesktopKit.Updates;

internal sealed class NullUpdateFeedProvider : IUpdateFeedProvider {
    public string? GetCustomFeedUrl() {
        return null;
    }
}
