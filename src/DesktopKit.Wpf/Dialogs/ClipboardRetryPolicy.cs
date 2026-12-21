using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 判定剪貼簿操作的失敗是否為可重試的暫時性失敗。
/// </summary>
internal static class ClipboardRetryPolicy {
    // 值以 winerror.h 核對：CLIPBRD_E_CANT_OPEN、CLIPBRD_E_CANT_EMPTY、CLIPBRD_E_CANT_SET、CLIPBRD_E_CANT_CLOSE，
    // 即剪貼簿被其他程式占用。CLIPBRD_E_BAD_DATA（0x800401D3）不是暫時性失敗，不重試。
    private const int CantOpen = unchecked((int)0x800401D0);
    private const int CantEmpty = unchecked((int)0x800401D1);
    private const int CantSet = unchecked((int)0x800401D2);
    private const int CantClose = unchecked((int)0x800401D4);

    internal static bool IsTransient(Exception exception) {
        return exception is ExternalException { ErrorCode: CantOpen or CantEmpty or CantSet or CantClose };
    }
}
