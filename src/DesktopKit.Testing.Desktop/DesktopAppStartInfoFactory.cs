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
}
