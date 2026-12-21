using System.ComponentModel;
using System.Diagnostics;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 等待重啟前的舊程序結束，使新程序在單一執行個體協商之前，舊程序已不再回應啟用管道。
/// </summary>
internal static class PreviousProcessWaiter {
    /// <summary>
    /// 等待指定識別碼的程序結束。
    /// </summary>
    /// <remarks>
    /// 查不到程序或查詢擲出 <see cref="ArgumentException" />、<see cref="InvalidOperationException" />、<see cref="Win32Exception" /> 時不等待；
    /// 識別碼已被啟動時間晚於目前程序的程序使用（含識別碼就是目前程序）時，該程序不是舊程序，同樣不等待。
    /// </remarks>
    /// <param name="processId">舊程序的識別碼。</param>
    /// <param name="timeout">等待上限。</param>
    /// <param name="currentProcessStartTime">目前程序的啟動時間；為 <see langword="null" /> 時讀取目前程序，供測試指定。</param>
    /// <returns>等待結果。</returns>
    internal static PreviousProcessWaitResult Wait(int processId, TimeSpan timeout, DateTime? currentProcessStartTime = null) {
        if (processId == Environment.ProcessId) {
            return PreviousProcessWaitResult.Reused;
        }

        try {
            using Process previous = Process.GetProcessById(processId);
            DateTime selfStartTime = currentProcessStartTime ?? GetCurrentProcessStartTime();
            if (previous.StartTime > selfStartTime) {
                return PreviousProcessWaitResult.Reused;
            }

            return previous.WaitForExit(timeout)
                ? PreviousProcessWaitResult.Exited
                : PreviousProcessWaitResult.TimedOut;
        } catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception) {
            // 程序不存在、已結束或無法查詢時，沒有可等待的對象。
            return PreviousProcessWaitResult.NotRunning;
        }
    }

    private static DateTime GetCurrentProcessStartTime() {
        using Process self = Process.GetCurrentProcess();
        return self.StartTime;
    }
}
