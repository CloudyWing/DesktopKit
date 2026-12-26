using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Store;

/// <summary>
/// 以 Win32 套件 API 偵測目前程序的 MSIX 套件身分。
/// </summary>
/// <remarks>
/// 不依賴 WPF，可用於主控台程式。
/// 沒有套件身分時不會讀取 <c>ApplicationData</c> 的目前執行個體與 <c>Package</c> 的目前套件，兩者在無身分時會擲出例外。
/// 偵測發生在 DI 建立之前，失敗時以 <see cref="Trace" /> 寫入警告。
/// </remarks>
public sealed unsafe partial class MsixPackageIdentity : IPackageIdentity {
    private const int AppModelErrorNoPackage = 15700;
    private const int ErrorInsufficientBuffer = 122;
    private const int ErrorSuccess = 0;

    private static readonly Lazy<MsixPackageIdentity> CurrentLazy = new(
        () => new MsixPackageIdentity(),
        LazyThreadSafetyMode.ExecutionAndPublication
    );

    private readonly Lazy<string?> localApplicationDataPath;

    private MsixPackageIdentity() {
        if (OperatingSystem.IsWindows()) {
            string? fullName = TryGetName(false, out bool failed);
            if (fullName is not null && !failed) {
                HasIdentity = true;
                PackageFullName = fullName;
                PackageFamilyName = TryGetName(true, out _);
            }
        }

        localApplicationDataPath = new Lazy<string?>(
            () => HasIdentity ? ReadLocalApplicationDataPath() : null,
            LazyThreadSafetyMode.ExecutionAndPublication
        );
    }

    /// <summary>
    /// 取得目前程序的套件身分；第一次存取時偵測，之後沿用同一個執行個體。
    /// </summary>
    public static MsixPackageIdentity Current => CurrentLazy.Value;

    /// <inheritdoc />
    public bool HasIdentity { get; }

    /// <inheritdoc />
    public string? PackageFamilyName { get; }

    /// <inheritdoc />
    public string? PackageFullName { get; }

    /// <inheritdoc />
    public string? LocalApplicationDataPath => localApplicationDataPath.Value;

    private static string? ReadLocalApplicationDataPath() {
        try {
            string cache = global::Windows.Storage.ApplicationData.Current.LocalCacheFolder.Path;
            return string.IsNullOrWhiteSpace(cache) ? null : Path.Combine(cache, "Local");
        } catch (Exception ex) {
            Trace.TraceWarning($"無法取得套件的 LocalCacheFolder，資料目錄退回傳統路徑：{ex.Message}");
            return null;
        }
    }

    private static string? TryGetName(bool family, out bool failed) {
        failed = false;
        uint length = 0;
        int result = family ? GetCurrentPackageFamilyName(&length, null) : GetCurrentPackageFullName(&length, null);
        if (result == AppModelErrorNoPackage) {
            return null;
        }

        if (result != ErrorInsufficientBuffer) {
            failed = true;
            Trace.TraceWarning($"套件身分偵測失敗，視為沒有套件身分，錯誤碼 {result}。");
            return null;
        }

        char[] buffer = new char[length];
        fixed (char* pointer = buffer) {
            result = family ? GetCurrentPackageFamilyName(&length, pointer) : GetCurrentPackageFullName(&length, pointer);
        }

        if (result != ErrorSuccess) {
            failed = true;
            Trace.TraceWarning($"套件身分偵測失敗，視為沒有套件身分，錯誤碼 {result}。");
            return null;
        }

        return new string(buffer, 0, (int)Math.Max(length, 1) - 1);
    }

    [LibraryImport("kernel32.dll")]
    private static partial int GetCurrentPackageFullName(uint* packageFullNameLength, char* packageFullName);

    [LibraryImport("kernel32.dll")]
    private static partial int GetCurrentPackageFamilyName(uint* packageFamilyNameLength, char* packageFamilyName);
}
