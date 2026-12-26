using System.IO;
using System.Windows;
using System.Windows.Controls;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 在承載 WebView 的容器上接收檔案拖放。只有登錄了拖放目標時才掛事件並設定 <c>AllowDrop</c>。
/// </summary>
/// <remarks>
/// 事件掛在容器上，WebView 重建時不需重新掛接。WebView 控制項本身的 <c>AllowDrop</c> 不變更。
/// </remarks>
internal sealed partial class WebViewFileDropReceiver : IDisposable {
    private readonly Panel container;
    private readonly Func<FrameworkElement?> view;
    private readonly IFileDropRegistry registry;
    private readonly ILogger logger;
    private readonly FileDropCoordinator coordinator;
    private object originalAllowDrop = DependencyProperty.UnsetValue;
    private bool isDisposed;

    internal WebViewFileDropReceiver(Panel container, Func<FrameworkElement?> view, IFileDropRegistry registry, ILogger logger) {
        this.container = container;
        this.view = view;
        this.registry = registry;
        this.logger = logger;
        coordinator = new FileDropCoordinator(() => registry.Targets, logger);
        registry.TargetsChanged += OnTargetsChanged;
        Apply();
    }

    internal bool IsAttached { get; private set; }

    public void Dispose() {
        if (isDisposed) {
            return;
        }

        isDisposed = true;
        registry.TargetsChanged -= OnTargetsChanged;
        if (container.Dispatcher.CheckAccess()) {
            Detach();
        } else if (!container.Dispatcher.HasShutdownStarted) {
            container.Dispatcher.BeginInvoke(Detach);
        }
    }

    private void OnTargetsChanged(object? sender, EventArgs e) {
        if (container.Dispatcher.CheckAccess()) {
            Apply();
        } else if (!container.Dispatcher.HasShutdownStarted) {
            container.Dispatcher.BeginInvoke(Apply);
        }
    }

    // 依目前的目標數量決定狀態，不依賴事件到達的順序。
    private void Apply() {
        if (isDisposed) {
            return;
        }

        if (registry.Targets.Count == 0) {
            Detach();
            return;
        }

        if (IsAttached) {
            return;
        }

        originalAllowDrop = container.ReadLocalValue(UIElement.AllowDropProperty);
        container.AllowDrop = true;
        container.PreviewDragEnter += OnDragMove;
        container.PreviewDragOver += OnDragMove;
        container.PreviewDragLeave += OnDragLeave;
        container.PreviewDrop += OnDrop;
        IsAttached = true;
    }

    private void Detach() {
        if (!IsAttached) {
            return;
        }

        container.PreviewDragEnter -= OnDragMove;
        container.PreviewDragOver -= OnDragMove;
        container.PreviewDragLeave -= OnDragLeave;
        container.PreviewDrop -= OnDrop;
        if (originalAllowDrop == DependencyProperty.UnsetValue) {
            container.ClearValue(UIElement.AllowDropProperty);
        } else {
            container.SetValue(UIElement.AllowDropProperty, originalAllowDrop);
        }

        IsAttached = false;
        coordinator.Reset();
    }

    private void OnDragMove(object sender, DragEventArgs e) {
        if (e.Handled) {
            return;
        }

        try {
            if (!FileDropDataReader.IsFileDrag(e.Data)) {
                e.Effects = DragDropEffects.None;
                return;
            }

            e.Handled = true;
            if (!TryGetPosition(e, out double x, out double y)) {
                e.Effects = DragDropEffects.None;
                coordinator.Leave();
                return;
            }

            coordinator.Move(x, y);
            e.Effects = coordinator.CanDrop ? DragDropEffects.Copy : DragDropEffects.None;
        } catch (Exception ex) {
            e.Effects = DragDropEffects.None;
            LogDragEventFailed(logger, ex.GetType().Name);
        }
    }

    private void OnDragLeave(object sender, DragEventArgs e) {
        if (e.Handled) {
            return;
        }

        try {
            if (FileDropDataReader.IsFileDrag(e.Data)) {
                e.Handled = true;
                coordinator.Leave();
            }
        } catch (Exception ex) {
            LogDragEventFailed(logger, ex.GetType().Name);
        }
    }

    private void OnDrop(object sender, DragEventArgs e) {
        if (e.Handled) {
            return;
        }

        try {
            if (!FileDropDataReader.IsFileDrag(e.Data)) {
                e.Effects = DragDropEffects.None;
                return;
            }

            e.Handled = true;
            if (!TryGetPosition(e, out double x, out double y)) {
                e.Effects = DragDropEffects.None;
                coordinator.Leave();
                return;
            }

            FileDropDataReader.Payload payload = FileDropDataReader.Read(e.Data, logger);
            // 只收 Copy，來源不會因回報結果刪除檔案。回報值依拖曳中最近一次命中，是否交付以放開位置重新判定為準。
            // CanDrop 須在 Drop 清除快取之前讀取。
            e.Effects = coordinator.CanDrop ? DragDropEffects.Copy : DragDropEffects.None;
            coordinator.Drop(x, y, () => FileDropDataReader.Resolve(payload, Directory.Exists));
        } catch (Exception ex) {
            e.Effects = DragDropEffects.None;
            coordinator.Leave();
            LogDragEventFailed(logger, ex.GetType().Name);
        }
    }

    // 只接受複製，來源不允許複製時不接收，避免來源端把檔案視為已搬移。
    private bool TryGetPosition(DragEventArgs e, out double xRatio, out double yRatio) {
        xRatio = 0;
        yRatio = 0;
        FrameworkElement? target = view();
        if ((e.AllowedEffects & DragDropEffects.Copy) == 0 || target is not { ActualWidth: > 0, ActualHeight: > 0 }) {
            return false;
        }

        Point point = e.GetPosition(target);
        xRatio = point.X / target.ActualWidth;
        yRatio = point.Y / target.ActualHeight;
        return true;
    }

    [LoggerMessage(EventId = 4014, Level = LogLevel.Warning, Message = "處理檔案拖放失敗（{ExceptionType}）。")]
    private static partial void LogDragEventFailed(ILogger logger, string exceptionType);
}
