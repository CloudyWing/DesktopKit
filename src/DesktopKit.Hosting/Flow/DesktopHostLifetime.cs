using Microsoft.Extensions.Hosting;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 桌面 App 使用的 <see cref="IHostLifetime" />：不處理主控台訊號，也不等待處理序結束，生命週期由 WPF 的 <c>Application</c> 決定。
/// </summary>
internal sealed class DesktopHostLifetime : IHostLifetime {
    public Task WaitForStartAsync(CancellationToken cancellationToken) {
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) {
        return Task.CompletedTask;
    }
}
