using System.Windows;
using System.Windows.Interop;
using CloudyWing.DesktopKit.Testing.Desktop;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing.Desktop;

[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class NativeWindowsTests {
    [Test]
    public void GetState_WindowThroughLifetime_ReflectsCurrentState() {
        Window window = new() { Width = 200, Height = 100, ShowActivated = false, ShowInTaskbar = false };
        try {
            nint handle = new WindowInteropHelper(window).EnsureHandle();
            int processId = Environment.ProcessId;

            using (Assert.EnterMultipleScope()) {
                Assert.That(NativeWindows.GetState(handle, processId), Is.EqualTo(DesktopWindowState.Hidden));
                Assert.That(NativeWindows.GetState(handle, processId + 1), Is.Null);
                Assert.That(NativeWindows.IsResponding(handle, TimeSpan.FromSeconds(1)), Is.True);

                window.Show();
                Assert.That(NativeWindows.GetState(handle, processId), Is.EqualTo(DesktopWindowState.Visible));

                window.WindowState = WindowState.Minimized;
                Assert.That(NativeWindows.GetState(handle, processId), Is.EqualTo(DesktopWindowState.Minimized));

                window.Close();
                Assert.That(NativeWindows.GetState(handle, processId), Is.Null);
                Assert.That(NativeWindows.IsResponding(handle, TimeSpan.FromSeconds(1)), Is.False);
            }
        } finally {
            window.Close();
        }
    }
}
