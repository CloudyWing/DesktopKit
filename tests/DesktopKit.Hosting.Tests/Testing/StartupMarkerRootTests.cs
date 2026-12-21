using System.IO;
using System.Text.Json;
using Bunit;
using CloudyWing.DesktopKit.Hosting.Tests.Flow;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing;

[TestFixture]
internal sealed class StartupMarkerRootTests {
    private string directory = null!;
    private string markerPath = null!;
    private StartupMarkerWriterTests.CountingTimeProvider timeProvider = null!;
    private BunitContext context = null!;

    [SetUp]
    public void SetUp() {
        directory = HostTestHelpers.CreateTemporaryDirectory();
        markerPath = Path.Combine(directory, "marker.json");
        timeProvider = new StartupMarkerWriterTests.CountingTimeProvider();
        context = new BunitContext();
        context.Services.AddSingleton(new StartupMarkerWriter(markerPath, null, timeProvider));
    }

    [TearDown]
    public async Task TearDownAsync() {
        await context.DisposeAsync();
        if (Directory.Exists(directory)) {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public void Render_FirstRender_RendersRootComponentAndWritesMarker() {
        IRenderedComponent<StartupMarkerRoot<TestRootComponent>> cut = context.Render<StartupMarkerRoot<TestRootComponent>>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Markup, Does.Contain("test-root"));
            Assert.That(File.Exists(markerPath), Is.True);
        }
    }

    [Test]
    public void Render_RootComponentDiffersFromDefault_MarkerRecordsRenderedRootType() {
        context.Render<StartupMarkerRoot<OtherRoot>>();

        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(markerPath));
        Assert.That(document.RootElement.GetProperty("rootComponent").GetString(), Is.EqualTo(typeof(OtherRoot).FullName));
    }

    [Test]
    public void Render_SecondRootInstance_DoesNotWriteAgain() {
        context.Render<StartupMarkerRoot<TestRootComponent>>();
        context.Render<StartupMarkerRoot<TestRootComponent>>();

        Assert.That(timeProvider.CallCount, Is.EqualTo(1));
    }

    private sealed class OtherRoot : ComponentBase {
    }
}
