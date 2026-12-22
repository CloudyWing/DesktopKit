using System.Runtime.InteropServices;
using CloudyWing.DesktopKit.Core;
using NSubstitute;
using NUnit.Framework;
using WinRtPurchaseStatus = global::Windows.Services.Store.StorePurchaseStatus;

namespace CloudyWing.DesktopKit.Wpf.Tests.Store;

[TestFixture]
public sealed class WindowsStoreLicenseServiceTests {
    private FakeGateway gateway = null!;
    private IPackageIdentity identity = null!;
    private WindowsStoreLicenseService sut = null!;

    [SetUp]
    public void SetUp() {
        gateway = new FakeGateway();
        identity = Substitute.For<IPackageIdentity>();
        identity.HasIdentity.Returns(true);
        sut = new WindowsStoreLicenseService(identity, gateway);
    }

    [Test]
    public async Task GetAppLicenseAsync_NoIdentity_ReturnsUnavailableWithoutCallingGatewayAsync() {
        sut = new WindowsStoreLicenseService(NoPackageIdentity.Instance, gateway);

        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreServiceStatus.Unavailable));
            Assert.That(result.IsActive, Is.False);
            Assert.That(result.IsTrial, Is.False);
            Assert.That(result.AddOnLicenses, Is.Empty);
            Assert.That(gateway.CallCount, Is.Zero);
        }
    }

    [Test]
    public async Task RequestPurchaseAsync_NoIdentity_ReturnsUnavailableWithoutCallingGatewayAsync() {
        sut = new WindowsStoreLicenseService(NoPackageIdentity.Instance, gateway);

        StorePurchaseResult result = await sut.RequestPurchaseAsync("9ABC");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StorePurchaseStatus.Unavailable));
            Assert.That(gateway.CallCount, Is.Zero);
        }
    }

    [Test]
    public async Task GetAppLicenseAsync_Trial_MapsTrialAndActiveAsync() {
        gateway.License = new StoreLicenseSnapshot(true, true, []);

        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreServiceStatus.Available));
            Assert.That(result.IsActive, Is.True);
            Assert.That(result.IsTrial, Is.True);
            Assert.That(result.AddOnLicenses, Is.Empty);
        }
    }

    [Test]
    public async Task GetAppLicenseAsync_AddOns_MapsExpirationAndSortsBySkuAsync() {
        DateTimeOffset expiration = new(2030, 1, 2, 3, 4, 5, TimeSpan.Zero);
        gateway.License = new StoreLicenseSnapshot(
            true,
            false,
            [
                new StoreAddOnSnapshot("B-sku", true, DateTimeOffset.MaxValue),
                new StoreAddOnSnapshot("A-sku", false, expiration)
            ]
        );

        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.AddOnLicenses.Select(item => item.SkuStoreId), Is.EqualTo(new[] { "A-sku", "B-sku" }));
            Assert.That(result.AddOnLicenses[0].ExpirationDate, Is.EqualTo(expiration));
            Assert.That(result.AddOnLicenses[0].IsActive, Is.False);
            Assert.That(result.AddOnLicenses[1].ExpirationDate, Is.Null);
            Assert.That(result.AddOnLicenses[1].IsActive, Is.True);
        }
    }

    [Test]
    public async Task GetAppLicenseAsync_GatewayThrowsComException_ReturnsFailedAsync() {
        gateway.Failure = new COMException("store down", unchecked((int)0x80070490));

        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreServiceStatus.Failed));
            Assert.That(result.AddOnLicenses, Is.Empty);
        }
    }

    [Test]
    public async Task GetAppLicenseAsync_MainWindowUnavailable_ReturnsFailedAsync() {
        gateway.Failure = new InvalidOperationException("no window");

        Assert.That((await sut.GetAppLicenseAsync()).Status, Is.EqualTo(StoreServiceStatus.Failed));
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
    public async Task GetAppLicenseAsync_Canceled_PropagatesOperationCanceledExceptionAsync() {
        gateway.Failure = new OperationCanceledException();

        await Assert.ThatAsync(async () => await sut.GetAppLicenseAsync(), Throws.InstanceOf<OperationCanceledException>());
    }

    private sealed class FakeGateway : IStoreContextGateway {
        public StoreLicenseSnapshot License { get; set; } = new(false, false, []);

        public WinRtPurchaseStatus Purchase { get; set; }

        public Exception? Failure { get; set; }

        public int CallCount { get; private set; }

        public string? LastStoreId { get; private set; }

        public Task<StoreLicenseSnapshot> GetAppLicenseAsync(CancellationToken cancellationToken) {
            CallCount++;
            return Failure is null ? Task.FromResult(License) : Task.FromException<StoreLicenseSnapshot>(Failure);
        }

        public Task<WinRtPurchaseStatus> RequestPurchaseAsync(string storeId, CancellationToken cancellationToken) {
            CallCount++;
            LastStoreId = storeId;
            return Failure is null ? Task.FromResult(Purchase) : Task.FromException<WinRtPurchaseStatus>(Failure);
        }
    }
}
