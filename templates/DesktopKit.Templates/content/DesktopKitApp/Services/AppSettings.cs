using CloudyWing.DesktopKit.Wpf;

namespace DesktopKitApp.Services;

public sealed record AppSettings {
    public CloseBehavior CloseBehavior { get; init; } = CloseBehavior.Exit;

    public bool StartMinimized { get; init; }
}
