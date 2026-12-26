using System.Globalization;
using System.Runtime.InteropServices;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Store;
using CloudyWing.DesktopKit.Tests.Support;
using NSubstitute;
using NUnit.Framework;
using static CloudyWing.DesktopKit.Store.IStoreQueryGateway;

namespace CloudyWing.DesktopKit.Wpf.Tests.Store;

[TestFixture]
public sealed class WindowsStoreQueryServiceTests {
    private const int NetworkUnreachable = unchecked((int)0x800704CF);

    private FakeQueryGateway gateway = null!;
    private IPackageIdentity identity = null!;
    private ListLogger<WindowsStoreQueryService> logger = null!;
    private WindowsStoreQueryService sut = null!;

    [SetUp]
    public void SetUp() {
        gateway = new FakeQueryGateway();
        identity = Substitute.For<IPackageIdentity>();
        identity.HasIdentity.Returns(true);
        logger = new ListLogger<WindowsStoreQueryService>();
        sut = new WindowsStoreQueryService(identity, gateway, null, logger);
    }

    [Test]
    public async Task GetAppLicenseAsync_NoIdentity_ReturnsUnavailableWithoutCallingGatewayOrProviderAsync() {
        int providerCalls = 0;
        sut = new WindowsStoreQueryService(NoPackageIdentity.Instance, gateway, _ => Task.FromResult<nint>(++providerCalls), logger);

        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreServiceStatus.Unavailable));
            Assert.That(result.AddOnLicenses, Is.Empty);
            Assert.That(gateway.CallCount, Is.Zero);
            Assert.That(providerCalls, Is.Zero);
        }
    }

    [Test]
    public async Task GetAppLicenseAsync_NotPurchased_ReturnsAvailableAndInactiveAsync() {
        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreServiceStatus.Available));
            Assert.That(result.IsActive, Is.False);
        }
    }

    [Test]
    public async Task GetAppLicenseAsync_Trial_MapsTrialAndActiveAsync() {
        gateway.License = new StoreLicenseSnapshot(true, true, []);

        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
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

    [TestCase("9999-12-31T00:00:00Z")]
    [TestCase("9999-12-31T00:00:00+08:00")]
    [TestCase("9999-12-31T15:59:59.9999999-08:00")]
    public async Task GetAppLicenseAsync_PerpetualAddOn_ExpirationIsNullAsync(string expiration) {
        DateTimeOffset value = DateTimeOffset.Parse(expiration, CultureInfo.InvariantCulture);
        gateway.License = new StoreLicenseSnapshot(true, false, [new StoreAddOnSnapshot("A-sku", true, value)]);

        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        Assert.That(result.AddOnLicenses.Single().ExpirationDate, Is.Null);
    }

    [Test]
    public async Task GetAppLicenseAsync_GatewayThrowsComException_ReturnsFailedAndLogsAsync() {
        gateway.Failure = new COMException("store down", unchecked((int)0x80070490));

        StoreAppLicenseResult result = await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreServiceStatus.Failed));
            Assert.That(result.AddOnLicenses, Is.Empty);
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4865 }));
        }
    }

    [Test]
    public async Task GetAppLicenseAsync_Offline_ReturnsFailedAsync() {
        gateway.Failure = new COMException("network unreachable", NetworkUnreachable);

        Assert.That((await sut.GetAppLicenseAsync()).Status, Is.EqualTo(StoreServiceStatus.Failed));
    }

    [Test]
    public async Task GetAppLicenseAsync_Timeout_ReturnsFailedAsync() {
        gateway.Failure = new TimeoutException();

        Assert.That((await sut.GetAppLicenseAsync()).Status, Is.EqualTo(StoreServiceStatus.Failed));
    }

    [Test]
    public async Task GetAppLicenseAsync_CanceledBeforeStart_ThrowsWithoutCallingGatewayAsync() {
        using CancellationTokenSource source = new();
        await source.CancelAsync();

        await Assert.ThatAsync(async () => await sut.GetAppLicenseAsync(source.Token), Throws.InstanceOf<OperationCanceledException>());

        Assert.That(gateway.CallCount, Is.Zero);
    }

    [Test]
    public async Task GetAppLicenseAsync_CanceledWhileQuerying_ThrowsOperationCanceledExceptionAsync() {
        using CancellationTokenSource source = new();
        gateway.IsPending = true;

        Task<StoreAppLicenseResult> pending = sut.GetAppLicenseAsync(source.Token);
        await source.CancelAsync();

        await Assert.ThatAsync(async () => await pending, Throws.InstanceOf<OperationCanceledException>());
        Assert.That(logger.Entries, Is.Empty);
    }

    [Test]
    public async Task GetAppLicenseAsync_NoOwnerWindowProvider_CallsGatewayWithZeroHandleAsync() {
        await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(gateway.CallCount, Is.EqualTo(1));
            Assert.That(gateway.LastOwnerWindow, Is.EqualTo((nint)0));
        }
    }

    [Test]
    public async Task GetAppLicenseAsync_NoWpfApplication_CallsGatewayWithZeroHandleAsync() {
        sut = new WindowsStoreQueryService(identity, gateway, token => StoreOwnerWindow.GetHandleAsync(null, token), logger);

        await sut.GetAppLicenseAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(gateway.CallCount, Is.EqualTo(1));
            Assert.That(gateway.LastOwnerWindow, Is.EqualTo((nint)0));
        }
    }

    [Test]
    public async Task GetAppLicenseAsync_OwnerWindowProvided_PassesHandleToGatewayAsync() {
        sut = new WindowsStoreQueryService(identity, gateway, _ => Task.FromResult<nint>(42), logger);

        await sut.GetAppLicenseAsync();

        Assert.That(gateway.LastOwnerWindow, Is.EqualTo((nint)42));
    }

    [Test]
    public async Task GetAppLicenseAsync_OwnerWindowProviderThrows_ReturnsFailedAsync() {
        sut = new WindowsStoreQueryService(identity, gateway, _ => throw new InvalidOperationException(), logger);

        Assert.That((await sut.GetAppLicenseAsync()).Status, Is.EqualTo(StoreServiceStatus.Failed));
    }

    [Test]
    public async Task GetProductInfoAsync_ProductReturned_MapsFieldsAsync() {
        gateway.Product = new StoreProductQuerySnapshot(null, [new StoreProductSnapshot("9ABC", "進階版", "", "NT$90.00")]);

        StoreProductInfoResult result = await sut.GetProductInfoAsync("9ABC");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreProductInfoStatus.Available));
            Assert.That(result.Product, Is.EqualTo(new StoreProductInfo {
                StoreId = "9ABC",
                Title = "進階版",
                Description = "",
                FormattedPrice = "NT$90.00"
            }));
            Assert.That(gateway.LastStoreId, Is.EqualTo("9ABC"));
        }
    }

    [Test]
    public async Task GetProductInfoAsync_StoreIdDiffersInCase_ReturnsAvailableAsync() {
        gateway.Product = new StoreProductQuerySnapshot(null, [new StoreProductSnapshot("9ABC", "t", "d", "p")]);

        Assert.That((await sut.GetProductInfoAsync("9abc")).Status, Is.EqualTo(StoreProductInfoStatus.Available));
    }

    [Test]
    public async Task GetProductInfoAsync_OtherProductOnly_ReturnsNotFoundAsync() {
        gateway.Product = new StoreProductQuerySnapshot(null, [new StoreProductSnapshot("9ZZZ", "t", "d", "p")]);

        StoreProductInfoResult result = await sut.GetProductInfoAsync("9ABC");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreProductInfoStatus.NotFound));
            Assert.That(result.Product, Is.Null);
        }
    }

    [Test]
    public async Task GetProductInfoAsync_ExtendedError_ReturnsFailedAndLogsAsync() {
        gateway.Product = new StoreProductQuerySnapshot(NetworkUnreachable, []);

        StoreProductInfoResult result = await sut.GetProductInfoAsync("9ABC");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreProductInfoStatus.Failed));
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4866 }));
        }
    }

    [Test]
    public async Task GetProductInfoAsync_Offline_ReturnsFailedAsync() {
        gateway.Failure = new COMException("network unreachable", NetworkUnreachable);

        Assert.That((await sut.GetProductInfoAsync("9ABC")).Status, Is.EqualTo(StoreProductInfoStatus.Failed));
    }

    [Test]
    public async Task GetProductInfoAsync_Timeout_ReturnsFailedAsync() {
        gateway.Failure = new TimeoutException();

        Assert.That((await sut.GetProductInfoAsync("9ABC")).Status, Is.EqualTo(StoreProductInfoStatus.Failed));
    }

    [Test]
    public async Task GetProductInfoAsync_NoIdentity_ReturnsUnavailableWithoutCallingGatewayAsync() {
        sut = new WindowsStoreQueryService(NoPackageIdentity.Instance, gateway, null, logger);

        StoreProductInfoResult result = await sut.GetProductInfoAsync("9ABC");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(StoreProductInfoStatus.Unavailable));
            Assert.That(gateway.CallCount, Is.Zero);
        }
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public async Task GetProductInfoAsync_BlankStoreId_ThrowsArgumentExceptionAsync(string? storeId) {
        await Assert.ThatAsync(async () => await sut.GetProductInfoAsync(storeId!), Throws.InstanceOf<ArgumentException>());
    }

    [Test]
    public async Task GetProductInfoAsync_CanceledBeforeStart_ThrowsWithoutCallingGatewayAsync() {
        using CancellationTokenSource source = new();
        await source.CancelAsync();

        await Assert.ThatAsync(async () => await sut.GetProductInfoAsync("9ABC", source.Token), Throws.InstanceOf<OperationCanceledException>());

        Assert.That(gateway.CallCount, Is.Zero);
    }

    [Test]
    public async Task GetProductInfoAsync_CanceledWhileQuerying_ThrowsOperationCanceledExceptionAsync() {
        using CancellationTokenSource source = new();
        gateway.IsPending = true;

        Task<StoreProductInfoResult> pending = sut.GetProductInfoAsync("9ABC", source.Token);
        await source.CancelAsync();

        await Assert.ThatAsync(async () => await pending, Throws.InstanceOf<OperationCanceledException>());
        Assert.That(logger.Entries, Is.Empty);
    }

    [Test]
    public async Task GetAppLicenseAsync_CanceledByOtherSource_ReturnsFailedAsync() {
        gateway.Failure = new TaskCanceledException();

        Assert.That((await sut.GetAppLicenseAsync()).Status, Is.EqualTo(StoreServiceStatus.Failed));
    }

    [Test]
    public async Task GetProductInfoAsync_CanceledByOtherSource_ReturnsFailedAsync() {
        gateway.Failure = new TaskCanceledException();

        Assert.That((await sut.GetProductInfoAsync("9ABC")).Status, Is.EqualTo(StoreProductInfoStatus.Failed));
    }

    private sealed class FakeQueryGateway : IStoreQueryGateway {
        public StoreProductQuerySnapshot Product { get; set; } = new(null, []);

        public string? LastStoreId { get; private set; }

        public StoreLicenseSnapshot License { get; set; } = new(false, false, []);

        public Exception? Failure { get; set; }

        public bool IsPending { get; set; }

        public int CallCount { get; private set; }

        public nint LastOwnerWindow { get; private set; }

        public async Task<StoreLicenseSnapshot> GetAppLicenseAsync(nint ownerWindow, CancellationToken cancellationToken) {
            CallCount++;
            LastOwnerWindow = ownerWindow;
            if (IsPending) {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return Failure is null ? License : throw Failure;
        }

        public async Task<StoreProductQuerySnapshot> GetProductAsync(string storeId, nint ownerWindow, CancellationToken cancellationToken) {
            CallCount++;
            LastStoreId = storeId;
            LastOwnerWindow = ownerWindow;
            if (IsPending) {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return Failure is null ? Product : throw Failure;
        }
    }
}
