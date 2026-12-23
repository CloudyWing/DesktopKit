using System.IO;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 WPF 內建對話框實作 <see cref="IFileDialogService" />。
/// </summary>
/// <remarks>
/// <para>
/// 所有方法可由任何執行緒呼叫，對話框切到 UI 執行緒顯示，呼叫端不會被模態對話框阻塞。主視窗可見時作為 owner；
/// 主視窗尚未建立、尚未顯示或隱藏到系統匣時不指定 owner。
/// </para>
/// <para>
/// 篩選與預設副檔名不合法時，在呼叫端執行緒擲出 <see cref="ArgumentException" />。應用程式已在關閉時不顯示對話框，視同使用者取消。
/// 呼叫端的權杖已取消時，取消透過回傳的工作傳遞，不在呼叫當下擲出。
/// 對話框本身擲出的例外（例如 COM 錯誤）原樣擲出。
/// </para>
/// </remarks>
public sealed partial class WpfFileDialogService : IFileDialogService {
    private readonly IUiAsyncDispatcher dispatcher;
    private readonly IDialogRunner runner;
    private readonly Func<string, bool> directoryExists;
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 <see cref="WpfFileDialogService" /> 類別的新執行個體。
    /// </summary>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    public WpfFileDialogService(ILogger<WpfFileDialogService>? logger = null)
        : this(new WpfUiAsyncDispatcher(), new WpfDialogRunner(), Directory.Exists, logger) {
    }

    internal WpfFileDialogService(
        IUiAsyncDispatcher dispatcher,
        IDialogRunner runner,
        Func<string, bool> directoryExists,
        ILogger<WpfFileDialogService>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(directoryExists);

        this.dispatcher = dispatcher;
        this.runner = runner;
        this.directoryExists = directoryExists;
        this.logger = logger ?? NullLogger<WpfFileDialogService>.Instance;
    }

    /// <inheritdoc />
    public Task<string?> PickFileAsync(FilePickerOptions options, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(options);

        OpenFileDialogRequest request = new(
            options.Title,
            FileDialogFilterFormatter.Format(options.Filters),
            ExistingDirectoryOrNull(options.InitialDirectory),
            options.SuggestedFileName
        );
        return ShowAsync(() => runner.ShowOpenFile(request), cancellationToken);
    }

    /// <inheritdoc />
    public Task<string?> PickFolderAsync(FolderPickerOptions options, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(options);

        FolderDialogRequest request = new(options.Title, ExistingDirectoryOrNull(options.InitialDirectory));
        return ShowAsync(() => runner.ShowPickFolder(request), cancellationToken);
    }

    /// <inheritdoc />
    public Task<string?> PickSaveFileAsync(SaveFilePickerOptions options, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(options);

        SaveFileDialogRequest request = new(
            options.Title,
            FileDialogFilterFormatter.Format(options.Filters),
            ExistingDirectoryOrNull(options.InitialDirectory),
            options.SuggestedFileName,
            FileDialogFilterFormatter.NormalizeDefaultExtension(options.DefaultExtension)
        );
        return ShowAsync(() => runner.ShowSaveFile(request), cancellationToken);
    }

    private string? ExistingDirectoryOrNull(string? directory) {
        return !string.IsNullOrWhiteSpace(directory) && directoryExists(directory) ? directory : null;
    }

    private async Task<string?> ShowAsync(Func<string?> show, CancellationToken cancellationToken) {
        cancellationToken.ThrowIfCancellationRequested();

        try {
            return await dispatcher.InvokeAsync(() => {
                // 切到 UI 執行緒之後、顯示之前再檢查一次；對話框顯示之後取消權杖不會中斷對話框。
                cancellationToken.ThrowIfCancellationRequested();
                if (dispatcher.HasShutdownStarted) {
                    LogShutdownStarted();
                    return null;
                }

                return show();
            }).ConfigureAwait(false);
        } catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) {
            // Dispatcher 關閉時，排入而尚未執行的委派會被中止，委派內的關閉檢查不會執行；
            // 取消不是呼叫端的權杖造成的，視同應用程式已在關閉，依文件回傳 null。
            LogShutdownStarted();
            return null;
        }
    }

    [LoggerMessage(EventId = 4821, Level = LogLevel.Debug, Message = "應用程式已在關閉，未顯示對話框。")]
    private partial void LogShutdownStarted();
}
