using System.Windows;
using System.Windows.Resources;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 WinForms 的 <c>NotifyIcon</c> 實作的系統匣圖示。整個套件只有這個檔案引用 <c>System.Windows.Forms</c> 與 <c>System.Drawing</c>，
/// 公開 API 不會暴露這些型別，引用端不需要啟用 <c>UseWindowsForms</c>。
/// </summary>
internal sealed class NotifyIconAdapter : ITrayIconAdapter {
    private readonly NativeTrayMenu nativeMenu = new();
    private Forms.NotifyIcon? notifyIcon;
    private Drawing.Icon? ownedIcon;
    private Dispatcher? dispatcher;

    public event EventHandler? OpenRequested;

    public event EventHandler? MenuRequested;

    public event EventHandler? BalloonClicked;

    public void Create(string toolTip, Uri? iconUri) {
        Drawing.Icon? loadedIcon = null;
        Forms.NotifyIcon? created = null;
        try {
            loadedIcon = iconUri is null ? null : LoadIcon(iconUri);

            created = new Forms.NotifyIcon {
                Icon = loadedIcon ?? Drawing.SystemIcons.Application,
                Text = toolTip,
                Visible = false
            };
            created.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
            created.BalloonTipClicked += (_, _) => BalloonClicked?.Invoke(this, EventArgs.Empty);
            created.MouseUp += OnNotifyIconMouseUp;
        } catch {
            created?.Dispose();
            loadedIcon?.Dispose();
            throw;
        }

        // Create 由 TrayIconController 在 UI 執行緒呼叫。
        dispatcher = Dispatcher.CurrentDispatcher;
        notifyIcon = created;
        ownedIcon = loadedIcon;
    }

    public int ShowMenu(TrayMenuLayout layout) {
        _ = NotifyIcon();
        return nativeMenu.ShowMenu(layout);
    }

    public void SetVisible(bool isVisible) {
        NotifyIcon().Visible = isVisible;
    }

    public void SetToolTip(string toolTip) {
        NotifyIcon().Text = toolTip;
    }

    public void ShowBalloon(string title, string message, TrayBalloonIcon icon, int timeoutMilliseconds) {
        Forms.NotifyIcon target = NotifyIcon();
        target.BalloonTipTitle = title;
        target.BalloonTipText = message;
        target.BalloonTipIcon = icon switch {
            TrayBalloonIcon.Warning => Forms.ToolTipIcon.Warning,
            TrayBalloonIcon.Error => Forms.ToolTipIcon.Error,
            _ => Forms.ToolTipIcon.Info
        };
        target.ShowBalloonTip(timeoutMilliseconds);
    }

    public void Dispose() {
        nativeMenu.Dispose();
        if (notifyIcon is not null) {
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
        }

        ownedIcon?.Dispose();
        notifyIcon = null;
        ownedIcon = null;
    }

    private static Drawing.Icon LoadIcon(Uri iconUri) {
        StreamResourceInfo resource = Application.GetResourceStream(iconUri)
            ?? throw new InvalidOperationException("無法讀取系統匣圖示。");
        using (resource.Stream) {
            using Drawing.Icon loaded = new(resource.Stream);

            // 複製後才能在串流關閉後繼續使用。
            return (Drawing.Icon)loaded.Clone();
        }
    }

    private void OnNotifyIconMouseUp(object? sender, Forms.MouseEventArgs e) {
        if (e.Button != Forms.MouseButtons.Right) {
            return;
        }

        // 延後到 WPF Dispatcher 執行，讓選單的巢狀訊息迴圈不在 NotifyIcon 的視窗程序內執行，
        // App 的 MenuOpening 與 Click 擲出的例外也走 Dispatcher.UnhandledException。
        dispatcher?.BeginInvoke((Action)(() => {
            if (notifyIcon is not null) {
                MenuRequested?.Invoke(this, EventArgs.Empty);
            }
        }));
    }

    private Forms.NotifyIcon NotifyIcon() {
        return notifyIcon ?? throw new InvalidOperationException("系統匣圖示尚未建立。");
    }
}
