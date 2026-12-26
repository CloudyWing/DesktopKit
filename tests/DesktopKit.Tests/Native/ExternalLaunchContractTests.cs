using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Native;

[TestFixture]
public sealed class ExternalLaunchContractTests {
    [Test]
    public void ExternalLaunchStatus_Values_AreStable() {
        using (Assert.EnterMultipleScope()) {
            Assert.That((int)ExternalLaunchStatus.Started, Is.EqualTo(0));
            Assert.That((int)ExternalLaunchStatus.Rejected, Is.EqualTo(1));
            Assert.That((int)ExternalLaunchStatus.NotFound, Is.EqualTo(2));
            Assert.That((int)ExternalLaunchStatus.Failed, Is.EqualTo(3));
        }
    }

    [Test]
    public async Task FakeExternalLauncher_FollowsContract_ReturnsStatusWithoutThrowingAsync() {
        IExternalLauncher launcher = new FakeExternalLauncher();

        ExternalLaunchStatus started = await launcher.OpenUrlAsync("https://example.com");
        ExternalLaunchStatus rejected = await launcher.OpenUrlAsync("javascript:alert(1)");
        ExternalLaunchStatus folder = await launcher.OpenFolderAsync(@"C:\data");
        ExternalLaunchStatus missing = await launcher.OpenFolderAsync(@"C:\missing");

        using (Assert.EnterMultipleScope()) {
            Assert.That(started, Is.EqualTo(ExternalLaunchStatus.Started));
            Assert.That(rejected, Is.EqualTo(ExternalLaunchStatus.Rejected));
            Assert.That(folder, Is.EqualTo(ExternalLaunchStatus.Started));
            Assert.That(missing, Is.EqualTo(ExternalLaunchStatus.NotFound));
        }
    }

    [Test]
    public async Task FakeExternalLauncher_NullArgumentsAndCanceledToken_ThrowAsync() {
        IExternalLauncher launcher = new FakeExternalLauncher();
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        using (Assert.EnterMultipleScope()) {
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await launcher.OpenUrlAsync(null!));
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await launcher.OpenFolderAsync(null!));
            await Assert.CatchAsync<OperationCanceledException>(
                async () => await launcher.OpenUrlAsync("https://example.com", cancellation.Token)
            );
        }
    }

    [Test]
    public void IFileLauncher_Methods_TakeOnlyPathAndToken() {
        System.Reflection.MethodInfo[] methods = typeof(IFileLauncher).GetMethods();

        using (Assert.EnterMultipleScope()) {
            Assert.That(methods.Select(method => method.Name), Is.EquivalentTo(new[] { "OpenFileAsync", "ShowInFolderAsync" }));
            foreach (System.Reflection.MethodInfo method in methods) {
                Assert.That(
                    method.GetParameters().Select(parameter => parameter.ParameterType),
                    Is.EqualTo(new[] { typeof(string), typeof(CancellationToken) }),
                    method.Name
                );
                Assert.That(method.ReturnType, Is.EqualTo(typeof(Task<ExternalLaunchStatus>)), method.Name);
            }
        }
    }

    private sealed class FakeExternalLauncher : IExternalLauncher {
        public Task<ExternalLaunchStatus> OpenUrlAsync(string url, CancellationToken cancellationToken = default) {
            ArgumentNullException.ThrowIfNull(url);
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(url.StartsWith("https://", StringComparison.Ordinal)
                ? ExternalLaunchStatus.Started
                : ExternalLaunchStatus.Rejected);
        }

        public Task<ExternalLaunchStatus> OpenFolderAsync(string path, CancellationToken cancellationToken = default) {
            ArgumentNullException.ThrowIfNull(path);
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(path == @"C:\data" ? ExternalLaunchStatus.Started : ExternalLaunchStatus.NotFound);
        }
    }
}
