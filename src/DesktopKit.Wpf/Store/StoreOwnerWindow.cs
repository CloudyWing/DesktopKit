using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 取得 Store 查詢要綁定的主視窗代碼。
/// </summary>
internal static class StoreOwnerWindow {
    public static Task<nint> GetHandleAsync(CancellationToken cancellationToken) {
        return GetHandleAsync(Application.Current, cancellationToken);
    }

    internal static async Task<nint> GetHandleAsync(Application? application, CancellationToken cancellationToken) {
        if (application is null || application.Dispatcher.HasShutdownStarted) {
            return 0;
        }

        return await application.Dispatcher
            .InvokeAsync(
                () => application.MainWindow is Window window ? new WindowInteropHelper(window).Handle : 0,
                DispatcherPriority.Normal,
                cancellationToken
            )
            .Task
            .ConfigureAwait(false);
    }
}
