using System.IO;
using CloudyWing.DesktopKit.Hosting.Tests.Flow;

namespace CloudyWing.DesktopKit.Hosting.Tests.Support;

/// <summary>
/// 建立測試用 <see cref="DesktopApp" /> 的輔助方法。
/// </summary>
internal static class HostTestHelpers {
    internal static DesktopApp CreateApp(Action<DesktopAppOptions>? configure = null) {
        DesktopAppOptions options = new() {
            AppId = "Test.Host",
            RootComponentType = typeof(TestRootComponent)
        };
        configure?.Invoke(options);
        return new DesktopApp(options, new FakeDesktopAppRuntime());
    }

    internal static TestSupportEnvironment Environment(string? userDataDirectory = null, string? markerPath = null) {
        Dictionary<string, string?> variables = new(StringComparer.Ordinal) {
            ["DESKTOPKIT_USER_DATA_DIRECTORY"] = userDataDirectory,
            ["DESKTOPKIT_STARTUP_MARKER"] = markerPath
        };
        return TestSupportEnvironment.Read(new DesktopAppTestSupportOptions(), name => variables.GetValueOrDefault(name));
    }

    internal static string CreateTemporaryDirectory() {
        string path = Path.Combine(Path.GetTempPath(), "DesktopKit.Hosting.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
