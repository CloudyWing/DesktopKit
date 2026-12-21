using System.Globalization;
using CloudyWing.DesktopKit.Core;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests;

[TestFixture]
internal sealed class UICultureThreadSyncTests {
    [Test]
    public void CultureChanged_PostsWithoutFlowingExecutionContextAndSetsUICultureOnTarget() {
        IUICultureService service = Substitute.For<IUICultureService>();
        service.EffectiveCulture.Returns(CultureInfo.GetCultureInfo("en-US"));
        Action? posted = null;
        bool flowSuppressed = false;
        using UICultureThreadSync sync = new(service, action => {
            flowSuppressed = ExecutionContext.IsFlowSuppressed();
            posted = action;
        });

        service.CultureChanged += Raise.Event();
        string? seen = null;
        string? cultureBefore = null;
        string? cultureAfter = null;
        Thread target = new(() => {
            cultureBefore = CultureInfo.CurrentCulture.Name;
            posted!();
            seen = CultureInfo.CurrentUICulture.Name;
            cultureAfter = CultureInfo.CurrentCulture.Name;
        });
        target.Start();
        target.Join();

        using (Assert.EnterMultipleScope()) {
            Assert.That(flowSuppressed, Is.True);
            Assert.That(seen, Is.EqualTo("en-US"));
            Assert.That(cultureAfter, Is.EqualTo(cultureBefore));
        }
    }

    [Test]
    public void Dispose_StopsListening() {
        IUICultureService service = Substitute.For<IUICultureService>();
        service.EffectiveCulture.Returns(CultureInfo.GetCultureInfo("en-US"));
        int posts = 0;
        UICultureThreadSync sync = new(service, _ => posts++);

        sync.Dispose();
        service.CultureChanged += Raise.Event();

        Assert.That(posts, Is.Zero);
    }
}
