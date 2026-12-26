using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 <c>SHOpenFolderAndSelectItems</c> 實作 <see cref="IFolderItemSelector" />。路徑以 PIDL 傳遞，不組命令列。
/// </summary>
internal sealed class ShellFolderItemSelector : IFolderItemSelector {
    public int Select(string path) {
        int result = SHParseDisplayName(path, IntPtr.Zero, out IntPtr item, 0, out _);
        if (result < 0) {
            return result;
        }

        try {
            return SHOpenFolderAndSelectItems(item, 0, IntPtr.Zero, 0);
        } finally {
            Marshal.FreeCoTaskMem(item);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(
        string name,
        IntPtr bindContext,
        out IntPtr item,
        uint attributesIn,
        out uint attributesOut
    );

    [DllImport("shell32.dll")]
    private static extern int SHOpenFolderAndSelectItems(IntPtr folder, uint count, IntPtr items, uint flags);
}
