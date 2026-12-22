using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using CloudyWing.DesktopKit.Updates;
using Velopack;
using Velopack.Locators;
using Velopack.Logging;
using Velopack.Sources;

namespace CloudyWing.DesktopKit.Tests.Updates;

/// <summary>
/// 以暫存套件目錄、記憶體內更新來源與最小 nupkg 組成的 Velopack 環境，UpdateManager 本身使用真正的實作。
/// </summary>
internal sealed class VelopackTestHost : IDisposable {
    public const string OriginFileName = ".desktopkit-origins.json";
    private const string ApplicationId = "App";

    private readonly string root = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, MemoryUpdateSource> sources = [];
    private readonly RecordingProcess process = new();

    public VelopackTestHost() {
        Directory.CreateDirectory(PackagesDir);
        File.WriteAllText(UpdateExePath, "");
    }

    public string PackagesDir => Path.Combine(root, "packages");

    public string UpdateExePath => Path.Combine(root, "Update.exe");

    public string OriginPath => Path.Combine(PackagesDir, OriginFileName);

    public string LockPath => Path.Combine(PackagesDir, ".velopack_lock");

    public string InstalledVersion { get; set; } = "1.0.0";

    public IReadOnlyList<IReadOnlyList<string>> Launches => process.Launches;

    public MemoryUpdateSource A => Source("a");

    public MemoryUpdateSource B => Source("b");

    public static string FileNameOf(string version, bool isDelta = false) {
        return $"{ApplicationId}-{version}-{(isDelta ? "delta" : "full")}.nupkg";
    }

    public static UpdateSourceSelection Selection(string name) {
        return new UpdateSourceSelection {
            Kind = UpdateSourceKind.CustomFeed,
            Location = new Uri($"https://{name}.example/")
        };
    }

    public VelopackUpdateEngine CreateEngine() {
        RecordingLocator locator = new(InstalledVersion, PackagesDir, root, UpdateExePath, process);
        return new VelopackUpdateEngine(locator, selection => Source(selection.Location.Host.Split('.')[0]));
    }

    public static string HashOf(UpdateSourceSelection source) {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.Key)));
    }

    public FileStream HoldUpdateLock() {
        return new FileStream(LockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    public bool IsUpdateLockHeld() {
        try {
            using FileStream stream = HoldUpdateLock();
            return false;
        } catch (IOException) {
            return true;
        }
    }

    public string PackagePath(string version) {
        return Path.Combine(PackagesDir, FileNameOf(version));
    }

    public void PlacePackage(string version, string marker) {
        File.WriteAllBytes(PackagePath(version), CreatePackage(version, marker));
    }

    public string? MarkerOf(string version) {
        string path = PackagePath(version);
        if (!File.Exists(path)) {
            return null;
        }

        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using ZipArchive archive = new(stream, ZipArchiveMode.Read);
        using StreamReader reader = new(archive.GetEntry("marker.txt")!.Open());
        return reader.ReadToEnd();
    }

    public void Dispose() {
        Directory.Delete(root, recursive: true);
    }

    private static byte[] CreatePackage(string version, string marker) {
        using MemoryStream buffer = new();
        using (ZipArchive archive = new(buffer, ZipArchiveMode.Create, leaveOpen: true)) {
            Add(archive, $"{ApplicationId}.nuspec", $"""
                <?xml version="1.0" encoding="utf-8"?>
                <package><metadata><id>{ApplicationId}</id><version>{version}</version></metadata></package>
                """);
            Add(archive, "marker.txt", marker);
        }

        return buffer.ToArray();
    }

    private static void Add(ZipArchive archive, string name, string content) {
        using Stream entry = archive.CreateEntry(name).Open();
        entry.Write(Encoding.UTF8.GetBytes(content));
    }

    private MemoryUpdateSource Source(string name) {
        if (!sources.TryGetValue(name, out MemoryUpdateSource? source)) {
            source = new MemoryUpdateSource(name.ToUpperInvariant());
            sources.Add(name, source);
        }

        return source;
    }

    internal sealed class MemoryUpdateSource : IUpdateSource {
        private readonly string marker;
        private readonly List<VelopackAsset> assets = [];
        private readonly Dictionary<string, byte[]> contents = [];

        public MemoryUpdateSource(string marker) {
            this.marker = marker;
        }

        public List<string> Downloads { get; } = [];

        public Action? Downloaded { get; set; }

        public Action? FeedRequested { get; set; }

        public void Clear() {
            assets.Clear();
            contents.Clear();
        }

        public void Publish(string version, bool isDelta = false, string? fileName = null) {
            string name = fileName ?? FileNameOf(version, isDelta);
            byte[] content = CreatePackage(version, marker);
            contents[name] = content;
            assets.Add(new VelopackAsset {
                PackageId = ApplicationId,
                Version = SemanticVersion.Parse(version),
                Type = isDelta ? VelopackAssetType.Delta : VelopackAssetType.Full,
                FileName = name,
                Size = content.Length,
                SHA1 = Convert.ToHexString(SHA1.HashData(content)),
                SHA256 = Convert.ToHexString(SHA256.HashData(content))
            });
        }

        public Task<VelopackAssetFeed> GetReleaseFeed(
            IVelopackLogger logger,
            string? appId,
            string channel,
            Guid? stagingId = null,
            VelopackAsset? latestLocalRelease = null
        ) {
            FeedRequested?.Invoke();
            return Task.FromResult(new VelopackAssetFeed { Assets = [.. assets] });
        }

        public async Task DownloadReleaseEntry(
            IVelopackLogger logger,
            VelopackAsset releaseEntry,
            string localFile,
            Action<int> progress,
            CancellationToken cancelToken = default
        ) {
            Downloads.Add(releaseEntry.FileName);
            await File.WriteAllBytesAsync(localFile, contents[releaseEntry.FileName], cancelToken);
            Downloaded?.Invoke();
        }
    }

    private sealed class RecordingProcess : IProcessImpl {
        public List<IReadOnlyList<string>> Launches { get; } = [];

        public string GetCurrentProcessPath() {
            return "App.exe";
        }

        public uint GetCurrentProcessId() {
            return 0;
        }

        public void StartProcess(string exePath, IEnumerable<string> args, string workDir, bool showWindow) {
            Launches.Add([.. args]);
        }

        public void Exit(int exitCode) {
        }
    }

    private sealed class RecordingLocator : TestVelopackLocator {
        private readonly IProcessImpl process;

        public RecordingLocator(string version, string packagesDir, string rootDir, string updateExe, IProcessImpl process)
            : base(ApplicationId, version, packagesDir, rootDir, rootDir, updateExe) {
            this.process = process;
        }

        public override IProcessImpl Process => process;
    }
}
