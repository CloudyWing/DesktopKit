namespace CloudyWing.DesktopKit.Security;

/// <summary>
/// 保護與還原位元組機密的介面。
/// </summary>
public interface ISecretProtector {
    /// <summary>
    /// 保護位元組內容。
    /// </summary>
    /// <param name="plaintext">要保護的內容，不可為空陣列。</param>
    /// <returns>保護後的內容。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="plaintext" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="plaintext" /> 為空陣列。</exception>
    byte[] Protect(byte[] plaintext);

    /// <summary>
    /// 還原被保護的位元組內容。
    /// </summary>
    /// <param name="protectedData">保護後的內容，不可為空陣列。</param>
    /// <returns>原始內容。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="protectedData" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="protectedData" /> 為空陣列。</exception>
    /// <exception cref="System.Security.Cryptography.CryptographicException">資料損毀，或不是由相同條件保護的內容。</exception>
    byte[] Unprotect(byte[] protectedData);
}
