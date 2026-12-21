using System.Reflection;
using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 判定例外是否為 WPF 繪圖執行緒失效（<c>UCEERR_RENDERTHREADFAILURE</c>）。
/// </summary>
/// <remarks>
/// 繪圖執行緒失效後，合成分區轉為 zombie，同一程序內無法恢復繪圖。失效有兩種表現：
/// HResult 為 0x88980406 的 <see cref="COMException" />，以及從 <c>MediaContext.NotifyPartitionIsZombie</c> 擲出的例外（型別可能是
/// <see cref="InvalidOperationException" /> 或 <see cref="OutOfMemoryException" />），因此第二種以擲出位置判定，不限例外型別。
/// </remarks>
internal static class RenderFailureExceptionDetector {
    internal const int RenderThreadFailureHResult = unchecked((int)0x88980406);
    internal const string ZombieNotificationSite = "System.Windows.Media.MediaContext.NotifyPartitionIsZombie";

    private const int MaxVisitedExceptions = 64;

    /// <summary>
    /// 判斷例外或其內層例外是否為繪圖執行緒失效。
    /// </summary>
    /// <remarks>
    /// 沿 <see cref="Exception.InnerException" /> 逐層檢查，<see cref="AggregateException" /> 展開所有內層例外；
    /// 以參考比較防止循環，最多走訪 64 個例外，超過時以已走訪的結果判定。
    /// </remarks>
    /// <param name="exception">要檢查的例外。</param>
    /// <param name="getThrowSite">取得例外擲出位置（型別完整名稱加方法名稱）的委派；為 <see langword="null" /> 時讀取 <see cref="Exception.TargetSite" />。</param>
    /// <returns>屬於繪圖執行緒失效時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="exception" /> 為 <see langword="null" />。</exception>
    internal static bool IsRenderFailure(Exception exception, Func<Exception, string?>? getThrowSite = null) {
        ArgumentNullException.ThrowIfNull(exception);

        Func<Exception, string?> resolveSite = getThrowSite ?? GetThrowSite;
        HashSet<Exception> visited = new(ReferenceEqualityComparer.Instance);
        Stack<Exception> pending = new();
        pending.Push(exception);
        while (pending.Count > 0 && visited.Count < MaxVisitedExceptions) {
            Exception current = pending.Pop();
            if (!visited.Add(current)) {
                continue;
            }

            if (current is COMException && current.HResult == RenderThreadFailureHResult) {
                return true;
            }

            if (string.Equals(ResolveSite(resolveSite, current), ZombieNotificationSite, StringComparison.Ordinal)) {
                return true;
            }

            if (current is AggregateException aggregate) {
                foreach (Exception inner in aggregate.InnerExceptions) {
                    pending.Push(inner);
                }
            }

            if (current.InnerException is { } innerException) {
                pending.Push(innerException);
            }
        }

        return false;
    }

    private static string? ResolveSite(Func<Exception, string?> resolveSite, Exception exception) {
        try {
            return resolveSite(exception);
        } catch (Exception) {
            // 取得擲出位置失敗時視為沒有位置。
            return null;
        }
    }

    private static string? GetThrowSite(Exception exception) {
        MethodBase? site = exception.TargetSite;
        return site?.DeclaringType is { } type ? $"{type.FullName}.{site.Name}" : null;
    }
}
