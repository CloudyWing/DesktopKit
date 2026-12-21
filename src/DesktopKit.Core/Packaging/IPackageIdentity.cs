namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 描述目前程序是否以 MSIX 套件身分執行，以及該套件對本機應用程式資料的實際落點。
/// </summary>
public interface IPackageIdentity {
    /// <summary>
    /// 取得一個值，用以指出目前程序是否具有套件身分。
    /// </summary>
    bool HasIdentity { get; }

    /// <summary>
    /// 取得套件系列名稱；沒有套件身分時為 <see langword="null" />。
    /// </summary>
    string? PackageFamilyName { get; }

    /// <summary>
    /// 取得套件完整名稱；沒有套件身分時為 <see langword="null" />。
    /// </summary>
    string? PackageFullName { get; }

    /// <summary>
    /// 取得 MSIX 對 <c>%LOCALAPPDATA%</c> 寫入的實際落點（<c>&lt;LocalCacheFolder&gt;\Local</c>）；沒有套件身分或無法取得時為 <see langword="null" />。
    /// </summary>
    string? LocalApplicationDataPath { get; }
}
