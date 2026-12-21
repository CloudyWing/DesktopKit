using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WebViewGraphicsExceptionPolicyTests {
    private const string DirectHelper = "Microsoft.Web.WebView2.Wpf.Direct3DHelper";
    private const string GraphicsItem = "Microsoft.Web.WebView2.Wpf.GraphicsItemD3DImage";

    private FakeTimeProvider time = null!;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
    }

    [TestCase(DirectHelper)]
    [TestCase(GraphicsItem)]
    public void Evaluate_ComExceptionFromGraphicsTypeAfterRender_ReturnsSwallow(string topType) {
        WebViewGraphicsExceptionPolicy sut = CreateRendered(_ => topType);

        GraphicsExceptionDecision result = sut.Evaluate(new COMException("lost"));

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.Swallow));
    }

    [Test]
    public void Evaluate_ArgumentExceptionFromGraphicsType_ReturnsSwallow() {
        WebViewGraphicsExceptionPolicy sut = CreateRendered(_ => DirectHelper);

        GraphicsExceptionDecision result = sut.Evaluate(new ArgumentException("bad"));

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.Swallow));
    }

    [Test]
    public void Evaluate_MatchedExceptionIsInner_ReturnsSwallow() {
        WebViewGraphicsExceptionPolicy sut = CreateRendered(_ => DirectHelper);

        GraphicsExceptionDecision result = sut.Evaluate(new InvalidOperationException("outer", new COMException("inner")));

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.Swallow));
    }

    [Test]
    public void Evaluate_MatchedExceptionInsideAggregate_ReturnsSwallow() {
        WebViewGraphicsExceptionPolicy sut = CreateRendered(_ => DirectHelper);
        AggregateException aggregate = new(new InvalidOperationException("a"), new COMException("b"));

        GraphicsExceptionDecision result = sut.Evaluate(aggregate);

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.Swallow));
    }

    [Test]
    public void Evaluate_NoArgumentOrComExceptionInChain_ReturnsNotMatched() {
        WebViewGraphicsExceptionPolicy sut = CreateRendered(_ => DirectHelper);

        GraphicsExceptionDecision result = sut.Evaluate(new InvalidOperationException("x", new IOException("y")));

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.NotMatched));
    }

    [TestCase(typeof(FileNotFoundException))]
    [TestCase(typeof(FileLoadException))]
    [TestCase(typeof(TypeLoadException))]
    [TestCase(typeof(BadImageFormatException))]
    public void Evaluate_ChainContainsLoadException_ReturnsExcluded(Type loadExceptionType) {
        WebViewGraphicsExceptionPolicy sut = CreateRendered(_ => DirectHelper);
        Exception inner = (Exception)Activator.CreateInstance(loadExceptionType)!;

        GraphicsExceptionDecision result = sut.Evaluate(new COMException("c", inner));

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.Excluded));
    }

    [TestCase("SomeOther.Type")]
    [TestCase(null)]
    public void Evaluate_TopFrameIsNotGraphicsType_ReturnsStackMismatch(string? topType) {
        WebViewGraphicsExceptionPolicy sut = CreateRendered(_ => topType);

        GraphicsExceptionDecision result = sut.Evaluate(new COMException("lost"));

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.StackMismatch));
    }

    [Test]
    public void Evaluate_NotYetRendered_ReturnsNotYetRendered() {
        WebViewGraphicsExceptionPolicy sut = new(time, _ => DirectHelper);

        GraphicsExceptionDecision result = sut.Evaluate(new COMException("lost"));

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.NotYetRendered));
    }

    [Test]
    public void Evaluate_FourthWithinSixtySeconds_ReturnsOverLimitAndAfterWindowSwallowsAgain() {
        WebViewGraphicsExceptionPolicy sut = CreateRendered(_ => DirectHelper);
        COMException exception = new("lost");

        GraphicsExceptionDecision[] first = [sut.Evaluate(exception), sut.Evaluate(exception), sut.Evaluate(exception)];
        GraphicsExceptionDecision fourth = sut.Evaluate(exception);
        time.Advance(TimeSpan.FromSeconds(60));
        GraphicsExceptionDecision afterWindow = sut.Evaluate(exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Has.All.EqualTo(GraphicsExceptionDecision.Swallow));
            Assert.That(fourth, Is.EqualTo(GraphicsExceptionDecision.OverLimit));
            Assert.That(afterWindow, Is.EqualTo(GraphicsExceptionDecision.Swallow));
        }
    }

    [Test]
    public void Evaluate_NonSwallowDecisions_DoNotConsumeSwallowCount() {
        WebViewGraphicsExceptionPolicy sut = CreateRendered(_ => "SomeOther.Type");
        for (int index = 0; index < 10; index++) {
            sut.Evaluate(new COMException("lost"));
        }

        WebViewGraphicsExceptionPolicy graphics = CreateRendered(_ => DirectHelper);

        Assert.That(graphics.Evaluate(new COMException("lost")), Is.EqualTo(GraphicsExceptionDecision.Swallow));
    }

    [Test]
    public void Evaluate_RealStackFromGraphicsHelper_ReturnsSwallow() {
        WebViewGraphicsExceptionPolicy sut = new(time);
        sut.MarkRendered();
        Exception exception = CaptureException(Microsoft.Web.WebView2.Wpf.Direct3DHelper.Fail);

        GraphicsExceptionDecision result = sut.Evaluate(exception);

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.Swallow));
    }

    [Test]
    public void Evaluate_RealStackThroughMarshalFromGraphicsHelper_SkipsMarshalFrames() {
        WebViewGraphicsExceptionPolicy sut = new(time);
        sut.MarkRendered();
        Exception exception = CaptureException(Microsoft.Web.WebView2.Wpf.Direct3DHelper.FailThroughMarshal);

        GraphicsExceptionDecision result = sut.Evaluate(exception);

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.Swallow));
    }

    [Test]
    public void Evaluate_RealStackFromOtherType_ReturnsStackMismatch() {
        WebViewGraphicsExceptionPolicy sut = new(time);
        sut.MarkRendered();
        Exception exception = CaptureException(ThrowFromOtherType);

        GraphicsExceptionDecision result = sut.Evaluate(exception);

        Assert.That(result, Is.EqualTo(GraphicsExceptionDecision.StackMismatch));
    }

    [Test]
    public void Evaluate_NullException_ThrowsArgumentNullException() {
        WebViewGraphicsExceptionPolicy sut = new(time);

        Assert.Throws<ArgumentNullException>(() => sut.Evaluate(null!));
    }

    [Test]
    public void GetFirstNonMarshalTypeName_NestedTypeThrows_ReturnsOutermostTypeName() {
        Exception exception = CaptureException(Microsoft.Web.WebView2.Wpf.Direct3DHelper.Nested.Fail);

        string? name = ExceptionStackReader.GetFirstNonMarshalTypeName(exception);

        Assert.That(name, Is.EqualTo(DirectHelper));
    }

    private static Exception CaptureException(Action action) {
        try {
            action();
        } catch (Exception exception) {
            return exception;
        }

        throw new InvalidOperationException("預期擲出例外。");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowFromOtherType() {
        throw new COMException("other");
    }

    private WebViewGraphicsExceptionPolicy CreateRendered(Func<Exception, string?> stackReader) {
        WebViewGraphicsExceptionPolicy policy = new(time, stackReader);
        policy.MarkRendered();
        return policy;
    }
}
