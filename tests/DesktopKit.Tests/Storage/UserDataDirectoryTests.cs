using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class UserDataDirectoryTests {
    private string workDirectory = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public void FullPath_DefaultOptions_IsLocalAppDataCombinedWithAppNameDataFolder() {
        UserDataDirectory directory = new("DesktopKitTests.App");

        Assert.That(
            directory.FullPath,
            Is.EqualTo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopKitTests.App.Data"))
        );
        Assert.That(Directory.Exists(directory.FullPath), Is.False);
    }

    [Test]
    public void FullPath_DefaultOptions_FolderNameIsAppNameWithDataSuffixAndSubdirectoryResolvesInside() {
        string baseRoot = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

        UserDataDirectory defaultDirectory = new("DesktopKitTests.App");
        UserDataDirectory nestedDirectory = new("DesktopKitTests.App", new UserDataDirectoryOptions { Subdirectory = "data" });

        using (Assert.EnterMultipleScope()) {
            Assert.That(Path.GetFileName(defaultDirectory.FullPath), Is.EqualTo("DesktopKitTests.App.Data"));
            Assert.That(Path.GetDirectoryName(defaultDirectory.FullPath), Is.EqualTo(Path.TrimEndingDirectorySeparator(baseRoot)));
            Assert.That(nestedDirectory.FullPath, Is.EqualTo(Path.Combine(defaultDirectory.FullPath, "data")));
        }
    }

    [Test]
    public void FullPath_WithSubdirectory_IsNestedUnderAppName() {
        UserDataDirectory directory = new("DesktopKitTests.App", new UserDataDirectoryOptions { Subdirectory = "data" });

        Assert.That(
            directory.FullPath,
            Is.EqualTo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopKitTests.App.Data", "data"))
        );
    }

    [Test]
    public void FullPath_LocalApplicationDataRoot_StartsFromThatRoot() {
        string root = Path.Combine(workDirectory, "LocalCache", "Local");

        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { LocalApplicationDataRoot = root }
        );

        Assert.That(directory.FullPath, Is.EqualTo(Path.Combine(root, "DesktopKitTests.App.Data")));
    }

    [Test]
    public void FullPath_LocalApplicationDataRootWithSubdirectory_AppendsSubdirectory() {
        string root = Path.Combine(workDirectory, "LocalCache", "Local");

        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { LocalApplicationDataRoot = root, Subdirectory = "data" }
        );

        Assert.That(directory.FullPath, Is.EqualTo(Path.Combine(root, "DesktopKitTests.App.Data", "data")));
    }

    [Test]
    public void FullPath_LocalApplicationDataRootAndRootOverride_UsesRootOverride() {
        string root = Path.Combine(workDirectory, "LocalCache", "Local");
        string overridePath = Path.Combine(workDirectory, "override");

        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { LocalApplicationDataRoot = root, RootOverride = overridePath }
        );

        Assert.That(directory.FullPath, Is.EqualTo(Path.GetFullPath(overridePath)));
    }

    [Test]
    public void Constructor_LocalApplicationDataRootNotFullyQualified_ThrowsArgumentException() {
        Assert.Throws<ArgumentException>(() => new UserDataDirectory(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { LocalApplicationDataRoot = "relative" }
        ));
    }

    [Test]
    public void FullPath_RootOverride_IgnoresAppNameAndSubdirectory() {
        string overridePath = Path.Combine(workDirectory, "custom", "..", "final");

        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = overridePath, Subdirectory = "data" }
        );

        Assert.That(directory.FullPath, Is.EqualTo(Path.GetFullPath(overridePath)));
    }

    [Test]
    public void EnsureCreated_MissingDirectory_CreatesItAndIsIdempotentWithoutTouchingFiles() {
        string path = Path.Combine(workDirectory, "data");
        UserDataDirectory directory = new("DesktopKitTests.App", new UserDataDirectoryOptions { RootOverride = path });
        Assert.That(Directory.Exists(path), Is.False);

        string first = directory.EnsureCreated();
        File.WriteAllText(Path.Combine(path, "keep.txt"), "keep");
        string second = directory.EnsureCreated();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(path));
            Assert.That(second, Is.EqualTo(path));
            Assert.That(File.ReadAllText(Path.Combine(path, "keep.txt")), Is.EqualTo("keep"));
        }
    }

    [Test]
    [SupportedOSPlatform("windows")]
    public void EnsureCreated_DefaultOptions_DoesNotApplyAcl() {
        Assume.That(OperatingSystem.IsWindows());
        string path = Path.Combine(workDirectory, "data");
        UserDataDirectory directory = new("DesktopKitTests.App", new UserDataDirectoryOptions { RootOverride = path });

        directory.EnsureCreated();

        Assert.That(new DirectoryInfo(path).GetAccessControl().AreAccessRulesProtected, Is.False);
    }

    [Test]
    [SupportedOSPlatform("windows")]
    public void EnsureCreated_RestrictToCurrentUserOnNewDirectory_AppliesProtectedAclWithOnlyCurrentUser() {
        Assume.That(OperatingSystem.IsWindows());
        string path = Path.Combine(workDirectory, "data");
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = path, RestrictToCurrentUser = true }
        );

        directory.EnsureCreated();

        AssertOnlyCurrentUserCanAccess(path);
    }

    [Test]
    [SupportedOSPlatform("windows")]
    public void EnsureCreated_RestrictToCurrentUserOnExistingDirectory_AppliesProtectedAclWithOnlyCurrentUser() {
        Assume.That(OperatingSystem.IsWindows());
        string path = Path.Combine(workDirectory, "data");
        Directory.CreateDirectory(path);
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = path, RestrictToCurrentUser = true }
        );

        directory.EnsureCreated();
        directory.EnsureCreated();

        AssertOnlyCurrentUserCanAccess(path);
    }

    [Test]
    public void EnsureCreated_RestrictToCurrentUserOnNonWindows_ThrowsPlatformNotSupportedException() {
        Assume.That(!OperatingSystem.IsWindows());
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = Path.Combine(workDirectory, "data"), RestrictToCurrentUser = true }
        );

        Assert.Throws<PlatformNotSupportedException>(() => directory.EnsureCreated());
    }

    [Test]
    public void EnsureCreated_ApplyRestrictionThrows_PropagatesSameException() {
        UnauthorizedAccessException failure = new("denied");
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = Path.Combine(workDirectory, "data"), RestrictToCurrentUser = true },
            (_, _) => throw failure
        );

        UnauthorizedAccessException? thrown = Assert.Throws<UnauthorizedAccessException>(() => directory.EnsureCreated());

        Assert.That(thrown, Is.SameAs(failure));
    }

    [Test]
    public async Task WriteAsync_ApplyRestrictionThrows_ThrowsSameExceptionAndRetriesAfterFixAsync() {
        UnauthorizedAccessException failure = new("denied");
        bool fail = true;
        string path = Path.Combine(workDirectory, "data");
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = path, RestrictToCurrentUser = true },
            (_, _) => {
                if (fail) {
                    throw failure;
                }
            }
        );
        AtomicFileStore store = new(directory);

        UnauthorizedAccessException? thrown = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            async () => await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"))
        );
        bool createdAfterFailure = File.Exists(Path.Combine(path, "a.json"));
        fail = false;
        AtomicWriteResult retry = await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(thrown, Is.SameAs(failure));
            Assert.That(createdAfterFailure, Is.False);
            Assert.That(retry.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.Exists(Path.Combine(path, "a.json")), Is.True);
        }
    }

    [Test]
    [SupportedOSPlatform("windows")]
    public async Task WriteAsync_RestrictToCurrentUser_AppliesProtectedAclOnFirstWriteAsync() {
        Assume.That(OperatingSystem.IsWindows());
        string path = Path.Combine(workDirectory, "data");
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = path, RestrictToCurrentUser = true }
        );
        AtomicFileStore store = new(directory);
        Assert.That(Directory.Exists(path), Is.False);

        AtomicWriteResult result = await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));

        Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
        AssertOnlyCurrentUserCanAccess(path);
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase("a/b")]
    public void Constructor_InvalidAppName_ThrowsArgumentException(string appName) {
        Assert.Throws<ArgumentException>(() => new UserDataDirectory(appName));
    }

    [Test]
    public void Constructor_AppNameWithBackslash_ThrowsArgumentExceptionOnWindows() {
        Assume.That(OperatingSystem.IsWindows());

        Assert.Throws<ArgumentException>(() => new UserDataDirectory("a\\b"));
    }

    [TestCase("..\\x")]
    [TestCase("../x")]
    [TestCase("a/../x")]
    public void Constructor_SubdirectoryWithParentSegment_ThrowsArgumentException(string subdirectory) {
        Assert.Throws<ArgumentException>(
            () => new UserDataDirectory("DesktopKitTests.App", new UserDataDirectoryOptions { Subdirectory = subdirectory })
        );
    }

    [Test]
    public void Constructor_AbsoluteSubdirectory_ThrowsArgumentException() {
        string absolute = Path.GetFullPath("data");

        Assert.Throws<ArgumentException>(
            () => new UserDataDirectory("DesktopKitTests.App", new UserDataDirectoryOptions { Subdirectory = absolute })
        );
    }

    [TestCase(".")]
    [TestCase("..")]
    public void Constructor_AppNameIsCurrentOrParentDirectory_ThrowsArgumentExceptionBeforeAnyAcl(string appName) {
        AssertAppNameRejected(appName);
    }

    [TestCase("...")]
    [TestCase("MyApp.")]
    [TestCase("MyApp ")]
    public void Constructor_AppNameEndingWithDotOrSpaceOnWindows_ThrowsArgumentExceptionBeforeAnyAcl(string appName) {
        Assume.That(OperatingSystem.IsWindows());

        AssertAppNameRejected(appName);
    }

    [TestCase("...")]
    [TestCase("MyApp.")]
    public void Constructor_AppNameEndingWithDotOnNonWindows_IsAccepted(string appName) {
        Assume.That(!OperatingSystem.IsWindows());

        UserDataDirectory directory = new(appName);

        Assert.That(Path.GetFileName(directory.FullPath), Is.EqualTo(appName + ".Data"));
    }

    [TestCase(".")]
    [TestCase("./x")]
    [TestCase("a/./b")]
    [TestCase("a\\.\\b")]
    public void Constructor_SubdirectoryWithCurrentDirectorySegment_ThrowsArgumentException(string subdirectory) {
        Assert.Throws<ArgumentException>(
            () => new UserDataDirectory("DesktopKitTests.App", new UserDataDirectoryOptions { Subdirectory = subdirectory })
        );
    }

    [Test]
    public void FullPath_ValidAppNameAndSubdirectory_IsStrictlyInsideLocalApplicationData() {
        string baseRoot = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

        UserDataDirectory directory = new("DesktopKitTests.App", new UserDataDirectoryOptions { Subdirectory = "a/b" });

        using (Assert.EnterMultipleScope()) {
            Assert.That(directory.FullPath, Does.StartWith(Path.TrimEndingDirectorySeparator(baseRoot) + Path.DirectorySeparatorChar));
            Assert.That(directory.FullPath, Is.EqualTo(Path.Combine(baseRoot, "DesktopKitTests.App.Data", "a", "b")));
        }
    }

    [Test]
    public async Task WriteAsync_DirectoryDeletedBetweenWrites_ReappliesRestrictionAsync() {
        List<bool> calls = [];
        string path = Path.Combine(workDirectory, "data");
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = path, RestrictToCurrentUser = true },
            (_, isNew) => calls.Add(isNew)
        );
        AtomicFileStore store = new(directory);

        await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));
        await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));
        int callsWhileDirectoryExists = calls.Count;
        Directory.Delete(path, recursive: true);
        await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(callsWhileDirectoryExists, Is.EqualTo(1));
            Assert.That(calls, Is.EqualTo(new[] { true, true }));
            Assert.That(File.Exists(Path.Combine(path, "a.json")), Is.True);
        }
    }

    [Test]
    [SupportedOSPlatform("windows")]
    public async Task WriteAsync_RestrictedDirectoryDeletedAndWrittenAgain_AclIsProtectedAgainAsync() {
        Assume.That(OperatingSystem.IsWindows());
        string path = Path.Combine(workDirectory, "data");
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = path, RestrictToCurrentUser = true }
        );
        AtomicFileStore store = new(directory);
        await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));
        AssertOnlyCurrentUserCanAccess(path);
        Directory.Delete(path, recursive: true);

        AtomicWriteResult result = await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));

        Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
        AssertOnlyCurrentUserCanAccess(path);
    }

    [Test]
    [SupportedOSPlatform("windows")]
    public async Task WriteAsync_AclLoosenedAfterFirstWrite_ReappliesRestrictionAndKeepsNewFileRestrictedAsync() {
        Assume.That(OperatingSystem.IsWindows());
        string path = Path.Combine(workDirectory, "data");
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = path, RestrictToCurrentUser = true }
        );
        AtomicFileStore store = new(directory);
        await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));
        LoosenDirectoryAcl(path);
        Assert.That(HasBuiltinUsersRule(new DirectoryInfo(path).GetAccessControl()), Is.True);

        AtomicWriteResult result = await store.WriteAsync("b.json", Encoding.UTF8.GetBytes("{\"secret\":1}"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(HasBuiltinUsersRule(new DirectoryInfo(path).GetAccessControl()), Is.False);
            Assert.That(HasBuiltinUsersRule(new FileInfo(Path.Combine(path, "b.json")).GetAccessControl()), Is.False);
            Assert.That(HasBuiltinUsersRule(new FileInfo(Path.Combine(path, "a.json")).GetAccessControl()), Is.False);
        }

        AssertOnlyCurrentUserCanAccess(path);
    }

    [Test]
    public async Task WriteAsync_RestrictionLostBeforeWrite_ReappliesRestrictionToExistingDirectoryAsync() {
        List<bool> applyCalls = [];
        bool intact = true;
        string path = Path.Combine(workDirectory, "data");
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = path, RestrictToCurrentUser = true },
            (_, isNew) => {
                applyCalls.Add(isNew);
                intact = true;
            },
            _ => intact
        );
        AtomicFileStore store = new(directory);
        await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));
        intact = false;

        AtomicWriteResult result = await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(applyCalls, Is.EqualTo(new[] { true, false }));
        }
    }

    [Test]
    public async Task WriteAsync_RestrictionLostAfterTemporaryFileCreated_RefusesAndLeavesNoContentAsync() {
        bool replaced = true;
        List<long> lengthsWhenLoose = [];
        string path = Path.Combine(workDirectory, "data");
        UserDataDirectory directory = new(
            "DesktopKitTests.App",
            new UserDataDirectoryOptions { RootOverride = path, RestrictToCurrentUser = true },
            (_, _) => { },
            directoryPath => {
                string[] temporaryFiles = Directory.GetFiles(directoryPath, "*.tmp");
                if (!replaced || temporaryFiles.Length == 0) {
                    return true;
                }

                lengthsWhenLoose.AddRange(temporaryFiles.Select(file => new FileInfo(file).Length));
                return false;
            }
        );
        AtomicFileStore store = new(directory);

        UnauthorizedAccessException? thrown = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            async () => await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{\"secret\":1}"))
        );
        string[] leftovers = Directory.GetFileSystemEntries(path);
        replaced = false;
        AtomicWriteResult retry = await store.WriteAsync("a.json", Encoding.UTF8.GetBytes("{}"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(thrown, Is.Not.Null);
            Assert.That(lengthsWhenLoose, Is.Not.Empty);
            Assert.That(lengthsWhenLoose, Has.All.Zero);
            Assert.That(leftovers, Is.Empty);
            Assert.That(retry.Status, Is.EqualTo(AtomicWriteStatus.Saved));
        }
    }

    [SupportedOSPlatform("windows")]
    private static void LoosenDirectoryAcl(string path) {
        DirectoryInfo directory = new(path);
        DirectorySecurity security = directory.GetAccessControl();
        security.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
            FileSystemRights.ReadAndExecute,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None,
            AccessControlType.Allow
        ));
        directory.SetAccessControl(security);
    }

    [SupportedOSPlatform("windows")]
    private static bool HasBuiltinUsersRule(FileSystemSecurity security) {
        SecurityIdentifier users = new(WellKnownSidType.BuiltinUsersSid, null);

        return security
            .GetAccessRules(true, true, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>()
            .Any(rule => rule.IdentityReference.Equals(users));
    }

    private void AssertAppNameRejected(string appName) {
        int restrictionCalls = 0;
        UserDataDirectoryOptions options = new() { RestrictToCurrentUser = true };

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentException>(() => new UserDataDirectory(appName, options, (_, _) => restrictionCalls++));
            Assert.Throws<ArgumentException>(
                () => new UserDataDirectory(appName, new UserDataDirectoryOptions { RootOverride = Path.Combine(workDirectory, "data") })
            );
            Assert.That(restrictionCalls, Is.Zero);
        }
    }

    [SupportedOSPlatform("windows")]
    private static void AssertOnlyCurrentUserCanAccess(string path) {
        DirectorySecurity security = new DirectoryInfo(path).GetAccessControl();
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        List<FileSystemAccessRule> rules = security
            .GetAccessRules(true, false, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>()
            .ToList();

        using (Assert.EnterMultipleScope()) {
            Assert.That(security.AreAccessRulesProtected, Is.True);
            Assert.That(rules, Has.Count.EqualTo(1));
            Assert.That(rules[0].IdentityReference, Is.EqualTo(identity.User));
            Assert.That(rules[0].FileSystemRights, Is.EqualTo(FileSystemRights.FullControl));
            Assert.That(rules[0].AccessControlType, Is.EqualTo(AccessControlType.Allow));
        }
    }
}
