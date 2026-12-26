using System.Windows;
using Microsoft.Win32;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 實際顯示對話框的接縫，只在 UI 執行緒呼叫，使用者取消時回傳 <see langword="null" />。
/// </summary>
internal interface IDialogRunner {
    string? ShowOpenFile(OpenFileDialogRequest request);

    IReadOnlyList<string>? ShowOpenFiles(OpenFileDialogRequest request);

    string? ShowPickFolder(FolderDialogRequest request);

    string? ShowSaveFile(SaveFileDialogRequest request);
}

/// <summary>
/// 以 <c>Microsoft.Win32</c> 的對話框實作 <see cref="IDialogRunner" />。
/// </summary>
internal sealed class WpfDialogRunner : IDialogRunner {
    public string? ShowOpenFile(OpenFileDialogRequest request) {
        OpenFileDialog dialog = CreateOpenDialog(request, false);
        return Show(dialog) ? dialog.FileName : null;
    }

    public IReadOnlyList<string>? ShowOpenFiles(OpenFileDialogRequest request) {
        OpenFileDialog dialog = CreateOpenDialog(request, true);
        return Show(dialog) ? dialog.FileNames : null;
    }

    public string? ShowPickFolder(FolderDialogRequest request) {
        OpenFolderDialog dialog = new() { Multiselect = false };
        if (request.Title is not null) {
            dialog.Title = request.Title;
        }

        if (request.InitialDirectory is not null) {
            dialog.InitialDirectory = request.InitialDirectory;
        }

        Window? owner = GetOwner();
        bool? result = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return result == true ? dialog.FolderName : null;
    }

    public string? ShowSaveFile(SaveFileDialogRequest request) {
        SaveFileDialog dialog = CreateSaveDialog(request);
        return Show(dialog) ? dialog.FileName : null;
    }

    internal static SaveFileDialog CreateSaveDialog(SaveFileDialogRequest request) {
        SaveFileDialog dialog = new() {
            AddExtension = true,
            OverwritePrompt = request.IsOverwritePromptEnabled,
            CheckPathExists = true
        };
        ApplyCommon(dialog, request.Title, request.Filter, request.InitialDirectory);
        if (request.SuggestedFileName is not null) {
            dialog.FileName = request.SuggestedFileName;
        }

        if (request.DefaultExtension is not null) {
            dialog.DefaultExt = request.DefaultExtension;
        }

        return dialog;
    }

    internal static OpenFileDialog CreateOpenDialog(OpenFileDialogRequest request, bool multiselect) {
        OpenFileDialog dialog = new() {
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = multiselect
        };
        ApplyCommon(dialog, request.Title, request.Filter, request.InitialDirectory);
        if (request.SuggestedFileName is not null) {
            dialog.FileName = request.SuggestedFileName;
        }

        return dialog;
    }

    private static void ApplyCommon(FileDialog dialog, string? title, string? filter, string? initialDirectory) {
        if (title is not null) {
            dialog.Title = title;
        }

        if (filter is not null) {
            dialog.Filter = filter;
            dialog.FilterIndex = 1;
        }

        if (initialDirectory is not null) {
            dialog.InitialDirectory = initialDirectory;
        }
    }

    private static bool Show(CommonDialog dialog) {
        Window? owner = GetOwner();
        bool? result = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return result == true;
    }

    // 以未顯示或已隱藏（縮到系統匣、啟動時最小化的隱藏狀態）的視窗為 owner，對話框可能無法出現在最上層，因此只在主視窗可見時指定 owner。
    private static Window? GetOwner() {
        Window? mainWindow = Application.Current?.MainWindow;
        return mainWindow is { IsVisible: true } ? mainWindow : null;
    }
}
