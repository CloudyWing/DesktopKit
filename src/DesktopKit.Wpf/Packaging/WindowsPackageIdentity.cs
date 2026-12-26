using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Store;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 Win32 套件 API 偵測目前程序的 MSIX 套件身分。
/// </summary>
/// <remarks>
/// 偵測由 <see cref="MsixPackageIdentity" /> 執行，兩者回傳的值相同。不需要 WPF 的程式可以直接使用 <see cref="MsixPackageIdentity" />。
/// </remarks>
public sealed class WindowsPackageIdentity : IPackageIdentity {
    private static readonly Lazy<WindowsPackageIdentity> CurrentLazy = new(
        () => new WindowsPackageIdentity(MsixPackageIdentity.Current),
        LazyThreadSafetyMode.ExecutionAndPublication
    );

    private readonly MsixPackageIdentity identity;

    private WindowsPackageIdentity(MsixPackageIdentity identity) {
        this.identity = identity;
    }

    /// <summary>
    /// 取得目前程序的套件身分；第一次存取時偵測，之後沿用同一個執行個體。
    /// </summary>
    public static WindowsPackageIdentity Current => CurrentLazy.Value;

    /// <inheritdoc />
    public bool HasIdentity => identity.HasIdentity;

    /// <inheritdoc />
    public string? PackageFamilyName => identity.PackageFamilyName;

    /// <inheritdoc />
    public string? PackageFullName => identity.PackageFullName;

    /// <inheritdoc />
    public string? LocalApplicationDataPath => identity.LocalApplicationDataPath;
}
