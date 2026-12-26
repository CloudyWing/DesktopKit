using System.Reflection;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Native;

[TestFixture]
public sealed class NativeServiceContractTests {
    [Test]
    public async Task FakeFileDialogService_SelectionAndCancel_FollowContractAsync() {
        IFileDialogService service = new FakeFileDialogService();

        string? picked = await service.PickFileAsync(new FilePickerOptions { Title = "pick" });
        string? folder = await service.PickFolderAsync(new FolderPickerOptions { Title = "folder" });
        string? saved = await service.PickSaveFileAsync(new SaveFilePickerOptions { SuggestedFileName = "a.json", DefaultExtension = ".json" });
        string? canceled = await service.PickFileAsync(new FilePickerOptions { Title = "cancel" });

        using (Assert.EnterMultipleScope()) {
            Assert.That(picked, Is.EqualTo(@"C:\data\picked.json"));
            Assert.That(folder, Is.EqualTo(@"C:\data"));
            Assert.That(saved, Is.EqualTo(Path.Combine(@"C:\data", "a.json")));
            Assert.That(canceled, Is.Null);
        }
    }

    [Test]
    public async Task FakeFileDialogService_TokenCanceledBeforeShow_ThrowsOperationCanceledExceptionAsync() {
        IFileDialogService service = new FakeFileDialogService();
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(
            async () => await service.PickFileAsync(new FilePickerOptions(), cancellation.Token)
        );
    }

