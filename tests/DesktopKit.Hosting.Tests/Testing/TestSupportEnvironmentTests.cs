using System.IO;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing;

[TestFixture]
internal sealed class TestSupportEnvironmentTests {
    private static readonly string DataPath = Path.Combine(Path.GetTempPath(), "dk-data");
    private static readonly string MarkerPath = Path.Combine(Path.GetTempPath(), "dk-marker", "marker.json");

    [Test]
    public void Read_VariablesUnset_DisablesBoth() {
        TestSupportEnvironment sut = TestSupportEnvironment.Read(new DesktopAppTestSupportOptions(), _ => null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsUserDataDirectoryRedirected, Is.False);
            Assert.That(sut.IsStartupMarkerEnabled, Is.False);
            Assert.That(sut.InvalidVariables, Is.Empty);
        }
    }

    [Test]
    public void Read_Whitespace_DisablesBoth() {
        TestSupportEnvironment sut = TestSupportEnvironment.Read(new DesktopAppTestSupportOptions(), _ => "   ");

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsUserDataDirectoryRedirected, Is.False);
            Assert.That(sut.IsStartupMarkerEnabled, Is.False);
            Assert.That(sut.InvalidVariables, Is.Empty);
        }
    }

    [Test]
    public void Read_FullyQualifiedPaths_EnablesBoth() {
        TestSupportEnvironment sut = TestSupportEnvironment.Read(
            new DesktopAppTestSupportOptions(),
            name => name == "DESKTOPKIT_USER_DATA_DIRECTORY" ? DataPath : MarkerPath
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.UserDataDirectory, Is.EqualTo(Path.GetFullPath(DataPath)));
            Assert.That(sut.StartupMarkerPath, Is.EqualTo(Path.GetFullPath(MarkerPath)));
            Assert.That(sut.IsUserDataDirectoryRedirected, Is.True);
            Assert.That(sut.IsStartupMarkerEnabled, Is.True);
        }
    }

    [Test]
    public void Read_RelativePath_DisablesAndReportsVariableName() {
        TestSupportEnvironment sut = TestSupportEnvironment.Read(
            new DesktopAppTestSupportOptions(),
            name => name == "DESKTOPKIT_USER_DATA_DIRECTORY" ? @"relative\data" : null
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsUserDataDirectoryRedirected, Is.False);
            Assert.That(sut.InvalidVariables, Is.EqualTo(new[] { "DESKTOPKIT_USER_DATA_DIRECTORY" }));
        }
    }

    [Test]
    public void Read_CustomVariableNames_UsesThem() {
        DesktopAppTestSupportOptions options = new() {
            UserDataDirectoryVariable = "APP_DATA",
            StartupMarkerVariable = "APP_MARKER"
        };

        TestSupportEnvironment sut = TestSupportEnvironment.Read(
            options,
            name => name switch {
                "APP_DATA" => DataPath,
                "APP_MARKER" => MarkerPath,
                _ => null
            }
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsUserDataDirectoryRedirected, Is.True);
            Assert.That(sut.IsStartupMarkerEnabled, Is.True);
        }
    }
}
