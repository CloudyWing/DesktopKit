using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
public sealed class StartupCommandLineTests {
    [Test]
    public void Build_PathOnly_QuotesPath() {
        string result = StartupCommandLine.Build(@"C:\Program Files\App\app.exe", []);

        Assert.That(result, Is.EqualTo("\"C:\\Program Files\\App\\app.exe\""));
    }

    [Test]
    public void Build_SimpleArguments_AppendedUnquoted() {
        string result = StartupCommandLine.Build(@"C:\app.exe", ["--start-minimized", "--x=1"]);

        Assert.That(result, Is.EqualTo("\"C:\\app.exe\" --start-minimized --x=1"));
    }

    [Test]
    public void Build_ArgumentWithSpaces_Quoted() {
        string result = StartupCommandLine.Build(@"C:\app.exe", ["a b"]);

        Assert.That(result, Is.EqualTo("\"C:\\app.exe\" \"a b\""));
    }

    [TestCase("a\"b", "\"a\\\"b\"")]
    [TestCase(@"C:\dir with space\", "\"C:\\dir with space\\\\\"")]
    [TestCase(@"\\", @"\\")]
    [TestCase("x\\\"y", "\"x\\\\\\\"y\"")]
    public void Build_ArgumentWithQuoteAndTrailingBackslashes_EscapedPerCommandLineToArgvW(string argument, string expected) {
        string result = StartupCommandLine.Build(@"C:\app.exe", [argument]);

        Assert.That(result, Is.EqualTo("\"C:\\app.exe\" " + expected));
    }

    [Test]
    public void Build_EmptyArgument_EmitsEmptyQuotes() {
        string result = StartupCommandLine.Build(@"C:\app.exe", [""]);

        Assert.That(result, Is.EqualTo("\"C:\\app.exe\" \"\""));
    }
}
