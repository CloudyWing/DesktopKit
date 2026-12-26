using CloudyWing.DesktopKit.Core;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 接收從檔案總管拖進來的檔案與資料夾，並回報完整路徑的拖放區。
/// </summary>
/// <remarks>
/// <para>
/// 需要由 <c>BlazorWebViewHost</c> 承載，且容器註冊了 <see cref="IFileDropRegistry" />
/// （<c>AddDesktopKitMudBlazor</c> 已包含）。條件不符時元件照常顯示，但不接收拖放。
/// </para>
/// <para>
/// 元件不讀取檔案內容，也不開啟任何項目。
/// </para>
/// </remarks>
public sealed partial class FileDropZone : ComponentBase, IAsyncDisposable {
    private const string ModulePath = "./_content/CloudyWing.DesktopKit.MudBlazor/FileDropZone.razor.js";

    private static readonly char[] InvalidExtensionCharacters = ['*', '?', ';', '|', '\\', '/', ':', '"', '<', '>'];

    private ElementReference root;
    private IJSObjectReference? module;
    private IDisposable? registration;
    private HashSet<string>? allowedExtensions;
    private Task lastDrop = Task.CompletedTask;
    private bool isDragOver;
    private bool isDisposed;

    /// <summary>
    /// 取得或設定接受的副檔名（含前置點，例如 <c>.txt</c>），比對不分大小寫，不套用到資料夾。
    /// </summary>
    /// <value>為 <see langword="null" /> 或空集合時接受任何副檔名。</value>
    [Parameter]
    public IReadOnlyCollection<string>? AllowedExtensions { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出是否接受資料夾。
    /// </summary>
    [Parameter]
    public bool AllowFolders { get; set; } = true;

    /// <summary>
    /// 取得或設定一個值，用以指出是否停用拖放區。
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// 取得或設定拖放區顯示的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>
    /// 取得或設定取代 <see cref="Text" /> 的自訂內容。
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// 取得或設定附加到根元素的 CSS 類別。
    /// </summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>
    /// 取得或設定檔案拖曳在上方時附加的 CSS 類別。
    /// </summary>
    [Parameter]
    public string? DragOverClass { get; set; }

    /// <summary>
    /// 取得或設定放開檔案後的回呼。沒有任何接受或未接受的項目時不觸發。
    /// </summary>
    [Parameter]
    public EventCallback<FileDropResult> OnDropped { get; set; }

    [Inject]
    private IJSRuntime JavaScript { get; set; } = null!;

    private string ResolvedText => Text ?? FileDropTexts.DefaultText;

    private string CssClass => string.Join(
        ' ',
        new[] {
            "dk-file-drop",
            isDragOver ? "dk-file-drop-over" : null,
            isDragOver ? DragOverClass : null,
            Disabled ? "dk-file-drop-disabled" : null,
            Class
        }.Where(name => !string.IsNullOrWhiteSpace(name))
    );

    private ILogger Logger
        => Services.GetService(typeof(ILogger<FileDropZone>)) as ILogger ?? NullLogger.Instance;

    /// <inheritdoc />
    public async ValueTask DisposeAsync() {
        if (isDisposed) {
            return;
        }

        isDisposed = true;
        Release();
        if (module is not null) {
            await DisposeModuleAsync(module).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet() {
        allowedExtensions = BuildExtensionSet(AllowedExtensions);
        UpdateRegistration();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender) {
        if (firstRender) {
            await LoadModuleAsync();
        }

        UpdateRegistration();
    }

    private static HashSet<string>? BuildExtensionSet(IReadOnlyCollection<string>? extensions) {
        if (extensions is null || extensions.Count == 0) {
            return null;
        }

        foreach (string extension in extensions) {
            if (extension is null
                || extension.Length < 2
                || extension[0] != '.'
                || extension.IndexOfAny(InvalidExtensionCharacters) >= 0
                || extension.Any(character => char.IsWhiteSpace(character) || char.IsControl(character))
            ) {
                throw new ArgumentException(
                    "副檔名必須是 . 加一個以上的字元，且不可含萬用字元、分隔字元、空白或控制字元。",
                    nameof(AllowedExtensions)
                );
            }
        }

        return new HashSet<string>(extensions, StringComparer.OrdinalIgnoreCase);
    }

    private static string GetDisplayName(string path) {
        string trimmed = Path.TrimEndingDirectorySeparator(path);
        string name = Path.GetFileName(trimmed);
        return name.Length == 0 ? trimmed : name;
    }

    private static async Task DisposeModuleAsync(IJSObjectReference reference) {
        try {
            await reference.DisposeAsync().ConfigureAwait(false);
        } catch (Exception ex) when (ex is JSDisconnectedException or ObjectDisposedException or OperationCanceledException) {
            // WebView 已關閉或重建，模組參考隨之失效。
        }
    }

    private async Task LoadModuleAsync() {
        IJSObjectReference loaded;
        try {
            loaded = await JavaScript.InvokeAsync<IJSObjectReference>("import", ModulePath);
        } catch (Exception ex) when (ex is JSDisconnectedException or ObjectDisposedException or OperationCanceledException) {
            return;
        } catch (JSException ex) {
            LogModuleLoadFailed(Logger, ex);
            return;
        }

        if (isDisposed) {
            await DisposeModuleAsync(loaded);
            return;
        }

        module = loaded;
    }

    private void UpdateRegistration() {
        if (Disabled || isDisposed) {
            Release();
            return;
        }

        if (registration is null
            && module is not null
            && Services.GetService(typeof(IFileDropRegistry)) is IFileDropRegistry registry
        ) {
            registration = registry.Attach(new Target(this));
        }
    }

    private void Release() {
        isDragOver = false;
        IDisposable? current = registration;
        registration = null;
        current?.Dispose();
    }

    private async Task<bool> HitTestAsync(double xRatio, double yRatio) {
        bool isHit = false;
        try {
            await InvokeAsync(async () => {
                if (!isDisposed && !Disabled && module is not null) {
                    isHit = await module.InvokeAsync<bool>("hitTest", root, xRatio, yRatio);
                }
            });
        } catch (Exception ex) when (ex is JSDisconnectedException or ObjectDisposedException) {
            return false;
        }

        return isHit;
    }

    private Task SetDragOverAsync(bool value) {
        return InvokeAsync(() => {
            bool next = value && !Disabled && !isDisposed;
            if (isDragOver != next) {
                isDragOver = next;
                StateHasChanged();
            }
        });
    }

    private Task DropAsync(FileDropData data) {
        return InvokeAsync(async () => {
            // 停用再啟用會重新登錄目標，宿主的交付順序不涵蓋重新登錄前仍在執行的回呼，因此由元件排序。
            Task previous = lastDrop;
            TaskCompletionSource completion = new();
            lastDrop = completion.Task;
            try {
                await previous;
                await HandleDropAsync(data);
            } finally {
                completion.SetResult();
            }
        });
    }

    private async Task HandleDropAsync(FileDropData data) {
        if (isDisposed || Disabled) {
            return;
        }

        FileDropResult result = Evaluate(data);
        if (result.Accepted.Count == 0 && result.Rejected.Count == 0) {
            return;
        }

        try {
            await OnDropped.InvokeAsync(result);
            StateHasChanged();
        } catch (Exception ex) {
            await DispatchExceptionAsync(ex);
        }
    }

    private FileDropResult Evaluate(FileDropData data) {
        List<FileDropItem> accepted = [];
        List<FileDropRejection> rejected = [];
        foreach (FileDropItem item in data.Items) {
            FileDropRejectionReason? reason = null;
            if (item.IsFolder) {
                if (!AllowFolders) {
                    reason = FileDropRejectionReason.FolderNotAllowed;
                }
            } else if (allowedExtensions is not null && !allowedExtensions.Contains(Path.GetExtension(item.Path))) {
                reason = FileDropRejectionReason.ExtensionNotAllowed;
            }

            if (reason.HasValue) {
                rejected.Add(new FileDropRejection { Name = GetDisplayName(item.Path), Reason = reason.Value });
            } else {
                accepted.Add(item);
            }
        }

        rejected.AddRange(data.UnresolvedNames.Select(name => new FileDropRejection {
            Name = name,
            Reason = FileDropRejectionReason.PathUnavailable
        }));

        return new FileDropResult { Accepted = accepted, Rejected = rejected };
    }

    [LoggerMessage(EventId = 3401, Level = LogLevel.Warning, Message = "載入拖放區腳本失敗，此拖放區不接收拖放。")]
    private static partial void LogModuleLoadFailed(ILogger logger, Exception exception);

    private sealed class Target : IFileDropTarget {
        private readonly FileDropZone owner;

        public Target(FileDropZone owner) {
            this.owner = owner;
        }

        public Task<bool> HitTestAsync(double xRatio, double yRatio) {
            return owner.HitTestAsync(xRatio, yRatio);
        }

        public Task SetDragOverAsync(bool isDragOver) {
            return owner.SetDragOverAsync(isDragOver);
        }

        public Task DropAsync(FileDropData data) {
            return owner.DropAsync(data);
        }
    }
}
