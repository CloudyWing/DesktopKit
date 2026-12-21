using System.Runtime.CompilerServices;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 記錄各視窗的關閉狀態機，讓同一個視窗上的 <see cref="BlazorWebViewHost" /> 在關閉流程進行中不重建，
/// 不需要 App 另外設定忙碌判斷。以弱參考保存，不延長視窗的存活時間。
/// </summary>
internal static class CloseStateRegistry {
    private static readonly ConditionalWeakTable<object, CloseCoordinator> Table = [];

    internal static void Register(object window, CloseCoordinator coordinator) {
        Table.AddOrUpdate(window, coordinator);
    }

    internal static void Unregister(object window, CloseCoordinator coordinator) {
        if (Table.TryGetValue(window, out CloseCoordinator? current) && ReferenceEquals(current, coordinator)) {
            Table.Remove(window);
        }
    }

    internal static bool IsCloseInProgress(object? window) {
        return window is not null
            && Table.TryGetValue(window, out CloseCoordinator? coordinator)
            && coordinator.IsCloseInProgress;
    }
}
