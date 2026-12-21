using System.Windows;
using System.Windows.Resources;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 WinForms 的 <c>NotifyIcon</c> 實作的系統匣圖示。整個套件只有這個檔案引用 <c>System.Windows.Forms</c> 與 <c>System.Drawing</c>，
/// 公開 API 不會暴露這些型別，引用端不需要啟用 <c>UseWindowsForms</c>。
/// </summary>
internal sealed class NotifyIconAdapter : ITrayIconAdapter {
    private Forms.NotifyIcon? notifyIcon;
    private Forms.ContextMenuStrip? menu;
    private Drawing.Icon? ownedIcon;
    private string? openText;
    private string? exitText;

    public event EventHandler? OpenRequested;

    public event EventHandler? ExitRequested;

    public event EventHandler? BalloonClicked;

    public void Create(string toolTip, Uri? iconUri, string? openText, string? exitText) {
        Drawing.Icon? loadedIcon = null;
        Forms.ContextMenuStrip? createdMenu = null;
        Forms.NotifyIcon? created = null;
        try {
            loadedIcon = iconUri is null ? null : LoadIcon(iconUri);
            createdMenu = new Forms.ContextMenuStrip();
            createdMenu.Items.Add(openText ?? WpfTexts.TrayOpen, null, (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty));
            createdMenu.Items.Add(exitText ?? WpfTexts.TrayExit, null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));
            createdMenu.Opening += (_, _) => RefreshMenuTexts();

            created = new Forms.NotifyIcon {
                Icon = loadedIcon ?? Drawing.SystemIcons.Application,
                Text = toolTip,
                ContextMenuStrip = createdMenu,
                Visible = false
            };
            created.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
            created.BalloonTipClicked += (_, _) => BalloonClicked?.Invoke(this, EventArgs.Empty);
        } catch {
            created?.Dispose();
            createdMenu?.Dispose();
            loadedIcon?.Dispose();
            throw;
        }

        this.openText = openText;
        this.exitText = exitText;
        notifyIcon = created;
        menu = createdMenu;
        ownedIcon = loadedIcon;
    }

    // 選單每次開啟時重新解析 App 未指定的文字，使語言切換之後的選單顯示新語言。
    internal void RefreshMenuTexts() {
        if (menu is null || menu.Items.Count < 2) {
            return;
        }

        menu.Items[0].Text = openText ?? WpfTexts.TrayOpen;
        menu.Items[1].Text = exitText ?? WpfTexts.TrayExit;
    }

    internal IReadOnlyList<string> MenuTexts => menu is null ? [] : [.. menu.Items.Cast<Forms.ToolStripItem>().Select(item => item.Text ?? "")];

    internal void RaiseMenuOpeningForTesting() {
        typeof(Forms.ToolStripDropDown)
            .GetMethod("OnOpening", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(menu, [new System.ComponentModel.CancelEventArgs()]);
    }

    public void SetVisible(bool isVisible) {
        NotifyIcon().Visible = isVisible;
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
        if (notifyIcon is not null) {
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
        }

        menu?.Dispose();
        ownedIcon?.Dispose();
        notifyIcon = null;
        menu = null;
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

    private Forms.NotifyIcon NotifyIcon() {
        return notifyIcon ?? throw new InvalidOperationException("系統匣圖示尚未建立。");
    }
}
