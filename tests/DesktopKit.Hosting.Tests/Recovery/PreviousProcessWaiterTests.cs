using System.Diagnostics;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Recovery;

[TestFixture]
internal sealed class PreviousProcessWaiterTests {
    private static readonly TimeSpan LongTimeout = TimeSpan.FromSeconds(30);

    [Test]
    public void Wait_ProcessAlreadyExited_ReturnsNotRunningWithoutWaiting() {
        int processId = StartAndWaitForExit();
        Stopwatch stopwatch = Stopwatch.StartNew();

        PreviousProcessWaitResult result = PreviousProcessWaiter.Wait(processId, LongTimeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(PreviousProcessWaitResult.NotRunning));
            Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(1)));
        }
    }

    [Test]
    public void Wait_ProcessIdDoesNotExist_ReturnsNotRunning() {
        PreviousProcessWaitResult result = PreviousProcessWaiter.Wait(int.MaxValue, LongTimeout);

        Assert.That(result, Is.EqualTo(PreviousProcessWaitResult.NotRunning));
    }

    [Test]
    public void Wait_CurrentProcessId_ReturnsReusedWithoutWaiting() {
        Stopwatch stopwatch = Stopwatch.StartNew();

        PreviousProcessWaitResult result = PreviousProcessWaiter.Wait(Environment.ProcessId, LongTimeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(PreviousProcessWaitResult.Reused));
            Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(1)));
        }
    }

    [Test]
    public void Wait_ProcessStartedAfterCurrentProcess_ReturnsReusedWithoutWaiting() {
        using Process process = StartSleepingProcess(30);
        try {
            Stopwatch stopwatch = Stopwatch.StartNew();

            PreviousProcessWaitResult result = PreviousProcessWaiter.Wait(process.Id, LongTimeout);

            using (Assert.EnterMultipleScope()) {
                Assert.That(result, Is.EqualTo(PreviousProcessWaitResult.Reused));
                Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
            }
        } finally {
            Kill(process);
        }
    }

    [Test]
    public void Wait_ProcessOlderThanCurrentAndExitsInTime_ReturnsExited() {
        using Process process = StartSleepingProcess(2);
        try {
            PreviousProcessWaitResult result = PreviousProcessWaiter.Wait(process.Id, LongTimeout, DateTime.MaxValue);

            Assert.That(result, Is.EqualTo(PreviousProcessWaitResult.Exited));
        } finally {
            Kill(process);
        }
    }

    [Test]
    public void Wait_ProcessOlderThanCurrentAndStillRunning_ReturnsTimedOut() {
        using Process process = StartSleepingProcess(30);
        try {
            PreviousProcessWaitResult result = PreviousProcessWaiter.Wait(process.Id, TimeSpan.FromMilliseconds(300), DateTime.MaxValue);

            Assert.That(result, Is.EqualTo(PreviousProcessWaitResult.TimedOut));
        } finally {
            Kill(process);
        }
    }

    private static int StartAndWaitForExit() {
        int processId;
        using (Process process = Process.Start(CreateStartInfo("/c exit 0"))!) {
            processId = process.Id;
            process.WaitForExit();
        }

        return processId;
    }

    // ping 的次數 n 約等待 n - 1 秒，不依賴主控台輸入，可在無主控台的測試主機執行。
    private static Process StartSleepingProcess(int pings) {
        return Process.Start(CreateStartInfo($"/c ping -n {pings} 127.0.0.1 > nul"))!;
    }

    private static ProcessStartInfo CreateStartInfo(string arguments) {
        return new ProcessStartInfo("cmd.exe", arguments) {
            UseShellExecute = false,
            CreateNoWindow = true
        };
    }

    private static void Kill(Process process) {
        try {
            if (!process.HasExited) {
                process.Kill(entireProcessTree: true);
                process.WaitForExit();
            }
        } catch (InvalidOperationException) {
            // 程序已經結束。
        }
    }
}
