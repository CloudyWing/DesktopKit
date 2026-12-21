using System.Reflection;
using System.Runtime.InteropServices;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Exceptions;

[TestFixture]
public sealed class RenderFailureExceptionDetectorTests {
    private const int RenderThreadFailure = unchecked((int)0x88980406);
    private const string ZombieSite = "System.Windows.Media.MediaContext.NotifyPartitionIsZombie";

    [Test]
    public void IsRenderFailure_ComExceptionWithRenderThreadFailureHResult_ReturnsTrue() {
        COMException exception = new("render thread failure", RenderThreadFailure);

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, NoSite), Is.True);
    }

    [TestCase(unchecked((int)0x80004005))]
    [TestCase(0)]
    [TestCase(unchecked((int)0x88980405))]
    public void IsRenderFailure_ComExceptionWithOtherHResult_ReturnsFalse(int hResult) {
        COMException exception = new("other", hResult);

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, NoSite), Is.False);
    }

    [Test]
    public void IsRenderFailure_NonComExceptionWithRenderThreadFailureHResult_ReturnsFalse() {
        InvalidOperationException exception = new("x") { HResult = RenderThreadFailure };

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, NoSite), Is.False);
    }

    [Test]
    public void IsRenderFailure_InvalidOperationExceptionThrownByZombieNotification_ReturnsTrue() {
        InvalidOperationException exception = new("zombie");

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, _ => ZombieSite), Is.True);
    }

    [Test]
    public void IsRenderFailure_OutOfMemoryExceptionThrownByZombieNotification_ReturnsTrue() {
        OutOfMemoryException exception = new("zombie");

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, _ => ZombieSite), Is.True);
    }

    [TestCase("System.Windows.Media.MediaContext.SyncFlush")]
    [TestCase("system.windows.media.mediacontext.notifypartitioniszombie")]
    [TestCase("System.Windows.Media.MediaContext.NotifyPartitionIsZombie2")]
    [TestCase("")]
    [TestCase(null)]
    public void IsRenderFailure_OtherThrowSite_ReturnsFalse(string? site) {
        OutOfMemoryException exception = new("other");

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, _ => site), Is.False);
    }

    [Test]
    public void IsRenderFailure_FailureInInnerException_ReturnsTrue() {
        Exception exception = new InvalidOperationException(
            "outer",
            new ArgumentException("middle", new COMException("render", RenderThreadFailure))
        );

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, NoSite), Is.True);
    }

    [Test]
    public void IsRenderFailure_ZombieSiteOnInnerException_ReturnsTrue() {
        InvalidOperationException inner = new("zombie");
        Exception exception = new InvalidOperationException("outer", inner);

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, current => ReferenceEquals(current, inner) ? ZombieSite : null), Is.True);
    }

    [Test]
    public void IsRenderFailure_FailureInsideAggregateException_ReturnsTrue() {
        AggregateException exception = new(
            new InvalidOperationException("a"),
            new TimeoutException("b"),
            new COMException("render", RenderThreadFailure)
        );

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, NoSite), Is.True);
    }

    [Test]
    public void IsRenderFailure_FailureNestedInAggregateInsideInnerException_ReturnsTrue() {
        Exception exception = new InvalidOperationException(
            "outer",
            new AggregateException(new InvalidOperationException("a"), new AggregateException(new COMException("render", RenderThreadFailure)))
        );

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, NoSite), Is.True);
    }

    [Test]
    public void IsRenderFailure_NoMatchingNodeInChain_ReturnsFalse() {
        Exception exception = new InvalidOperationException(
            "outer",
            new AggregateException(new ArgumentException("a"), new COMException("other", unchecked((int)0x80004005)))
        );

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, NoSite), Is.False);
    }

    [Test]
    public void IsRenderFailure_CyclicInnerException_StopsAndReturnsFalse() {
        InvalidOperationException first = new("first");
        InvalidOperationException second = new("second", first);
        FieldInfo? innerField = typeof(Exception).GetField("_innerException", BindingFlags.Instance | BindingFlags.NonPublic);
        if (innerField is null) {
            Assert.Inconclusive("Exception 沒有 _innerException 欄位，無法建立循環。");
        }

        innerField!.SetValue(first, second);

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(second, NoSite), Is.False);
    }

    [Test]
    public void IsRenderFailure_FailureAtSixtyFourthNode_ReturnsTrue() {
        Exception exception = CreateChain(64);

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, NoSite), Is.True);
    }

    [Test]
    public void IsRenderFailure_FailureAtSixtyFifthNode_ReturnsFalse() {
        Exception exception = CreateChain(65);

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, NoSite), Is.False);
    }

    [Test]
    public void IsRenderFailure_GetThrowSiteThrows_TreatsNodeAsHavingNoSite() {
        InvalidOperationException exception = new("x");

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception, _ => throw new InvalidOperationException("site")), Is.False);
    }

    [Test]
    public void IsRenderFailure_DefaultThrowSiteForThrownException_DoesNotThrowAndReturnsFalse() {
        Exception thrown = CatchFromMethod();
        InvalidOperationException neverThrown = new("never thrown");

        using (Assert.EnterMultipleScope()) {
            Assert.That(RenderFailureExceptionDetector.IsRenderFailure(thrown), Is.False);
            Assert.That(RenderFailureExceptionDetector.IsRenderFailure(neverThrown), Is.False);
        }
    }

    [Test]
    public void IsRenderFailure_ComExceptionWithDefaultThrowSite_ReturnsTrue() {
        COMException exception = new("render", RenderThreadFailure);

        Assert.That(RenderFailureExceptionDetector.IsRenderFailure(exception), Is.True);
    }

    [Test]
    public void IsRenderFailure_NullException_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => RenderFailureExceptionDetector.IsRenderFailure(null!));
    }

    private static string? NoSite(Exception exception) {
        return null;
    }

    // 最內層是繪圖失效的 COMException，使它是第 count 個被走訪的節點。
    private static Exception CreateChain(int count) {
        Exception current = new COMException("render", RenderThreadFailure);
        for (int index = 1; index < count; index++) {
            current = new InvalidOperationException($"node {index}", current);
        }

        return current;
    }

    private static Exception CatchFromMethod() {
        try {
            ThrowFromMethod();
            return new InvalidOperationException("unreachable");
        } catch (InvalidOperationException exception) {
            return exception;
        }
    }

    private static void ThrowFromMethod() {
        throw new InvalidOperationException("thrown");
    }
}
