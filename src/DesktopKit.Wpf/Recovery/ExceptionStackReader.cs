using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 讀取例外堆疊中擲出位置的宣告型別。
/// </summary>
internal static class ExceptionStackReader {
    private const string MarshalTypeName = "System.Runtime.InteropServices.Marshal";

    /// <summary>
    /// 從擲出位置往外略過 <see cref="Marshal" /> 的 frame，取得第一個其他 frame 的最外層宣告型別完整名稱。
    /// 巢狀型別與編譯器產生的型別（例如 <c>&lt;&gt;c</c>）折回包含它的型別。
    /// </summary>
    /// <returns>型別名稱；堆疊沒有可用的 frame 時為 <see langword="null" />。</returns>
    internal static string? GetFirstNonMarshalTypeName(Exception exception) {
        ArgumentNullException.ThrowIfNull(exception);

        foreach (StackFrame frame in new StackTrace(exception, false).GetFrames()) {
            // 第一個非 Marshal 的 frame 決定結果，取不到宣告型別時視為無法辨識。
            Type? declaringType = frame.GetMethod()?.DeclaringType;
            if (declaringType is null) {
                return null;
            }

            string? name = GetOutermostTypeName(declaringType);
            if (name == MarshalTypeName) {
                continue;
            }

            return name;
        }

        return null;
    }

    private static string? GetOutermostTypeName(Type type) {
        Type current = type;
        while (current.DeclaringType is not null) {
            current = current.DeclaringType;
        }

        return current.FullName;
    }
}
