using Bunit;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.ErrorScreen;
using CloudyWing.DesktopKit.Tests.Shell;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MudBlazor;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Localization;

[TestFixture]
[SetUICulture("en-US")]
public sealed class MudBlazorEnglishTextTests : ComponentTestFixture {
    private IThemePreferenceStore store = null!;

    [SetUp]
    public void SetUpServices() {
        store = Substitute.For<IThemePreferenceStore>();
        store.Load().Returns(ThemeMode.System);
        store.SaveAsync(Arg.Any<ThemeMode>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        Context.Services.AddLogging();
        Context.Services.AddSingleton(new ThemeService(store));
        Context.Services.AddSingleton(Substitute.For<IClipboardService>());
        Context.Services.AddSingleton(Substitute.For<IExternalLauncher>());
        Context.Services.AddDesktopKitPrompts();
    }

    [Test]
    public void AboutSection_Default_ShowsEnglishTexts() {
        Context.Services.AddSingleton(Substitute.For<ISnackbar>());
        IRenderedComponent<AboutSection> cut = Context.Render<AboutSection>(parameters => parameters
            .Add(section => section.AppName, "Workbench")
            .Add(section => section.Version, "2.4.0")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("Current version"));
            Assert.That(cut.GetVisibleText(), Does.Contain("Diagnostics"));
            Assert.That(cut.HasButton("Copy diagnostics"), Is.True);
            Assert.That(cut.HasButton("Open log folder"), Is.True);
            Assert.That(EnglishTextTests.ContainsCjk(cut.GetVisibleText()), Is.False);
        }
    }

    [Test]
    public void AboutSection_ParameterIsEmptyString_UsesEmptyStringInsteadOfResource() {
        Context.Services.AddSingleton(Substitute.For<ISnackbar>());
        IRenderedComponent<AboutSection> cut = Context.Render<AboutSection>(parameters => parameters
            .Add(section => section.AppName, "Workbench")
            .Add(section => section.Version, "2.4.0")
            .Add(section => section.DiagnosticsTitle, "")
        );

        Assert.That(cut.GetVisibleText(), Does.Not.Contain("Diagnostics"));
    }

    [Test]
    public void FileDropZone_Default_ShowsEnglishText() {
        IRenderedComponent<FileDropZone> cut = Context.Render<FileDropZone>();

        Assert.That(cut.GetVisibleText(), Does.Contain("Drop files or folders here"));
    }

