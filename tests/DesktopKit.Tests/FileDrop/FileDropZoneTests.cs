using Bunit;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.FileDrop;

[TestFixture]
public sealed class FileDropZoneTests : ComponentTestBase {
    private const string ModulePath = "./_content/CloudyWing.DesktopKit.MudBlazor/FileDropZone.razor.js";

    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "資料 夾");

    private BunitJSModuleInterop module = null!;
    private IFileDropRegistry registry = null!;
    private List<FileDropResult> results = null!;

    [SetUp]
    public void SetUp() {
        SetUpContext();
        Context.Services.AddDesktopKitFileDrop();
        module = Context.JSInterop.SetupModule(ModulePath);
        module.Mode = JSRuntimeMode.Loose;
        results = [];
    }

    [TearDown]
    public async Task TearDownAsync() {
        await TearDownContextAsync();
    }

    [Test]
    public void Render_Enabled_RegistersOneTarget() {
        Render();

        Assert.That(registry.Targets, Has.Count.EqualTo(1));
    }

    [Test]
    public void Render_Disabled_DoesNotRegisterAndMarksDisabled() {
        IRenderedComponent<FileDropZone> cut = Render(parameters => parameters.Add(zone => zone.Disabled, true));

        using (Assert.EnterMultipleScope()) {
            Assert.That(registry.Targets, Is.Empty);
            Assert.That(cut.Find(".dk-file-drop").GetAttribute("aria-disabled"), Is.EqualTo("true"));
            Assert.That(cut.Find(".dk-file-drop").ClassList, Does.Contain("dk-file-drop-disabled"));
        }
    }

    [Test]
    public void Disabled_ToggledOnAndOff_ReleasesAndRegistersAgain() {
        IRenderedComponent<FileDropZone> cut = Render();

        cut.Render(parameters => parameters.Add(zone => zone.Disabled, true));
        int whileDisabled = registry.Targets.Count;
        cut.Render(parameters => parameters.Add(zone => zone.Disabled, false));

        using (Assert.EnterMultipleScope()) {
            Assert.That(whileDisabled, Is.EqualTo(0));
            Assert.That(registry.Targets, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task DropAsync_DisabledAndEnabledWhileHandlerRunning_WaitsForPreviousHandlerAsync() {
        TaskCompletionSource handler = new();
        List<string> started = [];
        IRenderedComponent<FileDropZone> cut = Render(onDropped: async result => {
            started.Add(Path.GetFileName(result.Accepted.Single().Path));
            if (started.Count == 1) {
                await handler.Task;
            }
        });
        Task first = DropAsync([Item(Path.Combine(Folder, "first.txt"))]);

        cut.Render(parameters => parameters.Add(zone => zone.Disabled, true));
        cut.Render(parameters => parameters.Add(zone => zone.Disabled, false));
        Task second = DropAsync([Item(Path.Combine(Folder, "second.txt"))]);
        string[] whileRunning = [.. started];
        handler.SetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10));

        using (Assert.EnterMultipleScope()) {
            Assert.That(whileRunning, Is.EqualTo(new[] { "first.txt" }));
            Assert.That(started, Is.EqualTo(new[] { "first.txt", "second.txt" }));
        }
    }

    [Test]
    public async Task DropAsync_DisabledWhileWaitingForPreviousHandler_IsDiscardedAsync() {
        TaskCompletionSource handler = new();
        int calls = 0;
        IRenderedComponent<FileDropZone> cut = Render(onDropped: async _ => {
            calls++;
            await handler.Task;
        });
        IFileDropTarget target = registry.Targets.Single();
        FileDropData data = new() { Items = [Item(Path.Combine(Folder, "a.txt"))] };
        Task first = target.DropAsync(data);
        Task second = target.DropAsync(data);

        cut.Render(parameters => parameters.Add(zone => zone.Disabled, true));
        handler.SetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.That(calls, Is.EqualTo(1));
    }

    [Test]
    public async Task DropAsync_HandlerDisablesZone_CompletesAndLaterDropIsDeliveredAsync() {
        IRenderedComponent<FileDropZone> cut = null!;
        int calls = 0;
        cut = Render(onDropped: _ => {
            calls++;
            cut.Render(parameters => parameters.Add(zone => zone.Disabled, true));
            return Task.CompletedTask;
        });

        await DropAsync([Item(Path.Combine(Folder, "first.txt"))]).WaitAsync(TimeSpan.FromSeconds(10));
        cut.Render(parameters => parameters.Add(zone => zone.Disabled, false));
        await DropAsync([Item(Path.Combine(Folder, "second.txt"))]).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.That(calls, Is.EqualTo(2));
    }

    [Test]
    public async Task DisposeAsync_Registered_ReleasesTargetAsync() {
        Render();

        await Context.DisposeComponentsAsync();

        Assert.That(registry.Targets, Is.Empty);
    }

    [Test]
    public void Render_ModuleLoadFails_DoesNotRegister() {
        IJSRuntime runtime = Substitute.For<IJSRuntime>();
        runtime.InvokeAsync<IJSObjectReference>(Arg.Any<string>(), Arg.Any<object?[]?>()).Throws(new JSException("x"));
        Context.Services.AddSingleton(runtime);
        ListLogger<FileDropZone> logger = new();
        Context.Services.AddSingleton<ILogger<FileDropZone>>(logger);

        Render();

        using (Assert.EnterMultipleScope()) {
            Assert.That(registry.Targets, Is.Empty);
            Assert.That(logger.Of(LogLevel.Warning).Single().EventId.Id, Is.EqualTo(3401));
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task HitTestAsync_ModuleAnswers_ReturnsAnswerAsync(bool answer) {
        module.Setup<bool>("hitTest", _ => true).SetResult(answer);
        Render();

        bool actual = await registry.Targets.Single().HitTestAsync(0.25, 0.75);

        using (Assert.EnterMultipleScope()) {
            Assert.That(actual, Is.EqualTo(answer));
            Assert.That(module.Invocations["hitTest"].Single().Arguments.Skip(1), Is.EqualTo(new object[] { 0.25, 0.75 }));
        }
    }

    [Test]
    public async Task SetDragOverAsync_Toggled_AddsAndRemovesClassesAsync() {
        IRenderedComponent<FileDropZone> cut = Render(parameters => parameters.Add(zone => zone.DragOverClass, "app-over"));
        IFileDropTarget target = registry.Targets.Single();

        await target.SetDragOverAsync(true);
        string[] over = [.. cut.Find(".dk-file-drop").ClassList];
        await target.SetDragOverAsync(false);

        using (Assert.EnterMultipleScope()) {
            Assert.That(over, Does.Contain("dk-file-drop-over").And.Contain("app-over"));
            Assert.That(cut.Find(".dk-file-drop").ClassList, Does.Not.Contain("dk-file-drop-over").And.Not.Contain("app-over"));
        }
    }

    [Test]
    public async Task DropAsync_ExtensionList_IsCaseInsensitiveAndKeepsOnlyRejectedNamesAsync() {
        string accepted = Path.Combine(Folder, "報 表 一.XLSX");
        string rejected = Path.Combine(Folder, "invalid.zip");
        Render(parameters => parameters.Add(zone => zone.AllowedExtensions, [".xlsx"]));

        await DropAsync([Item(accepted), Item(rejected)], ["郵件 附件.txt"]);

        FileDropResult result = results.Single();
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Accepted.Select(item => item.Path), Is.EqualTo(new[] { accepted }));
            Assert.That(result.Rejected, Is.EqualTo(new[] {
                new FileDropRejection { Name = "invalid.zip", Reason = FileDropRejectionReason.ExtensionNotAllowed },
                new FileDropRejection { Name = "郵件 附件.txt", Reason = FileDropRejectionReason.PathUnavailable }
            }));
        }
    }

    [Test]
    public async Task DropAsync_Folder_IsNotFilteredByExtensionAsync() {
        Render(parameters => parameters.Add(zone => zone.AllowedExtensions, [".xlsx"]));

        await DropAsync([Item(Folder, true)]);

        Assert.That(results.Single().Accepted.Single().Path, Is.EqualTo(Folder));
    }

    [Test]
    public async Task DropAsync_FoldersNotAllowed_RejectsFolderByNameAsync() {
        Render(parameters => parameters.Add(zone => zone.AllowFolders, false));

        await DropAsync([Item(Folder + Path.DirectorySeparatorChar, true)]);

        Assert.That(results.Single().Rejected, Is.EqualTo(new[] {
            new FileDropRejection { Name = "資料 夾", Reason = FileDropRejectionReason.FolderNotAllowed }
        }));
    }

    [Test]
    public async Task DropAsync_NothingDropped_DoesNotRaiseAsync() {
        Render();

        await DropAsync([]);

        Assert.That(results, Is.Empty);
    }

    [TestCase("txt")]
    [TestCase(".")]
    [TestCase("*.txt")]
    [TestCase(".t x")]
    public void AllowedExtensions_Invalid_ThrowsArgumentException(string extension) {
        Assert.Throws<ArgumentException>(
            () => Render(parameters => parameters.Add(zone => zone.AllowedExtensions, [extension]))
        );
    }

    [Test]
    public void Render_ChildContent_ReplacesText() {
        IRenderedComponent<FileDropZone> cut = Render(parameters => parameters
            .Add(zone => zone.Text, "文字")
            .AddChildContent("<span>自訂</span>")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Markup, Does.Contain("自訂"));
            Assert.That(cut.Markup, Does.Not.Contain("文字"));
        }
    }

    private static FileDropItem Item(string path, bool isFolder = false) {
        return new FileDropItem { Path = path, IsFolder = isFolder };
    }

    private IRenderedComponent<FileDropZone> Render(
        Action<ComponentParameterCollectionBuilder<FileDropZone>>? configure = null,
        Func<FileDropResult, Task>? onDropped = null
    ) {
        registry = Context.Services.GetRequiredService<IFileDropRegistry>();
        return Context.Render<FileDropZone>(parameters => {
            if (onDropped is null) {
                parameters.Add(zone => zone.OnDropped, result => results.Add(result));
            } else {
                parameters.Add(zone => zone.OnDropped, onDropped);
            }

            configure?.Invoke(parameters);
        });
    }

    private Task DropAsync(IReadOnlyList<FileDropItem> items, IReadOnlyList<string>? unresolvedNames = null) {
        return registry.Targets.Single().DropAsync(new FileDropData { Items = items, UnresolvedNames = unresolvedNames ?? [] });
    }
}
