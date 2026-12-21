using System.IO;
namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 讀取 UI 測試支援的環境變數並判定各功能是否啟用的結果。
/// </summary>
internal sealed class TestSupportEnvironment {
    private TestSupportEnvironment(string? userDataDirectory, string? startupMarkerPath, IReadOnlyList<string> invalidVariables) {
        UserDataDirectory = userDataDirectory;
        StartupMarkerPath = startupMarkerPath;
        InvalidVariables = invalidVariables;
    }

    /// <summary>
    /// 取得導向的使用者資料目錄完整路徑；未啟用時為 <see langword="null" />。
    /// </summary>
    internal string? UserDataDirectory { get; }

    /// <summary>
    /// 取得啟動完成標記檔的完整路徑；未啟用時為 <see langword="null" />。
    /// </summary>
    internal string? StartupMarkerPath { get; }

    /// <summary>
    /// 取得值不是完整路徑而被視為未啟用的環境變數名稱。
    /// </summary>
    internal IReadOnlyList<string> InvalidVariables { get; }

    internal bool IsUserDataDirectoryRedirected => UserDataDirectory is not null;

    internal bool IsStartupMarkerEnabled => StartupMarkerPath is not null;

    internal static TestSupportEnvironment Disabled { get; } = new(null, null, []);

    internal static TestSupportEnvironment Read(DesktopAppTestSupportOptions options, Func<string, string?> getVariable) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(getVariable);

        List<string> invalid = [];
        string? userDataDirectory = ReadPath(options.UserDataDirectoryVariable, getVariable, invalid);
        string? markerPath = ReadPath(options.StartupMarkerVariable, getVariable, invalid);
        return new TestSupportEnvironment(userDataDirectory, markerPath, invalid);
    }

    private static string? ReadPath(string variableName, Func<string, string?> getVariable, List<string> invalid) {
        if (string.IsNullOrWhiteSpace(variableName)) {
            return null;
        }

        string? value = getVariable(variableName);
        if (string.IsNullOrWhiteSpace(value)) {
            return null;
        }

        if (!Path.IsPathFullyQualified(value)) {
            invalid.Add(variableName);
            return null;
        }

        return Path.GetFullPath(value);
    }
}
