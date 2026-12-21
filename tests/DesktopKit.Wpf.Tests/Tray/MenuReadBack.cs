using System.Runtime.InteropServices;
using System.Text;

namespace CloudyWing.DesktopKit.Wpf.Tests.Tray;

/// <summary>
/// 測試用的選單回讀 Win32 宣告，讀回 <c>BuildMenu</c> 建立的 HMENU 內容。
/// 測試專案沒有啟用 <c>AllowUnsafeBlocks</c>，因此使用 <c>DllImport</c> 而不是 <c>LibraryImport</c>。
/// </summary>
internal static class MenuReadBack {
    internal const uint MfByPosition = 0x400;
    internal const uint MfGrayed = 0x1;
    internal const uint MfChecked = 0x8;
    internal const uint MfPopup = 0x10;
    internal const uint MfSeparator = 0x800;

    [DllImport("user32.dll")]
    internal static extern int GetMenuItemCount(nint menu);

    [DllImport("user32.dll")]
    internal static extern uint GetMenuState(nint menu, uint item, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern int GetMenuStringW(nint menu, uint item, StringBuilder text, int maxCount, uint flags);

    [DllImport("user32.dll")]
    internal static extern nint GetSubMenu(nint menu, int position);

    [DllImport("user32.dll")]
    internal static extern uint GetMenuItemID(nint menu, int position);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DestroyMenu(nint menu);

    internal static string GetText(nint menu, int position) {
        StringBuilder text = new(256);
        GetMenuStringW(menu, (uint)position, text, text.Capacity, MfByPosition);
        return text.ToString();
    }
}
