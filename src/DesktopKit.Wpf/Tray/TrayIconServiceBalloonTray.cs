using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// <see cref="TrayUserNotificationService" /> 使用的系統匣氣泡接縫。
/// </summary>
internal interface IBalloonTray {
    event EventHandler<TrayBalloonActivatedEventArgs>? BalloonActivated;

    bool IsVisible { get; }

    bool TryShow();

    bool TryShowBalloon(string title, string message, StatusKind kind, string? data);
}

/// <summary>
/// 以 <see cref="TrayIconService" /> 實作 <see cref="IBalloonTray" />。
/// </summary>
internal sealed class TrayIconServiceBalloonTray : IBalloonTray {
    private readonly TrayIconService tray;

    internal TrayIconServiceBalloonTray(TrayIconService tray) {
        ArgumentNullException.ThrowIfNull(tray);

        this.tray = tray;
    }

    public event EventHandler<TrayBalloonActivatedEventArgs>? BalloonActivated {
        add => tray.BalloonActivated += value;
        remove => tray.BalloonActivated -= value;
    }

    public bool IsVisible => tray.IsVisible;

    public bool TryShow() {
        return tray.TryShow();
    }

    public bool TryShowBalloon(string title, string message, StatusKind kind, string? data) {
        return tray.TryShowBalloon(title, message, kind, data);
    }
}
