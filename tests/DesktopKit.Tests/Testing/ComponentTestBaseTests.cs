using Bunit;
using CloudyWing.DesktopKit.Testing.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Testing;

[TestFixture]
public sealed class ComponentTestBaseTests {
    private TestableComponentTestBase sut = null!;

    [SetUp]
    public void SetUp() {
        sut = new TestableComponentTestBase();
    }

    [TearDown]
    public void TearDown() {
        sut.TearDownContextAsync().AsTask().GetAwaiter().GetResult();
    }

    [Test]
    public void SetUpContext_Default_SetsLooseJsInteropAndRegistersMudServices() {
        sut.SetUpContext();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.ExposedContext.JSInterop.Mode, Is.EqualTo(JSRuntimeMode.Loose));
            Assert.That(sut.ExposedContext.Services.GetService<ISnackbar>(), Is.Not.Null);
        }
    }

    [Test]
    public void SetUpContext_ConfigureContextOverridden_CallsItWithTheNewContext() {
        sut.SetUpContext();

        Assert.That(sut.ConfiguredContext, Is.SameAs(sut.ExposedContext));
    }

    [Test]
    public void Context_BeforeSetUp_Throws() {
        Assert.Throws<InvalidOperationException>(() => _ = sut.ExposedContext);
    }

    [Test]
    public void SetUpContext_CalledTwice_Throws() {
        sut.SetUpContext();

        Assert.Throws<InvalidOperationException>(() => sut.SetUpContext());
    }

    [Test]
    public void SetUpContext_AfterTearDown_CreatesNewContext() {
        sut.SetUpContext();
        BunitContext first = sut.ExposedContext;
        sut.TearDownContextAsync().AsTask().GetAwaiter().GetResult();

        sut.SetUpContext();

        Assert.That(sut.ExposedContext, Is.Not.SameAs(first));
    }

    [Test]
    public void TearDownContextAsync_WithoutSetUp_DoesNotThrow() {
        Assert.DoesNotThrow(() => sut.TearDownContextAsync().AsTask().GetAwaiter().GetResult());
    }

    [Test]
    public void RenderDialogProvider_Always_RendersPopoverAndDialogProviders() {
        sut.SetUpContext();

        IRenderedComponent<MudDialogProvider> dialogProvider = sut.RenderDialog();

        using (Assert.EnterMultipleScope()) {
            Assert.That(dialogProvider.Instance, Is.Not.Null);

            // 對話框容器之外還要有彈出層容器訂閱彈出層服務，否則對話框內的下拉選單等元件沒有地方繪製。
            sut.PopoverService.Received().Subscribe(Arg.Any<MudPopoverProvider>());
        }
    }

    [Test]
    public void RenderPopoverProvider_Always_RendersPopoverProvider() {
        sut.SetUpContext();

        IRenderedComponent<MudPopoverProvider> provider = sut.RenderPopover();

        Assert.That(provider.Instance, Is.Not.Null);
    }

    [Test]
    public void RenderSnackbarProvider_Always_RendersSnackbarProvider() {
        sut.SetUpContext();

        IRenderedComponent<MudSnackbarProvider> provider = sut.RenderSnackbar();

        Assert.That(provider.Instance, Is.Not.Null);
    }

    private sealed class TestableComponentTestBase : ComponentTestBase {
        public BunitContext ExposedContext => Context;

        public BunitContext? ConfiguredContext { get; private set; }

        public IPopoverService PopoverService { get; } = CreatePopoverService();

        public IRenderedComponent<MudDialogProvider> RenderDialog() {
            return RenderDialogProvider();
        }

        public IRenderedComponent<MudPopoverProvider> RenderPopover() {
            return RenderPopoverProvider();
        }

        public IRenderedComponent<MudSnackbarProvider> RenderSnackbar() {
            return RenderSnackbarProvider();
        }

        private static IPopoverService CreatePopoverService() {
            IPopoverService service = Substitute.For<IPopoverService>();
            service.PopoverOptions.Returns(new PopoverOptions());
            service.ActivePopovers.Returns([]);
            return service;
        }

        protected override void ConfigureContext(BunitContext context) {
            ConfiguredContext = context;
            context.Services.RemoveAll<IPopoverService>();
            context.Services.AddSingleton(PopoverService);
        }
    }
}