    [Test]
    public async Task FakeClipboardService_SetThenGet_RoundTripsTextAsync() {
        IClipboardService service = new FakeClipboardService();

        bool set = await service.TrySetTextAsync("複製的文字");
        string? text = await service.TryGetTextAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(set, Is.True);
            Assert.That(text, Is.EqualTo("複製的文字"));
        }
    }

    [Test]
    public async Task FakeClipboardService_ClipboardOccupied_ReturnsFalseAndNullWithoutThrowingAsync() {
        IClipboardService service = new FakeClipboardService { IsOccupied = true };

        bool set = await service.TrySetTextAsync("text");
        string? text = await service.TryGetTextAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(set, Is.False);
            Assert.That(text, Is.Null);
        }
    }

    [Test]
    public async Task FakeClipboardService_NullText_ThrowsArgumentNullExceptionAsync() {
        IClipboardService service = new FakeClipboardService();

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await service.TrySetTextAsync(null!));
    }

    [Test]
    public async Task FakeClipboardService_NoText_ReturnsNullAsync() {
        IClipboardService service = new FakeClipboardService();

        string? text = await service.TryGetTextAsync();

        Assert.That(text, Is.Null);
    }

    [Test]
    public void PickerOptions_Defaults_AreNullAndEmptyFilters() {
        FilePickerOptions file = new();
        FolderPickerOptions folder = new();
        SaveFilePickerOptions save = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(file.Title, Is.Null);
            Assert.That(file.InitialDirectory, Is.Null);
            Assert.That(file.Filters, Is.Not.Null.And.Empty);
            Assert.That(file.SuggestedFileName, Is.Null);
            Assert.That(folder.Title, Is.Null);
            Assert.That(folder.InitialDirectory, Is.Null);
            Assert.That(save.Title, Is.Null);
            Assert.That(save.InitialDirectory, Is.Null);
            Assert.That(save.Filters, Is.Not.Null.And.Empty);
            Assert.That(save.SuggestedFileName, Is.Null);
            Assert.That(save.DefaultExtension, Is.Null);
            Assert.That(save.IsOverwritePromptEnabled, Is.True);
        }
    }

    [Test]
    public void FileTypeFilter_SameValues_AreEqual() {
        FileTypeFilter first = new() { Description = "JSON", Extensions = [".json"] };
        FileTypeFilter same = new() { Description = "JSON", Extensions = [".json"] };
        FileTypeFilter differentExtension = new() { Description = "JSON", Extensions = [".txt"] };
        FileTypeFilter differentDescription = new() { Description = "Text", Extensions = [".json"] };
        FileTypeFilter allFiles = new() { Description = "所有檔案", Extensions = [] };

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(same));
            Assert.That(first == same, Is.True);
            Assert.That(first.GetHashCode(), Is.EqualTo(same.GetHashCode()));
            Assert.That(first, Is.Not.EqualTo(differentExtension));
            Assert.That(first, Is.Not.EqualTo(differentDescription));
            Assert.That(allFiles.Extensions, Is.Empty);
        }
    }

    [Test]
    public void FileTypeFilter_NullExtensions_ThrowsArgumentNullException() {
        FileTypeFilter valid = new() { Description = "JSON", Extensions = [".json"] };

        using (Assert.EnterMultipleScope()) {
            Assert.That(() => new FileTypeFilter {
                Description = "JSON",
                Extensions = null!
            }, Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => valid with { Extensions = null! }, Throws.TypeOf<ArgumentNullException>());
        }
    }

    [Test]
    public void PickerOptions_NullFilters_ThrowsArgumentNullException() {
        FilePickerOptions file = new();
        SaveFilePickerOptions save = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(() => file with { Filters = null! }, Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => save with { Filters = null! }, Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => new FilePickerOptions { Filters = null! }, Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => new SaveFilePickerOptions { Filters = null! }, Throws.TypeOf<ArgumentNullException>());
        }
    }

    [Test]
    public void FilePickerOptions_SameFilterContentInDifferentLists_AreEqual() {
        FilePickerOptions first = new() { Title = "pick", Filters = [new FileTypeFilter {
            Description = "JSON",
            Extensions = [".json"]
        }], InitialDirectory = "C:\\Data", SuggestedFileName = "a.json" };
        FilePickerOptions same = new() { Title = "pick", Filters = [new FileTypeFilter {
            Description = "JSON",
            Extensions = [".json"]
        }], InitialDirectory = "C:\\Data", SuggestedFileName = "a.json" };
        FilePickerOptions differentFilter = first with { Filters = [new FileTypeFilter {
            Description = "Text",
            Extensions = [".txt"]
        }] };
        FilePickerOptions differentTitle = first with { Title = "other" };
        FilePickerOptions differentName = first with { SuggestedFileName = "b.json" };

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(same));
            Assert.That(first == same, Is.True);
            Assert.That(first.GetHashCode(), Is.EqualTo(same.GetHashCode()));
            Assert.That(first, Is.Not.EqualTo(differentFilter));
            Assert.That(first, Is.Not.EqualTo(differentTitle));
            Assert.That(first, Is.Not.EqualTo(differentName));
        }
    }

    [Test]
    public void SaveFilePickerOptions_SameFilterContentInDifferentLists_AreEqual() {
        SaveFilePickerOptions first = new() {
            Title = "save",
            Filters = [new FileTypeFilter { Description = "JSON", Extensions = [".json"] }],
            SuggestedFileName = "a.json",
            DefaultExtension = ".json"
        };
        SaveFilePickerOptions same = new() {
            Title = "save",
            Filters = [new FileTypeFilter { Description = "JSON", Extensions = [".json"] }],
            SuggestedFileName = "a.json",
            DefaultExtension = ".json"
        };
        SaveFilePickerOptions differentFilter = first with { Filters = [] };
        SaveFilePickerOptions differentName = first with { SuggestedFileName = "b.json" };
        SaveFilePickerOptions differentOverwritePrompt = first with { IsOverwritePromptEnabled = false };

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(same));
            Assert.That(first == same, Is.True);
            Assert.That(first.GetHashCode(), Is.EqualTo(same.GetHashCode()));
            Assert.That(first, Is.Not.EqualTo(differentFilter));
            Assert.That(first, Is.Not.EqualTo(differentName));
            Assert.That(first, Is.Not.EqualTo(differentOverwritePrompt));
        }
    }

    [Test]
    public void IFileDialogService_Methods_DoNotTakeWin32FilterString() {
        MethodInfo[] methods = typeof(IFileDialogService).GetMethods();

        using (Assert.EnterMultipleScope()) {
            Assert.That(methods, Has.Length.EqualTo(3));
            foreach (MethodInfo method in methods) {
                ParameterInfo[] parameters = method.GetParameters();
                Assert.That(parameters.Select(parameter => parameter.Name), Has.None.EqualTo("filter"), method.Name);
                Assert.That(parameters.Select(parameter => parameter.ParameterType), Has.None.EqualTo(typeof(string)), method.Name);
            }
        }
    }

    private sealed class FakeFileDialogService : IFileDialogService {
        public Task<string?> PickFileAsync(FilePickerOptions options, CancellationToken cancellationToken = default) {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(options.Title == "cancel" ? null : @"C:\data\picked.json");
        }

        public Task<string?> PickFolderAsync(FolderPickerOptions options, CancellationToken cancellationToken = default) {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<string?>(@"C:\data");
        }

        public Task<string?> PickSaveFileAsync(SaveFilePickerOptions options, CancellationToken cancellationToken = default) {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<string?>(Path.Combine(@"C:\data", options.SuggestedFileName ?? "new"));
        }
    }

    private sealed class FakeClipboardService : IClipboardService {
        private string? clipboardText;

        public bool IsOccupied { get; set; }

        public Task<bool> TrySetTextAsync(string text, CancellationToken cancellationToken = default) {
            ArgumentNullException.ThrowIfNull(text);
            if (IsOccupied) {
                return Task.FromResult(false);
            }

            clipboardText = text;
            return Task.FromResult(true);
        }

        public Task<string?> TryGetTextAsync(CancellationToken cancellationToken = default) {
            return Task.FromResult(IsOccupied ? null : clipboardText);
        }
    }
}
