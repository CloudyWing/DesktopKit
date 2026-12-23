using System.IO;
using CloudyWing.DesktopKit.Testing.Desktop;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing.Desktop;

[TestFixture]
internal sealed class DesktopAppStartInfoFactoryTests {
    private static readonly string Executable = Path.Combine(Path.GetTempPath(), "dk-app", "App.exe");

    [Test]
    public void Create_Default_SetsDataDirectoryAndMarkerVariables() {
        DesktopAppLaunchOptions options = new() { ExecutablePath = Executable };

        System.Diagnostics.ProcessStartInfo result = DesktopAppStartInfoFactory.Create(options, @"C:\data", @"C:\marker.json");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Environment["DESKTOPKIT_USER_DATA_DIRECTORY"], Is.EqualTo(@"C:\data"));
            Assert.That(result.Environment["DESKTOPKIT_STARTUP_MARKER"], Is.EqualTo(@"C:\marker.json"));
        }
    }

    [Test]
    public void Create_CustomVariableNames_UsesThem() {
        DesktopAppLaunchOptions options = new() {
            ExecutablePath = Executable,
            UserDataDirectoryVariable = "APP_DATA",
            StartupMarkerVariable = "APP_MARKER"
        };

        System.Diagnostics.ProcessStartInfo result = DesktopAppStartInfoFactory.Create(options, @"C:\data", @"C:\marker.json");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Environment["APP_DATA"], Is.EqualTo(@"C:\data"));
            Assert.That(result.Environment["APP_MARKER"], Is.EqualTo(@"C:\marker.json"));
        }
    }

    [Test]
    public void Create_ExtraVariables_AddsThem() {
        DesktopAppLaunchOptions options = new() { ExecutablePath = Executable, Arguments = ["--a", "b c"] };
        options.EnvironmentVariables["EXTRA"] = "1";

        System.Diagnostics.ProcessStartInfo result = DesktopAppStartInfoFactory.Create(options, @"C:\data", @"C:\marker.json");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Environment["EXTRA"], Is.EqualTo("1"));
            Assert.That(result.ArgumentList, Is.EqualTo(new[] { "--a", "b c" }));
        }
    }

    [Test]
    public void Create_Always_DisablesShellExecuteAndUsesExecutableDirectory() {
        DesktopAppLaunchOptions options = new() { ExecutablePath = Executable };

        System.Diagnostics.ProcessStartInfo result = DesktopAppStartInfoFactory.Create(options, @"C:\data", @"C:\marker.json");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.UseShellExecute, Is.False);
            Assert.That(result.WorkingDirectory, Is.EqualTo(Path.GetDirectoryName(Executable)));
            Assert.That(result.FileName, Is.EqualTo(Executable));
        }
    }

    [Test]
    public void CreateForActivation_Always_KeepsExecutableAndEnvironmentWithoutArguments() {
        DesktopAppLaunchOptions options = new() { ExecutablePath = Executable, Arguments = ["--start-minimized"] };
        options.EnvironmentVariables["EXTRA"] = "1";
        System.Diagnostics.ProcessStartInfo source = DesktopAppStartInfoFactory.Create(options, @"C:\data", @"C:\marker.json");

        System.Diagnostics.ProcessStartInfo result = DesktopAppStartInfoFactory.CreateForActivation(source);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.ArgumentList, Is.Empty);
            Assert.That(result.Arguments, Is.Empty);
            Assert.That(result.FileName, Is.EqualTo(source.FileName));
            Assert.That(result.WorkingDirectory, Is.EqualTo(source.WorkingDirectory));
            Assert.That(result.UseShellExecute, Is.False);
            Assert.That(result.Environment, Is.EquivalentTo(source.Environment));
            Assert.That(source.ArgumentList, Is.EqualTo(new[] { "--start-minimized" }));
        }
    }

    [Test]
    public void DefaultVariableNames_MatchHostingDefaults() {
        DesktopAppLaunchOptions launch = new() { ExecutablePath = Executable };
        DesktopAppTestSupportOptions hosting = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(launch.UserDataDirectoryVariable, Is.EqualTo(hosting.UserDataDirectoryVariable));
            Assert.That(launch.StartupMarkerVariable, Is.EqualTo(hosting.StartupMarkerVariable));
        }
    }
}
