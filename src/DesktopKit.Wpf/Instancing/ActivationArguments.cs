using System.Text;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 傳遞給主要執行個體的啟動參數與是否被截斷。
/// </summary>
/// <param name="Arguments">保留的參數，不含執行檔路徑。</param>
/// <param name="IsTruncated">傳遞時是否因超過上限而被截斷。</param>
internal readonly record struct ActivationRequest(IReadOnlyList<string> Arguments, bool IsTruncated) {
    internal static ActivationRequest None { get; } = new([], false);
}

/// <summary>
/// 啟動參數的傳遞上限。伺服端與用戶端共用同一套規則。
/// </summary>
/// <remarks>
/// 只在參數邊界截斷，不切斷單一參數，因為半截的路徑或網址可能指向不同的目標。
/// </remarks>
internal static class ActivationArguments {
    internal const int MaxArgumentCount = 32;
    internal const int MaxArgumentBytes = 8192;

    /// <summary>
    /// 依序保留參數，遇到第一個使個數或位元組總和超過上限的參數就停止。
    /// </summary>
    /// <param name="arguments">原始參數，<see langword="null" /> 視為空清單。</param>
    /// <returns>保留的參數與是否被截斷；參數集合為唯讀，轉型為 <see cref="IList{T}" /> 也無法修改。</returns>
    /// <exception cref="ArgumentException"><paramref name="arguments" /> 含 <see langword="null" /> 元素。</exception>
    internal static ActivationRequest Limit(IReadOnlyList<string>? arguments) {
        if (arguments is null || arguments.Count == 0) {
            return ActivationRequest.None;
        }

        foreach (string? argument in arguments) {
            if (argument is null) {
                throw new ArgumentException("啟動參數不可含 null 元素。", nameof(arguments));
            }
        }

        List<string> kept = [];
        long totalBytes = 0;
        foreach (string argument in arguments) {
            int bytes = Encoding.UTF8.GetByteCount(argument);
            if (kept.Count >= MaxArgumentCount || totalBytes + bytes > MaxArgumentBytes) {
                return new ActivationRequest(kept.AsReadOnly(), true);
            }

            kept.Add(argument);
            totalBytes += bytes;
        }

        return new ActivationRequest(kept.AsReadOnly(), false);
    }
}
