using System.Diagnostics;

namespace CloudyWing.DesktopKit.Testing.Desktop;

/// <summary>
/// 建立啟動受測 App 的 <see cref="ProcessStartInfo" />。
/// </summary>
internal static class DesktopAppStartInfoFactory {
    internal static ProcessStartInfo Create(DesktopAppLaunchOptions options, string dataDirectory, string markerPath) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(markerPath);

        string executable = Path.GetFullPath(options.ExecutablePath);
        ProcessStartInfo startInfo = new(executable) {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(executable) ?? ""
        };

        foreach (string argument in options.Arguments) {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment[options.UserDataDirectoryVariable] = dataDirectory;
        startInfo.Environment[options.StartupMarkerVariable] = markerPath;
        foreach (KeyValuePair<string, string> variable in options.EnvironmentVariables) {
            startInfo.Environment[variable.Key] = variable.Value;
        }

        return startInfo;
    }

    // 還原隱藏視窗用的第二個執行個體：同一個執行檔與環境變數、不帶參數，與使用者再次開啟 App 相同。
    // 由第一份啟動資訊複製，不再次列舉呼叫端的參數與環境變數。
    internal static ProcessStartInfo CreateForActivation(ProcessStartInfo source) {
        ArgumentNullException.ThrowIfNull(source);

        ProcessStartInfo startInfo = new(source.FileName) {
            UseShellExecute = source.UseShellExecute,
            WorkingDirectory = source.WorkingDirectory
        };

        startInfo.Environment.Clear();
        foreach (KeyValuePair<string, string?> variable in source.Environment) {
            startInfo.Environment[variable.Key] = variable.Value;
        }

        return startInfo;
    }
}
