using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace CloudyWing.DesktopKit.Security;

/// <summary>
/// 以 Windows DPAPI（目前使用者範圍）保護位元組機密，只支援 Windows。
/// </summary>
/// <remarks>
/// 保護後的資料通常只能由同一位使用者在原電腦還原。使用漫遊使用者設定檔時，
/// 同一位使用者可在網路上的另一台電腦還原。
/// 範圍固定為目前使用者，附加熵由 App 傳入，套件不內建任何 App 的附加熵。
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class DpapiSecretProtector : ISecretProtector {
    private readonly byte[] entropy;

    /// <summary>
    /// 初始化 DPAPI 保護器。
    /// </summary>
    /// <param name="entropy">附加熵，不可為 <see langword="null" /> 或空陣列；建構時會複製一份。</param>
    /// <exception cref="PlatformNotSupportedException">目前平台不是 Windows。</exception>
    /// <exception cref="ArgumentException"><paramref name="entropy" /> 為 <see langword="null" /> 或空陣列。</exception>
    public DpapiSecretProtector(byte[] entropy) {
        ThrowIfNotWindows();
        if (entropy is null || entropy.Length == 0) {
            throw new ArgumentException("附加熵不可為 null 或空陣列。", nameof(entropy));
        }

        this.entropy = [.. entropy];
    }

    /// <inheritdoc />
    /// <exception cref="PlatformNotSupportedException">目前平台不是 Windows。</exception>
    public byte[] Protect(byte[] plaintext) {
        ThrowIfNotWindows();
        ThrowIfNullOrEmpty(plaintext, nameof(plaintext));

        return ProtectedData.Protect(plaintext, entropy, DataProtectionScope.CurrentUser);
    }

    /// <inheritdoc />
    /// <exception cref="PlatformNotSupportedException">目前平台不是 Windows。</exception>
    public byte[] Unprotect(byte[] protectedData) {
        ThrowIfNotWindows();
        ThrowIfNullOrEmpty(protectedData, nameof(protectedData));

        return ProtectedData.Unprotect(protectedData, entropy, DataProtectionScope.CurrentUser);
    }

    private static void ThrowIfNotWindows() {
        if (!OperatingSystem.IsWindows()) {
            throw new PlatformNotSupportedException("DPAPI 只支援 Windows。");
        }
    }

    private static void ThrowIfNullOrEmpty(byte[] value, string parameterName) {
        ArgumentNullException.ThrowIfNull(value, parameterName);
        if (value.Length == 0) {
            throw new ArgumentException("內容不可為空陣列。", parameterName);
        }
    }
}
