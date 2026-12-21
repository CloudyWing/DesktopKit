using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// 模擬 WebView2 組件內的型別名稱，讓真實的堆疊讀取可以辨識圖形例外的擲出位置。
namespace Microsoft.Web.WebView2.Wpf;

internal static class Direct3DHelper {
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Fail() {
        throw new COMException("模擬裝置遺失");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void FailThroughMarshal() {
        Marshal.ThrowExceptionForHR(unchecked((int)0x80004005));
    }

    internal static class Nested {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Fail() {
            throw new COMException("巢狀型別擲出");
        }
    }
}
