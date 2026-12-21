namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 表示沒有套件身分的 <see cref="IPackageIdentity" /> 實作。
/// </summary>
public sealed class NoPackageIdentity : IPackageIdentity {
    private NoPackageIdentity() {
    }

    /// <summary>
    /// 取得唯一的執行個體。
    /// </summary>
    public static NoPackageIdentity Instance { get; } = new();

    /// <inheritdoc />
    public bool HasIdentity => false;

    /// <inheritdoc />
    public string? PackageFamilyName => null;

    /// <inheritdoc />
    public string? PackageFullName => null;

    /// <inheritdoc />
    public string? LocalApplicationDataPath => null;
}
