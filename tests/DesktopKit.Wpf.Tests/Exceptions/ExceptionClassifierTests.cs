using System.IO;
using System.Runtime.InteropServices;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Exceptions;

[TestFixture]
public sealed class ExceptionClassifierTests {
    private ListLogger<ExceptionClassifierTests> logger = null!;
    private GlobalExceptionOptions options = null!;
    private Func<Exception, bool>? tryHandleGraphics;
    private List<(string Title, string Message)> prompts = null!;
    private List<int> exitCodes = null!;
    private Action<string, string> showError = null!;

    [SetUp]
    public void SetUp() {
        logger = new ListLogger<ExceptionClassifierTests>();
        options = new GlobalExceptionOptions();
        tryHandleGraphics = null;
        prompts = [];
        exitCodes = [];
        showError = (title, message) => prompts.Add((title, message));
    }

    [Test]
    public void HandleDispatcherException_HostSwallowsGraphicsException_HandledWithoutPromptOrExit() {
        List<Exception> rebuildRequests = [];
        tryHandleGraphics = exception => {
            rebuildRequests.Add(exception);
            return true;
        };
        InvalidOperationException exception = new("graphics");
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(rebuildRequests, Is.EqualTo(new[] { exception }));
            Assert.That(prompts, Is.Empty);
            Assert.That(exitCodes, Is.Empty);
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error), Is.Empty);
        }
    }

    [Test]
    public void HandleDispatcherException_DefaultAction_HandledPromptsWithoutDetailsExitsOnceAndLogsError() {
        InvalidOperationException exception = new("機密細節");
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(prompts, Has.Count.EqualTo(1));
            Assert.That(prompts[0].Message, Is.EqualTo("程式發生未預期的錯誤，即將關閉。"));
            Assert.That(prompts[0].Title, Is.EqualTo("發生未預期的錯誤"));
            Assert.That(prompts[0].Message, Does.Not.Contain("機密細節"));
            Assert.That(prompts[0].Message, Does.Not.Contain(nameof(InvalidOperationException)));
            Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
            Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error)[0].Exception, Is.SameAs(exception));
        }
    }

    [Test]
    public void HandleDispatcherException_CustomTextsAndExitCode_UsesCustomValues() {
        options.ErrorTitle = "標題";
        options.ErrorMessage = "內文";
        options.ExitCode = 7;
        ExceptionClassifier sut = CreateSut();

        sut.HandleDispatcherException(new InvalidOperationException());

        using (Assert.EnterMultipleScope()) {
            Assert.That(prompts, Is.EqualTo(new[] { ("標題", "內文") }));
            Assert.That(exitCodes, Is.EqualTo(new[] { 7 }));
        }
    }

    [Test]
    public void HandleDispatcherException_DefaultTextsAfterCultureSwitch_UsesNewLanguage() {
        ExceptionClassifier sut = CreateSut();
        DesktopKitLocalization.UICulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");

        sut.HandleDispatcherException(new InvalidOperationException());

        Assert.That(prompts, Is.EqualTo(new[] { (WpfTexts.GlobalErrorTitle, WpfTexts.GlobalErrorMessage) }));
        Assert.That(WpfTexts.GlobalErrorTitle, Is.Not.EqualTo("發生未預期的錯誤"));
    }

    [Test]
    public void HandleDispatcherException_HandlerReturnsIgnore_HandledWithoutPromptOrExit() {
        options.UiExceptionHandler = _ => UiExceptionAction.Ignore;
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(new InvalidOperationException("x"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(prompts, Is.Empty);
            Assert.That(exitCodes, Is.Empty);
            Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void HandleDispatcherException_HandlerReturnsLeaveUnhandled_NotHandledButLogged() {
        options.UiExceptionHandler = _ => UiExceptionAction.LeaveUnhandled;
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(new InvalidOperationException("x"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.False);
            Assert.That(prompts, Is.Empty);
            Assert.That(exitCodes, Is.Empty);
            Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void HandleDispatcherException_HandlerReceivesTheException() {
        Exception? received = null;
        options.UiExceptionHandler = exception => {
            received = exception;
            return UiExceptionAction.Ignore;
        };
        InvalidOperationException exception = new("x");
        ExceptionClassifier sut = CreateSut();

        sut.HandleDispatcherException(exception);

        Assert.That(received, Is.SameAs(exception));
    }

    [Test]
    public void HandleDispatcherException_HandlerNotCalledForGraphicsException() {
        int handlerCalls = 0;
        options.UiExceptionHandler = _ => {
            handlerCalls++;
            return UiExceptionAction.Ignore;
        };
        tryHandleGraphics = _ => true;
        ExceptionClassifier sut = CreateSut();

        sut.HandleDispatcherException(new COMException("lost"));

        Assert.That(handlerCalls, Is.EqualTo(0));
    }

    [Test]
    public void HandleDispatcherException_HandlerThrows_FallsBackToDefaultAndLogsTheThrow() {
        InvalidOperationException failure = new("handler");
        options.UiExceptionHandler = _ => throw failure;
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(new InvalidOperationException("ui"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(prompts, Has.Count.EqualTo(1));
            Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4502 && ReferenceEquals(entry.Exception, failure)), Is.EqualTo(1));
        }
    }

    [Test]
    public void HandleDispatcherException_HandlerReturnsUndefinedValue_UsesDefaultAction() {
        options.UiExceptionHandler = _ => (UiExceptionAction)99;
        ExceptionClassifier sut = CreateSut();

        sut.HandleDispatcherException(new InvalidOperationException("ui"));

        Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public void HandleDispatcherException_ExitAlreadyStarted_LaterExceptionIsOnlyLogged() {
        ExceptionClassifier sut = CreateSut();

        sut.HandleDispatcherException(new InvalidOperationException("first"));
        bool secondHandled = sut.HandleDispatcherException(new InvalidOperationException("second"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(secondHandled, Is.True);
            Assert.That(prompts, Has.Count.EqualTo(1));
            Assert.That(exitCodes, Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(2));
        }
    }

    [Test]
    public void HandleDispatcherException_ExitStartedAndHandlerWouldLeaveUnhandled_SecondExceptionIsOnlyLoggedAndHandled() {
        List<Exception> handlerInputs = [];
        options.UiExceptionHandler = exception => {
            handlerInputs.Add(exception);
            return exception is ArgumentException ? UiExceptionAction.LeaveUnhandled : UiExceptionAction.ShowErrorAndExit;
        };
        ExceptionClassifier sut = CreateSut();
        InvalidOperationException first = new("first");
        ArgumentException second = new("second");

        sut.HandleDispatcherException(first);
        bool secondHandled = sut.HandleDispatcherException(second);

        using (Assert.EnterMultipleScope()) {
            Assert.That(secondHandled, Is.True);
            Assert.That(handlerInputs, Is.EqualTo(new Exception[] { first }));
            Assert.That(prompts, Has.Count.EqualTo(1));
            Assert.That(exitCodes, Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error).Select(entry => entry.Exception), Is.EqualTo(new Exception[] { first, second }));
        }
    }

    [Test]
    public void HandleDispatcherException_SecondExceptionRaisedWhilePromptIsOpen_IsOnlyLoggedAndHandled() {
        options.UiExceptionHandler = exception => exception is ArgumentException
            ? UiExceptionAction.LeaveUnhandled
            : UiExceptionAction.ShowErrorAndExit;
        ExceptionClassifier? sut = null;
        bool? nestedHandled = null;
        showError = (title, message) => {
            prompts.Add((title, message));
            nestedHandled = sut!.HandleDispatcherException(new ArgumentException("nested"));
        };
        sut = CreateSut();

        sut.HandleDispatcherException(new InvalidOperationException("first"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(nestedHandled, Is.True);
            Assert.That(prompts, Has.Count.EqualTo(1));
            Assert.That(exitCodes, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void HandleDispatcherException_ExitStartedAndGraphicsJudgeWouldSwallow_JudgeIsNotCalled() {
        int judgeCalls = 0;
        tryHandleGraphics = exception => {
            judgeCalls++;
            return exception is COMException;
        };
        ExceptionClassifier sut = CreateSut();
        sut.HandleDispatcherException(new InvalidOperationException("first"));
        int callsAfterFirst = judgeCalls;

        sut.HandleDispatcherException(new COMException("second"));

        Assert.That(judgeCalls, Is.EqualTo(callsAfterFirst));
    }

    [Test]
    public void HandleDispatcherException_PromptThrows_StillExits() {
        showError = (_, _) => throw new InvalidOperationException("prompt");
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(new InvalidOperationException("ui"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void HandleDispatcherException_GraphicsExceptionWithLoadExceptionInChain_IsNotSwallowedAndFollowsNormalHandling() {
        WebViewGraphicsExceptionPolicy policy = new(new FakeTimeProvider(), _ => "Microsoft.Web.WebView2.Wpf.Direct3DHelper");
        policy.MarkRendered();
        tryHandleGraphics = exception => policy.Evaluate(exception) == GraphicsExceptionDecision.Swallow;
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(new COMException("lost", new FileNotFoundException()));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(prompts, Has.Count.EqualTo(1));
            Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
        }
    }

    [Test]
    public void HandleDispatcherException_NoHost_DoesNotJudgeGraphicsException() {
        ExceptionClassifier sut = CreateSut();

        sut.HandleDispatcherException(new COMException("lost"));

        Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public void HandleDispatcherException_GraphicsJudgeThrows_FallsBackToNormalHandling() {
        tryHandleGraphics = _ => throw new InvalidOperationException("judge");
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(new InvalidOperationException("ui"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
        }
    }

    [Test]
    public void HandleDispatcherException_LoggerThrows_DoesNotThrowAndStillExits() {
        ExceptionClassifier sut = new(new ThrowingLogger(), options, null, showError, exitCodes.Add);

        bool handled = false;
        Assert.DoesNotThrow(() => handled = sut.HandleDispatcherException(new InvalidOperationException("ui")));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
        }
    }

    [Test]
    public void HandleUnobservedTaskException_Aggregate_SetsObservedAndLogsEachInnerAsWarning() {
        int observed = 0;
        InvalidOperationException first = new("a");
        ArgumentException second = new("b");
        AggregateException aggregate = new(first, second);
        ExceptionClassifier sut = CreateSut();

        sut.HandleUnobservedTaskException(aggregate, () => observed++);

        using (Assert.EnterMultipleScope()) {
            Assert.That(observed, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.Exception), Is.EqualTo(new Exception[] { first, second }));
            Assert.That(prompts, Is.Empty);
            Assert.That(exitCodes, Is.Empty);
        }
    }

    [Test]
    public void HandleUnobservedTaskException_NestedAggregate_FlattensInnerExceptions() {
        InvalidOperationException inner = new("a");
        AggregateException nested = new(new AggregateException(inner));
        ExceptionClassifier sut = CreateSut();

        sut.HandleUnobservedTaskException(nested, () => { });

        Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.Exception), Is.EqualTo(new Exception[] { inner }));
    }

    [Test]
    public void HandleUnobservedTaskException_AggregateWithoutInner_LogsTheAggregate() {
        AggregateException empty = new();
        ExceptionClassifier sut = CreateSut();

        sut.HandleUnobservedTaskException(empty, () => { });

        Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.Exception), Is.EqualTo(new Exception[] { empty }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void HandleDomainException_Exception_LogsCriticalWithException(bool isTerminating) {
        InvalidOperationException exception = new("domain");
        ExceptionClassifier sut = CreateSut();

        sut.HandleDomainException(exception, isTerminating);

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Of(LogLevel.Critical), Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Critical)[0].Exception, Is.SameAs(exception));
            Assert.That(logger.Of(LogLevel.Critical)[0].Message, Does.Contain(isTerminating.ToString()));
            Assert.That(exitCodes, Is.Empty);
            Assert.That(prompts, Is.Empty);
        }
    }

    [Test]
    public void HandleDomainException_NonExceptionObject_LogsCriticalWithoutException() {
        ExceptionClassifier sut = CreateSut();

        sut.HandleDomainException("字串物件", true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Of(LogLevel.Critical), Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Critical)[0].Message, Does.Contain("字串物件"));
        }
    }

    [Test]
    public void HandleDomainException_NullObject_DoesNotThrow() {
        ExceptionClassifier sut = CreateSut();

        Assert.DoesNotThrow(() => sut.HandleDomainException(null, false));
    }

    [Test]
    public void HandleDispatcherException_NullException_ThrowsArgumentNullException() {
        ExceptionClassifier sut = CreateSut();

        Assert.Throws<ArgumentNullException>(() => sut.HandleDispatcherException(null!));
    }

    [Test]
    public void HandleDispatcherException_RenderFailureWithHandler_CallsHandlerOnceAndSkipsEverythingElse() {
        List<Exception> received = [];
        int graphicsCalls = 0;
        int uiHandlerCalls = 0;
        options.RenderFailureHandler = received.Add;
        options.UiExceptionHandler = _ => {
            uiHandlerCalls++;
            return UiExceptionAction.ShowErrorAndExit;
        };
        tryHandleGraphics = _ => {
            graphicsCalls++;
            return true;
        };
        COMException exception = new("render thread failure", unchecked((int)0x88980406));
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(received, Is.EqualTo(new Exception[] { exception }));
            Assert.That(graphicsCalls, Is.Zero);
            Assert.That(uiHandlerCalls, Is.Zero);
            Assert.That(prompts, Is.Empty);
            Assert.That(exitCodes, Is.Empty);
            Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4509 }));
            Assert.That(logger.Of(LogLevel.Warning)[0].Exception, Is.SameAs(exception));
            Assert.That(logger.Of(LogLevel.Error), Is.Empty);
        }
    }

    [Test]
    public void HandleDispatcherException_RenderFailureNestedInInnerException_CallsHandler() {
        List<Exception> received = [];
        options.RenderFailureHandler = received.Add;
        InvalidOperationException exception = new("wrapper", new COMException("render", unchecked((int)0x88980406)));
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(received, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void HandleDispatcherException_RenderFailureWithoutHandler_UsesDefaultPath() {
        int graphicsCalls = 0;
        tryHandleGraphics = _ => {
            graphicsCalls++;
            return false;
        };
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(new COMException("render", unchecked((int)0x88980406)));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(graphicsCalls, Is.EqualTo(1));
            Assert.That(prompts, Has.Count.EqualTo(1));
            Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Does.Not.Contain(4509));
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void HandleDispatcherException_NotRenderFailure_ResultsDoNotDependOnHandler(bool hasHandler) {
        int handlerCalls = 0;
        if (hasHandler) {
            options.RenderFailureHandler = _ => handlerCalls++;
        }

        List<Exception> graphicsInputs = [];
        tryHandleGraphics = exception => {
            graphicsInputs.Add(exception);
            return false;
        };
        Exception[] exceptions = [
            new InvalidOperationException("x"),
            new COMException("other", unchecked((int)0x80004005)),
            new OutOfMemoryException("other site"),
            new AggregateException(new ArgumentException("a"))
        ];
        ExceptionClassifier sut = CreateSut();

        List<bool> results = [];
        foreach (Exception exception in exceptions) {
            results.Add(sut.HandleDispatcherException(exception));
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(handlerCalls, Is.Zero);
            Assert.That(results, Has.All.True);
            Assert.That(graphicsInputs, Is.EqualTo(new[] { exceptions[0] }));
            Assert.That(prompts, Has.Count.EqualTo(1));
            Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Does.Not.Contain(4509));
        }
    }

    [Test]
    public void HandleDispatcherException_ExitStarted_DoesNotCallRenderFailureHandler() {
        int handlerCalls = 0;
        options.RenderFailureHandler = _ => handlerCalls++;
        ExceptionClassifier sut = CreateSut();
        sut.HandleDispatcherException(new InvalidOperationException("first"));

        bool handled = sut.HandleDispatcherException(new COMException("render", unchecked((int)0x88980406)));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(handlerCalls, Is.Zero);
            Assert.That(prompts, Has.Count.EqualTo(1));
            Assert.That(exitCodes, Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(2));
        }
    }

    [Test]
    public void HandleDispatcherException_RenderFailureHandlerThrows_LogsAndFallsBackToDefaultPath() {
        options.RenderFailureHandler = _ => throw new InvalidOperationException("handler failed");
        ExceptionClassifier sut = CreateSut();
        COMException exception = new("render", unchecked((int)0x88980406));

        bool handled = sut.HandleDispatcherException(exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4509, 4510 }));
            Assert.That(prompts, Has.Count.EqualTo(1));
            Assert.That(exitCodes, Is.EqualTo(new[] { 1 }));
        }
    }

    [Test]
    public void HandleDispatcherException_RenderFailureHandlerThrowsAndGraphicsJudgeSwallows_HandledByGraphicsJudge() {
        options.RenderFailureHandler = _ => throw new InvalidOperationException("handler failed");
        tryHandleGraphics = _ => true;
        ExceptionClassifier sut = CreateSut();

        bool handled = sut.HandleDispatcherException(new COMException("render", unchecked((int)0x88980406)));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handled, Is.True);
            Assert.That(prompts, Is.Empty);
            Assert.That(exitCodes, Is.Empty);
        }
    }

    private ExceptionClassifier CreateSut() {
        return new ExceptionClassifier(logger, options, tryHandleGraphics, showError, exitCodes.Add);
    }

    private sealed class ThrowingLogger : ILogger {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) {
            throw new InvalidOperationException("logger");
        }
    }
}
