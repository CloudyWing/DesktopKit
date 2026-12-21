namespace CloudyWing.DesktopKit.Security;

/// <summary>
/// 保護與還原字串機密的介面，保護後的值可直接存入設定檔。
/// </summary>
public interface IStringSecretProtector {
    /// <summary>
    /// 保護字串。
    /// </summary>
    /// <param name="plaintext">要保護的字串，不可為空字串。</param>
    /// <returns>保護後可存入設定檔的字串。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="plaintext" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="plaintext" /> 為空字串。</exception>
    string Protect(string plaintext);

    /// <summary>
    /// 還原被保護的字串。
    /// </summary>
    /// <param name="protectedValue">保護後的字串。</param>
    /// <returns>原始字串。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="protectedValue" /> 為 <see langword="null" />。</exception>
    /// <exception cref="System.Security.Cryptography.CryptographicException">格式不符、資料損毀，或不是由相同條件保護的內容。</exception>
    string Unprotect(string protectedValue);

    /// <summary>
    /// 判斷字串是否為保護後的格式。只檢查格式，不驗證內容能否還原。
    /// </summary>
    /// <param name="value">要判斷的字串。</param>
    /// <returns>若為保護後的格式則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    bool IsProtected(string? value);
}
