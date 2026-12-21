using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Recovery;

[TestFixture]
internal sealed class RenderFailureRestartArgumentsTests {
    [Test]
    public void Parse_NoRestartArguments_KeepsAllArgumentsAndReturnsNoValues() {
        ParsedRestartArguments result = RenderFailureRestartArguments.Parse(["--a", "value", "--start-minimized"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Remaining, Is.EqualTo(new[] { "--a", "value", "--start-minimized" }));
            Assert.That(result.PreviousProcessId, Is.Null);
            Assert.That(result.Trigger, Is.Null);
        }
    }

    [Test]
    public void Parse_EmptyArguments_ReturnsEmpty() {
        ParsedRestartArguments result = RenderFailureRestartArguments.Parse([]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Remaining, Is.Empty);
            Assert.That(result.PreviousProcessId, Is.Null);
            Assert.That(result.Trigger, Is.Null);
        }
    }

    [Test]
    public void Parse_NullArguments_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => RenderFailureRestartArguments.Parse(null!));
    }

    [Test]
    public void Parse_RestartArguments_RemovesThemAndKeepsOrderOfOthers() {
        ParsedRestartArguments result = RenderFailureRestartArguments.Parse([
            "--a",
            "--desktopkit-restart-after=1234",
            "--b",
            "--desktopkit-restart-trigger=unresponsive",
            "--c"
        ]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Remaining, Is.EqualTo(new[] { "--a", "--b", "--c" }));
            Assert.That(result.PreviousProcessId, Is.EqualTo(1234));
            Assert.That(result.Trigger, Is.EqualTo(RenderFailureTrigger.Unresponsive));
        }
    }

    [TestCase("exception", RenderFailureTrigger.Exception)]
    [TestCase("unresponsive", RenderFailureTrigger.Unresponsive)]
    public void Parse_KnownTrigger_ReturnsTrigger(string value, RenderFailureTrigger expected) {
        ParsedRestartArguments result = RenderFailureRestartArguments.Parse(["--desktopkit-restart-trigger=" + value]);

        Assert.That(result.Trigger, Is.EqualTo(expected));
    }

    [TestCase("crash")]
    [TestCase("Exception")]
    [TestCase("UNRESPONSIVE")]
    [TestCase("")]
    public void Parse_UnknownTrigger_ReturnsNullAndStillRemovesArgument(string value) {
        ParsedRestartArguments result = RenderFailureRestartArguments.Parse(["--desktopkit-restart-trigger=" + value]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Trigger, Is.Null);
            Assert.That(result.Remaining, Is.Empty);
        }
    }

    [TestCase("0")]
    [TestCase("-5")]
    [TestCase("+5")]
    [TestCase("abc")]
    [TestCase("")]
    [TestCase(" 5")]
    [TestCase("1.5")]
    [TestCase("99999999999")]
    public void Parse_InvalidProcessId_ReturnsNullAndStillRemovesArgument(string value) {
        ParsedRestartArguments result = RenderFailureRestartArguments.Parse(["--desktopkit-restart-after=" + value]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.PreviousProcessId, Is.Null);
            Assert.That(result.Remaining, Is.Empty);
        }
    }

    [Test]
    public void Parse_PrefixRepeated_LastOneWins() {
        ParsedRestartArguments result = RenderFailureRestartArguments.Parse([
            "--desktopkit-restart-after=1",
            "--desktopkit-restart-after=2",
            "--desktopkit-restart-trigger=exception",
            "--desktopkit-restart-trigger=unresponsive"
        ]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.PreviousProcessId, Is.EqualTo(2));
            Assert.That(result.Trigger, Is.EqualTo(RenderFailureTrigger.Unresponsive));
            Assert.That(result.Remaining, Is.Empty);
        }
    }

    [Test]
    public void Parse_LastRepeatedValueInvalid_ReturnsNull() {
        ParsedRestartArguments result = RenderFailureRestartArguments.Parse([
            "--desktopkit-restart-after=1",
            "--desktopkit-restart-after=abc"
        ]);

        Assert.That(result.PreviousProcessId, Is.Null);
    }

    [TestCase("--DesktopKit-Restart-After=1")]
    [TestCase("--desktopkit-restart-after")]
    [TestCase("--restart-after=1")]
    [TestCase("desktopkit-restart-after=1")]
    public void Parse_NonMatchingPrefix_KeepsArgument(string argument) {
        ParsedRestartArguments result = RenderFailureRestartArguments.Parse([argument]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Remaining, Is.EqualTo(new[] { argument }));
            Assert.That(result.PreviousProcessId, Is.Null);
        }
    }

    [Test]
    public void Build_NotMinimized_AppendsProcessIdAndTriggerAfterOriginalArguments() {
        IReadOnlyList<string> result = RenderFailureRestartArguments.Build(
            ["--route=/home", "x y"],
            4321,
            RenderFailureTrigger.Exception,
            false,
            "--start-minimized"
        );

        Assert.That(result, Is.EqualTo(new[] {
            "--route=/home",
            "x y",
            "--desktopkit-restart-after=4321",
            "--desktopkit-restart-trigger=exception"
        }));
    }

    [Test]
    public void Build_Minimized_AppendsStartMinimizedLast() {
        IReadOnlyList<string> result = RenderFailureRestartArguments.Build(
            ["--a"],
            1,
            RenderFailureTrigger.Unresponsive,
            true,
            "--start-minimized"
        );

        Assert.That(result, Is.EqualTo(new[] {
            "--a",
            "--desktopkit-restart-after=1",
            "--desktopkit-restart-trigger=unresponsive",
            "--start-minimized"
        }));
    }

    [Test]
    public void Build_OriginalHasStartMinimizedAndNotMinimized_RemovesIt() {
        IReadOnlyList<string> result = RenderFailureRestartArguments.Build(
            ["--start-minimized", "--a", "--start-minimized"],
            1,
            RenderFailureTrigger.Exception,
            false,
            "--start-minimized"
        );

        Assert.That(result, Does.Not.Contain("--start-minimized"));
        Assert.That(result[0], Is.EqualTo("--a"));
    }

    [Test]
    public void Build_OriginalHasStartMinimizedAndMinimized_KeepsExactlyOne() {
        IReadOnlyList<string> result = RenderFailureRestartArguments.Build(
            ["--start-minimized", "--a"],
            1,
            RenderFailureTrigger.Exception,
            true,
            "--start-minimized"
        );

        Assert.That(result.Count(argument => argument == "--start-minimized"), Is.EqualTo(1));
        Assert.That(result[^1], Is.EqualTo("--start-minimized"));
    }

    [Test]
    public void Build_CustomStartMinimizedArgument_UsesCustomNameAndIgnoresDefaultName() {
        IReadOnlyList<string> result = RenderFailureRestartArguments.Build(
            ["--tray", "--start-minimized"],
            1,
            RenderFailureTrigger.Exception,
            true,
            "--tray"
        );

        Assert.That(result, Is.EqualTo(new[] {
            "--start-minimized",
            "--desktopkit-restart-after=1",
            "--desktopkit-restart-trigger=exception",
            "--tray"
        }));
    }

    [Test]
    public void Build_UndefinedTrigger_ThrowsArgumentOutOfRangeException() {
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderFailureRestartArguments.Build(
            [],
            1,
            (RenderFailureTrigger)99,
            false,
            "--start-minimized"
        ));
    }

    [Test]
    public void Build_ThenParse_RestoresOriginalArgumentsProcessIdAndTrigger() {
        IReadOnlyList<string> built = RenderFailureRestartArguments.Build(
            ["--a", "b"],
            777,
            RenderFailureTrigger.Unresponsive,
            false,
            "--start-minimized"
        );

        ParsedRestartArguments parsed = RenderFailureRestartArguments.Parse(built);

        using (Assert.EnterMultipleScope()) {
            Assert.That(parsed.Remaining, Is.EqualTo(new[] { "--a", "b" }));
            Assert.That(parsed.PreviousProcessId, Is.EqualTo(777));
            Assert.That(parsed.Trigger, Is.EqualTo(RenderFailureTrigger.Unresponsive));
        }
    }

    [Test]
    [TestCase(@"C:\Program Files\dotnet\dotnet.exe")]
    [TestCase(@"C:\Program Files\dotnet\DOTNET.EXE")]
    public void PrependEntryAssemblyForDotnetHost_DotnetHost_PutsEntryAssemblyFirst(string processPath) {
        IReadOnlyList<string> result = RenderFailureRestartArguments.PrependEntryAssemblyForDotnetHost(
            ["--a", "b"],
            processPath,
            @"D:\App\App.dll"
        );

        Assert.That(result, Is.EqualTo(new[] { @"D:\App\App.dll", "--a", "b" }));
    }

    [Test]
    public void PrependEntryAssemblyForDotnetHost_AppHostExecutable_ReturnsArgumentsUnchanged() {
        string[] arguments = ["--a", "b"];

        IReadOnlyList<string> result = RenderFailureRestartArguments.PrependEntryAssemblyForDotnetHost(
            arguments,
            @"D:\App\App.exe",
            @"D:\App\App.dll"
        );

        Assert.That(result, Is.EqualTo(arguments));
    }

    [Test]
    [TestCase(null, @"D:\App\App.dll")]
    [TestCase(@"C:\Program Files\dotnet\dotnet.exe", null)]
    [TestCase(@"C:\Program Files\dotnet\dotnet.exe", "")]
    public void PrependEntryAssemblyForDotnetHost_MissingPath_ReturnsArgumentsUnchanged(string? processPath, string? entryAssemblyPath) {
        string[] arguments = ["--a"];

        IReadOnlyList<string> result = RenderFailureRestartArguments.PrependEntryAssemblyForDotnetHost(
            arguments,
            processPath,
            entryAssemblyPath
        );

        Assert.That(result, Is.EqualTo(arguments));
    }

    [Test]
    public void PrependEntryAssemblyForDotnetHost_NullArguments_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => RenderFailureRestartArguments.PrependEntryAssemblyForDotnetHost(
            null!,
            @"C:\Program Files\dotnet\dotnet.exe",
            @"D:\App\App.dll"
        ));
    }
}
