using System.Runtime.InteropServices;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Dialogs;

[TestFixture]
public sealed class ClipboardRetryPolicyTests {
    [TestCase(unchecked((int)0x800401D0))]
    [TestCase(unchecked((int)0x800401D1))]
    [TestCase(unchecked((int)0x800401D2))]
    [TestCase(unchecked((int)0x800401D4))]
    public void IsTransient_ClipboardBusyErrorCodes_ReturnsTrue(int errorCode) {
        using (Assert.EnterMultipleScope()) {
            Assert.That(ClipboardRetryPolicy.IsTransient(new COMException("busy", errorCode)), Is.True);
            Assert.That(ClipboardRetryPolicy.IsTransient(new ExternalException("busy", errorCode)), Is.True);
        }
    }

    [Test]
    public void IsTransient_OtherErrors_ReturnsFalse() {
        Exception[] others = [
            new ArgumentException("x"),
            new InvalidOperationException("x"),
            new COMException("bad data", unchecked((int)0x800401D3)),
            new COMException("fail", unchecked((int)0x80004005))
        ];

        Assert.That(others.Select(ClipboardRetryPolicy.IsTransient), Has.All.False);
    }
}
