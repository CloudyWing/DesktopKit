using System.Runtime.InteropServices;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Store;
using CloudyWing.DesktopKit.Tests.Support;
using NSubstitute;
using NUnit.Framework;
using WinRtPurchaseStatus = global::Windows.Services.Store.StorePurchaseStatus;

namespace CloudyWing.DesktopKit.Wpf.Tests.Store;

[TestFixture]
public sealed class WindowsStoreLicenseServiceTests {
    private FakeGateway gateway = null!;
    private IStoreQueryService query = null!;
    private IPackageIdentity identity = null!;
    private WindowsStoreLicenseService sut = null!;

    [SetUp]
    public void SetUp() {
        gateway = new FakeGateway();
        query = Substitute.For<IStoreQueryService>();
        identity = Substitute.For<IPackageIdentity>();
        identity.HasIdentity.Returns(true);
        sut = new WindowsStoreLicenseService(identity, query, gateway);
    }

    [Test]
    public async Task GetAppLicenseAsync_NoIdentity_ReturnsUnavailableWithoutCallingGatewayAsync() {
        sut = new WindowsStoreLicenseService(NoPackageIdentity.Instance, query, gateway);

        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreServiceStatus.Unavailable));
            Assert.That(result.IsActive, Is.False);
            Assert.That(result.IsTrial, Is.False);
            Assert.That(result.AddOnLicenses, Is.Empty);
            Assert.That(query.ReceivedCalls(), Is.Empty);
        }
    }

    [Test]
    public async Task RequestPurchaseAsync_NoIdentity_ReturnsUnavailableWithoutCallingGatewayAsync() {
        sut = new WindowsStoreLicenseService(NoPackageIdentity.Instance, query, gateway);

        StorePurchaseResult result = await sut.RequestPurchaseAsync("9ABC");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StorePurchaseStatus.Unavailable));
            Assert.That(gateway.CallCount, Is.Zero);
        }
    }

    [Test]
    public async Task GetAppLicenseAsync_HasIdentity_ReturnsQueryResultAsync() {
        StoreAppLicenseResult expected = new() {
            Status = StoreServiceStatus.Available,
            IsActive = true,
            IsTrial = true,
            AddOnLicenses = []
        };
        query.GetAppLicenseAsync(Arg.Any<CancellationToken>()).Returns(expected);

        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        Assert.That(result, Is.SameAs(expected));
    }

    [Test]
    public async Task RequestPurchaseAsync_NoMainWindow_ReturnsFailedAsync() {
        gateway.Failure = new InvalidOperationException("無法取得主視窗 handle");

        StorePurchaseResult result = await sut.RequestPurchaseAsync("9ABC");

        Assert.That(result.Status, Is.EqualTo(StorePurchaseStatus.Failed));
    }

    [Test]
    public async Task RequestPurchaseAsync_GatewayThrowsComException_LogsEventId4867Async() {
        ListLogger<WindowsStoreLicenseService> logger = new();
        sut = new WindowsStoreLicenseService(identity, query, gateway, logger);
        gateway.Failure = new COMException("store down", unchecked((int)0x80070490));

        await sut.RequestPurchaseAsync("9ABC");

        Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4867 }));
    }

    [TestCase(WinRtPurchaseStatus.Succeeded, StorePurchaseStatus.Succeeded)]
    [TestCase(WinRtPurchaseStatus.AlreadyPurchased, StorePurchaseStatus.AlreadyPurchased)]
    [TestCase(WinRtPurchaseStatus.NotPurchased, StorePurchaseStatus.NotPurchased)]
    [TestCase(WinRtPurchaseStatus.NetworkError, StorePurchaseStatus.NetworkError)]
    [TestCase(WinRtPurchaseStatus.ServerError, StorePurchaseStatus.ServerError)]
    [TestCase((WinRtPurchaseStatus)99, StorePurchaseStatus.Failed)]
    public async Task RequestPurchaseAsync_WinRtStatus_MapsOneToOneAsync(WinRtPurchaseStatus status, StorePurchaseStatus expected) {
        gateway.Purchase = status;

        StorePurchaseResult result = await sut.RequestPurchaseAsync("9ABC");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(expected));
            Assert.That(gateway.LastStoreId, Is.EqualTo("9ABC"));
        }
    }

    [Test]
    public async Task RequestPurchaseAsync_GatewayThrowsComException_ReturnsFailedAsync() {
        gateway.Failure = new COMException("store down", unchecked((int)0x80070490));

        Assert.That((await sut.RequestPurchaseAsync("9ABC")).Status, Is.EqualTo(StorePurchaseStatus.Failed));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public async Task RequestPurchaseAsync_BlankStoreId_ThrowsArgumentExceptionAsync(string? storeId) {
        await Assert.ThatAsync(async () => await sut.RequestPurchaseAsync(storeId!), Throws.InstanceOf<ArgumentException>());
    }

    [Test]
    public async Task RequestPurchaseAsync_Canceled_PropagatesOperationCanceledExceptionAsync() {
        gateway.Failure = new OperationCanceledException();

        await Assert.ThatAsync(async () => await sut.RequestPurchaseAsync("9ABC"), Throws.InstanceOf<OperationCanceledException>());
    }

    private sealed class FakeGateway : IStoreContextGateway {
        public WinRtPurchaseStatus Purchase { get; set; }

        public Exception? Failure { get; set; }

        public int CallCount { get; private set; }

        public string? LastStoreId { get; private set; }

        public Task<WinRtPurchaseStatus> RequestPurchaseAsync(string storeId, CancellationToken cancellationToken) {
            CallCount++;
            LastStoreId = storeId;
            return Failure is null ? Task.FromResult(Purchase) : Task.FromException<WinRtPurchaseStatus>(Failure);
        }
    }
}
