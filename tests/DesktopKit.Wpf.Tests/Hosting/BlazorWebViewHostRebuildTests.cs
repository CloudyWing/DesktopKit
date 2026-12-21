using System.Reflection;
using System.Windows.Controls;
using CloudyWing.DesktopKit.Wpf.Tests.Support;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class BlazorWebViewHostRebuildTests {
    [Test]
    public void RequestRebuild_TwoArgumentOverload_HasSkipDelayBooleanParameter() {
        MethodInfo? twoArguments = typeof(BlazorWebViewHost).GetMethod(
            nameof(BlazorWebViewHost.RequestRebuild),
            [typeof(string), typeof(bool)]
        );
        MethodInfo? oneArgument = typeof(BlazorWebViewHost).GetMethod(
            nameof(BlazorWebViewHost.RequestRebuild),
            [typeof(string)]
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(twoArguments, Is.Not.Null);
            Assert.That(twoArguments!.GetParameters().Select(p => p.Name), Is.EqualTo(new[] { "reason", "skipDelay" }));
            Assert.That(oneArgument, Is.Not.Null);
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    public void RequestRebuild_BlankReason_ThrowsArgumentException(string reason) {
        using BlazorWebViewHost sut = CreateSut();

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentException>(() => sut.RequestRebuild(reason));
            Assert.Throws<ArgumentException>(() => sut.RequestRebuild(reason, true));
        }
    }

    [Test]
    public void RequestRebuild_AfterDispose_DoesNotThrow() {
        BlazorWebViewHost sut = CreateSut();
        sut.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.DoesNotThrow(() => sut.RequestRebuild("a"));
            Assert.DoesNotThrow(() => sut.RequestRebuild("a", true));
        }
    }

    internal static BlazorWebViewHost CreateSut() {
        WebViewHostOptions options = new() { RootComponentType = typeof(FakeRootComponent) };
        return new BlazorWebViewHost(new Grid(), Substitute.For<IServiceProvider>(), options);
    }
}
