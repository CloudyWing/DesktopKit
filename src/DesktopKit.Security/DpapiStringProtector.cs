using System.Security.Cryptography;
using System.Text;

namespace CloudyWing.DesktopKit.Security;

/// <summary>
/// 把字串轉成 UTF-8 位元組交給 <see cref="ISecretProtector" /> 保護，並以 <c>dpapi:</c> 加 Base64 的格式輸出。
/// </summary>
/// <remarks>
/// 格式與 SchemaExporter 既有的連線字串保護資料相同。
/// 搭配 <see cref="DpapiSecretProtector" /> 並傳入相同的附加熵時，可還原既有資料。
/// </remarks>
public sealed class DpapiStringProtector : IStringSecretProtector {
    /// <summary>
    /// 保護後字串的前綴。
    /// </summary>
    public const string Prefix = "dpapi:";

    private readonly ISecretProtector inner;

    /// <summary>
    /// 初始化字串保護器。
    /// </summary>
    /// <param name="inner">實際保護位元組的保護器，通常為 <see cref="DpapiSecretProtector" />。</param>
    /// <exception cref="ArgumentNullException"><paramref name="inner" /> 為 <see langword="null" />。</exception>
    public DpapiStringProtector(ISecretProtector inner) {
        ArgumentNullException.ThrowIfNull(inner);
        this.inner = inner;
    }

    /// <inheritdoc />
    public string Protect(string plaintext) {
        ArgumentNullException.ThrowIfNull(plaintext);
        if (plaintext.Length == 0) {
            throw new ArgumentException("內容不可為空字串。", nameof(plaintext));
        }

        byte[] protectedData = inner.Protect(Encoding.UTF8.GetBytes(plaintext));
        return Prefix + Convert.ToBase64String(protectedData);
    }

    /// <inheritdoc />
    public string Unprotect(string protectedValue) {
        ArgumentNullException.ThrowIfNull(protectedValue);

        string trimmed = protectedValue.Trim();
        if (!trimmed.StartsWith(Prefix, StringComparison.Ordinal)) {
            throw new CryptographicException("內容不是 dpapi: 前綴的保護格式。");
        }

        byte[] protectedData;
        try {
            protectedData = Convert.FromBase64String(trimmed[Prefix.Length..]);
        } catch (FormatException exception) {
            throw new CryptographicException("保護內容不是有效的 Base64。", exception);
        }

        if (protectedData.Length == 0) {
            throw new CryptographicException("保護內容為空。");
        }

        return Encoding.UTF8.GetString(inner.Unprotect(protectedData));
    }

    /// <inheritdoc />
    public bool IsProtected(string? value) {
        return value is not null && value.Trim().StartsWith(Prefix, StringComparison.Ordinal);
    }
}
