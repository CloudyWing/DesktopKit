using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 Win32 popup menu 顯示系統匣選單，選單由 Windows 繪製，外觀與位置規則隨作業系統。
/// 不使用 <c>ContextMenuStrip</c>，也不呼叫未公開的 uxtheme 函式實作深色選單：前者的外觀是 WinForms 自繪的樣式，
/// 後者隨 Windows 更新可能失效。這個類別不引用 WinForms，只使用 WPF 的 <see cref="HwndSource" /> 與 P/Invoke。
/// </summary>
/// <remarks>
/// 選單每次開啟時重新建立，關閉即釋放，不保留任何選單狀態。所有成員都只會在 UI 執行緒呼叫。
/// </remarks>
internal sealed class NativeTrayMenu : IDisposable {
    private const uint WsPopup = 0x80000000;
    private const int WsExToolWindow = 0x00000080;
    private const uint MfString = 0x0;
    private const uint MfGrayed = 0x1;
    private const uint MfChecked = 0x8;
    private const uint MfPopup = 0x10;
    private const uint MfSeparator = 0x800;
    private const uint TpmLeftAlign = 0x0000;
    private const uint TpmRightButton = 0x0002;
    private const uint TpmRightAlign = 0x0008;
    private const uint TpmBottomAlign = 0x0020;
    private const uint TpmNoNotify = 0x0080;
    private const uint TpmReturnCommand = 0x0100;
    private const int SmMenuDropAlignment = 40;
    private const uint WmNull = 0;

    private HwndSource? owner;
    private bool isTracking;
    private bool isDisposed;
    private bool isReleaseDeferred;

    /// <summary>
    /// 依節點樹建立 Win32 popup menu。呼叫端負責以 <c>DestroyMenu</c> 釋放回傳的選單。
    /// </summary>
    /// <param name="layout">選單的節點樹。</param>
    /// <returns>根選單的控制代碼。</returns>
    /// <exception cref="Win32Exception">建立選單或附加項目失敗；已建立的選單會先釋放。</exception>
    internal static nint BuildMenu(TrayMenuLayout layout) {
        ArgumentNullException.ThrowIfNull(layout);

        nint root = CreateEmptyMenu();
        try {
            AppendNodes(root, layout.Nodes);
        } catch {
            // 已附加的子選單隨根選單一併釋放。
            NativeMethods.DestroyMenu(root);
            throw;
        }

        return root;
    }

    /// <summary>
    /// 在游標位置顯示選單，同步等到選單關閉。
    /// </summary>
    /// <param name="layout">選單的節點樹。</param>
    /// <returns>被選的命令 ID；沒有選任何項目時為 0。</returns>
    /// <exception cref="ObjectDisposedException">已釋放。</exception>
    /// <exception cref="Win32Exception">建立選單或取得游標位置失敗。</exception>
    internal int ShowMenu(TrayMenuLayout layout) {
        ObjectDisposedException.ThrowIf(isDisposed, this);
        ArgumentNullException.ThrowIfNull(layout);

        nint ownerHandle = EnsureOwner();
        nint menu = BuildMenu(layout);
        try {
            if (!NativeMethods.GetCursorPos(out NativeMethods.NativePoint point)) {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            // 擁有者視窗必須是前景視窗，點選選單外的地方時選單才會關閉；失敗時仍顯示選單。
            NativeMethods.SetForegroundWindow(ownerHandle);

            uint flags = TpmReturnCommand | TpmNoNotify | TpmRightButton | TpmBottomAlign;
            flags |= NativeMethods.GetSystemMetrics(SmMenuDropAlignment) != 0 ? TpmRightAlign : TpmLeftAlign;

            int selected;
            isTracking = true;
            try {
                selected = NativeMethods.TrackPopupMenuEx(menu, flags, point.X, point.Y, ownerHandle, 0);
            } finally {
                isTracking = false;
            }

            // 讓選單在沒有選取時能正確收起來。
            NativeMethods.PostMessage(ownerHandle, WmNull, 0, 0);
            return selected;
        } finally {
            NativeMethods.DestroyMenu(menu);
            if (isReleaseDeferred) {
                ReleaseOwner();
            }
        }
    }

    public void Dispose() {
        if (isDisposed) {
            return;
        }

        isDisposed = true;
        if (isTracking) {
            // 追蹤選單的訊息迴圈還在執行，擁有者視窗此時不能釋放；結束選單後由 ShowMenu 釋放。
            isReleaseDeferred = true;
            NativeMethods.EndMenu();
            return;
        }

        ReleaseOwner();
    }

    private static nint CreateEmptyMenu() {
        nint menu = NativeMethods.CreatePopupMenu();
        if (menu == 0) {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return menu;
    }

    private static void AppendNodes(nint menu, IReadOnlyList<TrayMenuNode> nodes) {
        foreach (TrayMenuNode node in nodes) {
            uint stateFlags = (node.IsEnabled ? 0 : MfGrayed) | (node.IsChecked ? MfChecked : 0);
            switch (node.Kind) {
                case TrayMenuNodeKind.Separator:
                    Append(menu, MfSeparator, 0, null);
                    break;
                case TrayMenuNodeKind.Submenu:
                    AppendSubmenu(menu, node, stateFlags);
                    break;
                default:
                    Append(menu, MfString | stateFlags, (nuint)node.CommandId, node.Text);
                    break;
            }
        }
    }

    private static void AppendSubmenu(nint menu, TrayMenuNode node, uint stateFlags) {
        nint submenu = CreateEmptyMenu();
        try {
            AppendNodes(submenu, node.Children);
            Append(menu, MfPopup | stateFlags, (nuint)submenu, node.Text);
        } catch {
            // 附加是最後一步，失敗代表子選單還沒掛到父選單，不會隨根選單釋放，需要自行釋放。
            NativeMethods.DestroyMenu(submenu);
            throw;
        }
    }

    private static void Append(nint menu, uint flags, nuint newItem, string? text) {
        if (!NativeMethods.AppendMenu(menu, flags, newItem, text)) {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    /// <summary>
    /// 取得選單的擁有者視窗控制代碼；擁有者視窗尚未建立或已被摧毀時重新建立。
    /// </summary>
    /// <returns>擁有者視窗的控制代碼。</returns>
    internal nint EnsureOwner() {
        // 隱藏視窗可能被外部訊息（例如 WM_CLOSE）摧毀，沿用已摧毀的 HwndSource 會取得 0，選單就再也無法顯示。
        if (owner is { IsDisposed: true }) {
            owner = null;
        }

        owner ??= new HwndSource(
            new HwndSourceParameters("DesktopKitTrayMenuOwner") {
                WindowStyle = unchecked((int)WsPopup),
                ExtendedWindowStyle = WsExToolWindow,
                Width = 0,
                Height = 0
            }
        );

        return owner.Handle;
    }

    private void ReleaseOwner() {
        owner?.Dispose();
        owner = null;
    }
}
