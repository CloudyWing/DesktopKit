using Bunit;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Updates;
using CloudyWing.DesktopKit.Updates.MudBlazor;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.UpdateComponents;

[TestFixture]
public sealed class UpdateStartupTests : ComponentTestFixture {
    private IUpdateService service = null!;

    [SetUp]
    public void SetUpService() {
        service = Substitute.For<IUpdateService>();
        Context.Services.AddSingleton(service);
    }

    [Test]
    public void Render_FirstRender_CallsStartOnce() {
        IRenderedComponent<UpdateStartup> cut = Context.Render<UpdateStartup>();

        service.Received(1).Start();
        Assert.That(cut.Markup.Trim(), Is.Empty);
    }

    [Test]
    public void Render_ReRendered_DoesNotCallStartAgain() {
        IRenderedComponent<UpdateStartup> cut = Context.Render<UpdateStartup>();

        cut.Render();
        cut.Render();

        service.Received(1).Start();
    }
}