    [Test]
    public void ThemeModeSelector_Default_ShowsEnglishLabels() {
        IRenderedComponent<ThemeModeSelector> cut = Context.Render<ThemeModeSelector>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindToggleItem("Follow system").IsPressed(), Is.True);
            Assert.That(cut.FindToggleItem("Light").IsPressed(), Is.False);
            Assert.That(cut.FindToggleItem("Dark").IsPressed(), Is.False);
            Assert.That(cut.Markup, Does.Contain("Theme"));
        }
    }

    [Test]
    public void ThemeModeSelector_CustomLabel_TakesPriorityOverResource() {
        IRenderedComponent<ThemeModeSelector> cut = Context.Render<ThemeModeSelector>(parameters => parameters
            .Add(selector => selector.Label, "外觀")
        );

        Assert.That(cut.Markup, Does.Contain("外觀"));
    }

    [Test]
    public void ThemeModeMenu_Default_ShowsEnglishButtonName() {
        Context.Render<MudPopoverProvider>();

        IRenderedComponent<ThemeModeMenu> cut = Context.Render<ThemeModeMenu>();

        Assert.That(cut.HasButton("Theme: Follow system"), Is.True);
    }

    [Test]
    public void AppearanceSettingsSection_Default_ShowsEnglishTexts() {
        IRenderedComponent<AppearanceSettingsSection> cut = Context.Render<AppearanceSettingsSection>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("Appearance"));
            Assert.That(cut.GetVisibleText(), Does.Contain("Choose light, dark, or follow the Windows setting."));
        }
    }

    [Test]
    public void StartupSettingsSection_Default_ShowsEnglishTexts() {
        IRenderedComponent<StartupSettingsSection> cut = Context.Render<StartupSettingsSection>(parameters => parameters
            .Add(section => section.ShowStartMinimized, true)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find("h6").TextContent, Is.EqualTo("Start with Windows"));
            Assert.That(cut.GetVisibleText(), Does.Contain("Start when I sign in to Windows"));
            Assert.That(cut.GetVisibleText(), Does.Contain("Start minimized"));
            Assert.That(EnglishTextTests.ContainsCjk(cut.GetVisibleText()), Is.False);
        }
    }

    [TestCase(StartupDisabledBy.User, "You turned this off in Windows. To turn it back on, open Windows Settings and go to Apps > Startup.")]
    [TestCase(StartupDisabledBy.Policy, "This setting is controlled by system policy and can't be changed here.")]
    public void StartupSettingsSection_DisabledBy_ShowsEnglishReason(StartupDisabledBy disabledBy, string expected) {
        IRenderedComponent<StartupSettingsSection> cut = Context.Render<StartupSettingsSection>(parameters => parameters
            .Add(section => section.DisabledBy, disabledBy)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain(expected));
            Assert.That(EnglishTextTests.ContainsCjk(cut.GetVisibleText()), Is.False);
        }
    }

    [Test]
    public void StartupSettingsSection_ParameterIsEmptyString_UsesEmptyStringInsteadOfResource() {
        IRenderedComponent<StartupSettingsSection> cut = Context.Render<StartupSettingsSection>(parameters => parameters
            .Add(section => section.Title, "")
        );

        Assert.That(cut.Find("h6").TextContent, Is.Empty);
    }

    [Test]
    public void CloseBehaviorSettingsSection_Default_ShowsEnglishTexts() {
        IRenderedComponent<CloseBehaviorSettingsSection<CloseOption>> cut
            = Context.Render<CloseBehaviorSettingsSection<CloseOption>>(parameters => parameters
                .Add(section => section.Value, CloseOption.Exit)
                .Add(section => section.Options, [new SettingOption<CloseOption> { Value = CloseOption.Exit, Text = "Exit" }])
            );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find("h6").TextContent, Is.EqualTo("When closing the window"));
            Assert.That(cut.Find("fieldset legend").TextContent, Is.EqualTo("Close behavior"));
        }
    }

    [Test]
    public async Task OperationProgressList_Default_ShowsEnglishTextsAsync() {
        BusyCoordinator coordinator = new();
        Context.Services.AddSingleton<IOperationTracker>(coordinator);
        IRenderedComponent<OperationProgressList> empty = Context.Render<OperationProgressList>();
        Assert.That(empty.GetVisibleText(), Does.Contain("No operations are running"));

        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("Export");
        IRenderedComponent<OperationProgressList> running = Context.Render<OperationProgressList>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(running.GetVisibleText(), Does.Contain("Processing…"));
            Assert.That(running.HasButton("Cancel"), Is.True);
        }
    }

    [Test]
    public async Task BusyIndicator_UnnamedAndMultiple_ShowEnglishTextAsync() {
        BusyCoordinator coordinator = new();
        Context.Services.AddSingleton<IOperationTracker>(coordinator);
        Context.Services.AddSingleton<IBusyCoordinator>(coordinator);
        await using IOperationLease first = await coordinator.BeginOperationAsync();
        IRenderedComponent<BusyIndicator> unnamed = Context.Render<BusyIndicator>();
        string unnamedText = unnamed.GetVisibleText();

        await using ITrackedOperation second = await coordinator.BeginTrackedOperationAsync("Other");
        IRenderedComponent<BusyIndicator> multiple = Context.Render<BusyIndicator>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(unnamedText, Does.Contain("Operation in progress"));
            Assert.That(multiple.GetVisibleText(), Does.Contain("2 operations in progress"));
        }
    }

    [Test]
    public async Task ThemeService_SaveFails_ErrorMessageIsEnglishAsync() {
        store.SaveAsync(Arg.Any<ThemeMode>(), Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("denied"));
        ThemeService service = new(store);

        await service.SetModeAsync(ThemeMode.Light);

        Assert.That(service.SaveErrorMessage, Is.EqualTo("Couldn't save the theme setting."));
    }

    [Test]
    public void PageErrorBoundary_ChildThrows_ShowsEnglishErrorScreen() {
        Context.Services.AddSingleton<ILogger<PageErrorBoundary>>(new ListLogger<PageErrorBoundary>());

        IRenderedComponent<PageErrorBoundary> boundary = Context.Render<PageErrorBoundary>(parameters => parameters
            .AddChildContent<ThrowingComponent>(child => child.Add(component => component.ShouldThrow, () => true))
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(boundary.Markup, Does.Contain("Something went wrong on this screen"));
            Assert.That(boundary.HasButton("Retry"), Is.True);
        }
    }

    [Test]
    public void AppShell_UnknownRoute_ShowsEnglishNotFound() {
        IRenderedComponent<AppShell> shell = Context.Render<AppShell>(parameters => parameters
            .Add(component => component.AppAssembly, typeof(TestPage).Assembly)
            .Add(component => component.DefaultLayout, typeof(TestLayout))
        );

        Assert.That(shell.Find(".test-layout").TextContent, Does.Contain("We couldn't find this page."));
    }

    [Test]
    public void AppLayout_Default_HasEnglishNavToggleName() {
        IRenderedComponent<AppLayout> cut = Context.Render<AppLayout>();

        Assert.That(cut.FindButton("Open or close navigation").GetAttribute("title"), Is.EqualTo("Open or close navigation"));
    }

    private enum CloseOption {
        Exit
    }

    [TestCase(ExternalLaunchStatus.Started, "Opened the data folder: C:\\data")]
    [TestCase(ExternalLaunchStatus.Rejected, "Couldn't open the data folder. The folder path isn't valid.")]
    [TestCase(ExternalLaunchStatus.NotFound, "Couldn't find the data folder. Make sure the location exists and is a folder.")]
    [TestCase(ExternalLaunchStatus.Failed, "Couldn't open the data folder. Try again.")]
    public void AboutSection_DataDirectory_ShowsEnglishButtonAndMessage(ExternalLaunchStatus status, string expected) {
        ISnackbar snackbar = Substitute.For<ISnackbar>();
        Context.Services.AddSingleton(snackbar);
        IExternalLauncher launcher = Substitute.For<IExternalLauncher>();
        launcher.OpenFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(status));
        Context.Services.AddSingleton(launcher);
        IRenderedComponent<AboutSection> cut = Context.Render<AboutSection>(parameters => parameters
            .Add(section => section.AppName, "Workbench")
            .Add(section => section.Version, "2.4.0")
            .Add(section => section.DataDirectory, @"C:\data")
        );

        cut.FindButton("Open data folder").Click();

        object?[] arguments = snackbar.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(ISnackbar.Add))
            .GetArguments();
        Assert.That(arguments[0], Is.EqualTo(expected));
    }
}
