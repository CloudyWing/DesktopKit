using System.IO;
using System.Security;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
public sealed class StartupRegistrationTests {
    private const string ExePath = @"C:\Program Files\App\app.exe";

    private FakeStore store = null!;
    private ListLogger<StartupRegistration> logger = null!;

    [SetUp]
    public void SetUp() {
        store = new FakeStore();
        logger = new ListLogger<StartupRegistration>();
    }

    [Test]
    public void GetState_NoValue_ReturnsNotRegistered() {
        StartupRegistration sut = CreateSut();

        Assert.That(sut.GetState(), Is.EqualTo(StartupRegistrationState.NotRegistered));
    }

    [Test]
    public void TryEnable_WritesExpectedCommandUnderValueNameAndReturnsTrue() {
        StartupRegistration sut = CreateSut(arguments: ["--start-minimized"]);

        bool result = sut.TryEnable();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(store.Values["App.Name"], Is.EqualTo("\"C:\\Program Files\\App\\app.exe\" --start-minimized"));
            Assert.That(logger.Of(LogLevel.Information).Any(entry => entry.EventId.Id == 4841), Is.True);
        }
    }

    [Test]
    public void GetState_AfterEnable_ReturnsRegistered() {
        StartupRegistration sut = CreateSut();
        sut.TryEnable();
        store.Values["App.Name"] = store.Values["App.Name"].ToUpperInvariant();

        Assert.That(sut.GetState(), Is.EqualTo(StartupRegistrationState.Registered));
    }

    [Test]
    public void TryDisable_ValueExists_DeletesAndReturnsTrue() {
        StartupRegistration sut = CreateSut();
        sut.TryEnable();

        bool result = sut.TryDisable();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(store.Values, Is.Empty);
            Assert.That(logger.Of(LogLevel.Information).Any(entry => entry.EventId.Id == 4842), Is.True);
        }
    }

    [Test]
    public void TryDisable_ValueMissing_ReturnsTrue() {
        StartupRegistration sut = CreateSut();

        Assert.That(sut.TryDisable(), Is.True);
    }

    [Test]
    public void TryEnable_ExistingDifferentValue_Overwrites() {
        store.Values["App.Name"] = "\"D:\\old\\app.exe\"";
        StartupRegistration sut = CreateSut();

        sut.TryEnable();

        Assert.That(store.Values["App.Name"], Is.EqualTo("\"C:\\Program Files\\App\\app.exe\""));
    }

    [Test]
    public void GetState_ValueWithDifferentCommand_ReturnsRegisteredWithDifferentCommand() {
        store.Values["App.Name"] = "\"D:\\old\\app.exe\"";
        StartupRegistration sut = CreateSut();

        Assert.That(sut.GetState(), Is.EqualTo(StartupRegistrationState.RegisteredWithDifferentCommand));
    }

    [Test]
    public void TryEnable_UsesProcessPathWhenExecutablePathIsNull() {
        StartupRegistration sut = new(
            new StartupRegistrationOptions { ValueName = "App.Name" },
            store,
            () => @"E:\tools\host.exe",
            logger
        );

        sut.TryEnable();

        Assert.That(store.Values["App.Name"], Is.EqualTo("\"E:\\tools\\host.exe\""));
    }

    [Test]
    public void TryEnable_ExplicitExecutablePath_OverridesProcessPath() {
        StartupRegistration sut = new(
            new StartupRegistrationOptions { ValueName = "App.Name", ExecutablePath = @"D:\app\app.exe" },
            store,
            () => @"C:\dotnet\dotnet.exe",
            logger
        );

        sut.TryEnable();

        Assert.That(store.Values["App.Name"], Is.EqualTo("\"D:\\app\\app.exe\""));
    }

    [TestCaseSource(nameof(InvalidOptions))]
    public void Constructor_InvalidOptions_ThrowsArgumentException(string valueName, string?[] arguments) {
        Assert.Throws<ArgumentException>(() => CreateSut(valueName, arguments!));
    }

    [Test]
    public void Constructor_NullOptions_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => new StartupRegistration(null!));
    }

    [TestCase(null)]
    [TestCase("app.exe")]
    [TestCase(@"C:\Program Files\dotnet\dotnet.exe")]
    [TestCase(@"C:\Program Files\dotnet\DOTNET.EXE")]
    public void TryEnable_ProcessPathNullOrRelativeOrDotnetHost_ThrowsInvalidOperationException(string? processPath) {
        StartupRegistration sut = CreateSut(processPath: processPath);

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<InvalidOperationException>(() => sut.TryEnable());
            Assert.That(store.Values, Is.Empty);
        }
    }

    [Test]
    public void TryEnable_CommandOver260Characters_ThrowsInvalidOperationExceptionAndDoesNotWrite() {
        // 命令列 = 引號包住的路徑 + 空白 + 參數；調整參數長度使總長度剛好 260 與 261。
        string path = @"C:\app.exe";
        int baseLength = StartupCommandLine.Build(path, []).Length + 1;
        StartupRegistration exact = CreateSut(arguments: [new string('a', 260 - baseLength)], processPath: path);
        StartupRegistration over = CreateSut(arguments: [new string('a', 261 - baseLength)], processPath: path);

        bool exactResult = exact.TryEnable();
        int writesAfterExact = store.WriteCount;

        using (Assert.EnterMultipleScope()) {
            Assert.That(exactResult, Is.True);
            Assert.Throws<InvalidOperationException>(() => over.TryEnable());
            Assert.That(store.WriteCount, Is.EqualTo(writesAfterExact));
        }
    }

    [Test]
    public void TryEnable_StoreThrowsUnauthorizedAccess_ReturnsFalseAndLogsEvent4843() {
        store.WriteFailure = new UnauthorizedAccessException();
        StartupRegistration sut = CreateSut();

        bool result = sut.TryEnable();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4843), Is.EqualTo(1));
        }
    }

    [Test]
    public void TryDisable_StoreThrowsSecurityException_ReturnsFalse() {
        store.DeleteFailure = new SecurityException();
        StartupRegistration sut = CreateSut();

        Assert.That(sut.TryDisable(), Is.False);
    }

    [Test]
    public async Task EnableAsync_Succeeds_ReturnsRegisteredAsync() {
        IStartupRegistration sut = CreateSut();

        StartupRegistrationState state = await sut.EnableAsync();

        Assert.That(state, Is.EqualTo(StartupRegistrationState.Registered));
    }

    [Test]
    public async Task EnableAsync_StoreRejectsWrite_ReturnsUnknownInsteadOfNotRegisteredAsync() {
        store.WriteFailure = new UnauthorizedAccessException();
        IStartupRegistration sut = CreateSut();

        StartupRegistrationState state = await sut.EnableAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(state, Is.EqualTo(StartupRegistrationState.Unknown));
            Assert.That(store.Values, Is.Empty);
        }
    }

    [Test]
    public async Task DisableAsync_Succeeds_ReturnsNotRegisteredAsync() {
        IStartupRegistration sut = CreateSut();
        await sut.EnableAsync();

        StartupRegistrationState state = await sut.DisableAsync();

        Assert.That(state, Is.EqualTo(StartupRegistrationState.NotRegistered));
    }

    [Test]
    public async Task DisableAsync_StoreRejectsDelete_ReturnsUnknownInsteadOfRegisteredAsync() {
        IStartupRegistration sut = CreateSut();
        await sut.EnableAsync();
        store.DeleteFailure = new SecurityException();

        StartupRegistrationState state = await sut.DisableAsync();

        Assert.That(state, Is.EqualTo(StartupRegistrationState.Unknown));
    }

    [Test]
    public void EnableAsync_ExecutablePathInvalid_ReturnsFaultedTaskInsteadOfThrowingSynchronously() {
        IStartupRegistration sut = CreateSut(processPath: null);
        Task<StartupRegistrationState>? task = null;

        Assert.DoesNotThrow(() => task = sut.EnableAsync());

        Assert.ThrowsAsync<InvalidOperationException>(async () => await task!);
    }

    [Test]
    public void GetState_StoreThrowsIOException_ReturnsUnknownAndLogsEvent4844() {
        store.ReadFailure = new IOException();
        StartupRegistration sut = CreateSut();

        StartupRegistrationState state = sut.GetState();

        using (Assert.EnterMultipleScope()) {
            Assert.That(state, Is.EqualTo(StartupRegistrationState.Unknown));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4844), Is.EqualTo(1));
        }
    }

    [Test]
    public void GetState_StoreReturnsNonString_ReturnsUnknownAndLogsEvent4844() {
        store.NonStringValues.Add("App.Name");
        StartupRegistration sut = CreateSut();

        StartupRegistrationState state = sut.GetState();

        using (Assert.EnterMultipleScope()) {
            Assert.That(state, Is.EqualTo(StartupRegistrationState.Unknown));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4844), Is.EqualTo(1));
        }
    }

    private static IEnumerable<TestCaseData> InvalidOptions() {
        yield return new TestCaseData("", Array.Empty<string>()).SetArgDisplayNames("ValueName 空字串");
        yield return new TestCaseData("   ", Array.Empty<string>()).SetArgDisplayNames("ValueName 空白");
        yield return new TestCaseData("a\\b", Array.Empty<string>()).SetArgDisplayNames("ValueName 含反斜線");
        yield return new TestCaseData("a\u0001b", Array.Empty<string>()).SetArgDisplayNames("ValueName 含控制字元");
        yield return new TestCaseData("App.Name", new string?[] { null }).SetArgDisplayNames("Arguments 含 null");
        yield return new TestCaseData("App.Name", new[] { "a\nb" }).SetArgDisplayNames("Arguments 含換行");
    }

    private StartupRegistration CreateSut(
        string valueName = "App.Name",
        string[]? arguments = null,
        string? processPath = ExePath
    ) {
        return new StartupRegistration(
            new StartupRegistrationOptions { ValueName = valueName, Arguments = arguments ?? [] },
            store,
            () => processPath,
            logger
        );
    }

    private sealed class FakeStore : IRunKeyStore {
        public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

        public HashSet<string> NonStringValues { get; } = [];

        public Exception? ReadFailure { get; set; }

        public Exception? WriteFailure { get; set; }

        public Exception? DeleteFailure { get; set; }

        public int WriteCount { get; private set; }

        public string? Read(string valueName) {
            if (ReadFailure is not null) {
                throw ReadFailure;
            }

            return Values.GetValueOrDefault(valueName);
        }

        public bool Exists(string valueName) {
            return Values.ContainsKey(valueName) || NonStringValues.Contains(valueName);
        }

        public void Write(string valueName, string command) {
            if (WriteFailure is not null) {
                throw WriteFailure;
            }

            WriteCount++;
            Values[valueName] = command;
        }

        public void Delete(string valueName) {
            if (DeleteFailure is not null) {
                throw DeleteFailure;
            }

            Values.Remove(valueName);
        }
    }
}
