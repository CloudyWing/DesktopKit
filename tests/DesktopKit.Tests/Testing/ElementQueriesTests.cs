using AngleSharp.Dom;
using Bunit;
using CloudyWing.DesktopKit.Testing.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Testing;

[TestFixture]
public sealed class ElementQueriesTests {
    private BunitContext context = null!;

    [SetUp]
    public void SetUp() {
        context = new BunitContext();
    }

    [TearDown]
    public async Task TearDownAsync() {
        await context.DisposeAsync();
    }

    [Test]
    public void FindByLabel_AriaLabel_ReturnsElement() {
        IRenderedComponent<LabelSample> cut = context.Render<LabelSample>();

        IElement element = cut.FindByLabel("關閉視窗");

        Assert.That(element.TagName, Is.EqualTo("BUTTON"));
    }

    [Test]
    public void FindByLabel_LabelFor_ReturnsTargetElement() {
        IRenderedComponent<LabelSample> cut = context.Render<LabelSample>();

        IElement element = cut.FindByLabel("使用者名稱");

        using (Assert.EnterMultipleScope()) {
            Assert.That(element.TagName, Is.EqualTo("INPUT"));
            Assert.That(element.Id, Is.EqualTo("user-name"));
        }
    }

    [Test]
    public void FindByLabel_NotFound_Throws() {
        IRenderedComponent<LabelSample> cut = context.Render<LabelSample>();

        InvalidOperationException? exception = Assert.Throws<InvalidOperationException>(() => cut.FindByLabel("不存在"));

        Assert.That(exception!.Message, Does.Contain("不存在"));
    }

    [Test]
    public void FindButton_AriaLabelOrText_ReturnsFirstMatch() {
        IRenderedComponent<LabelSample> cut = context.Render<LabelSample>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindButton("關閉視窗").TagName, Is.EqualTo("BUTTON"));
            Assert.That(cut.FindButton("確定").TagName, Is.EqualTo("BUTTON"));
            Assert.That(cut.HasButton("不存在"), Is.False);
        }
    }

    public sealed class LabelSample : ComponentBase {
        protected override void BuildRenderTree(RenderTreeBuilder builder) {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "aria-label", "關閉視窗");
            builder.AddContent(2, "x");
            builder.CloseElement();
            builder.OpenElement(3, "button");
            builder.AddContent(4, " 確定 ");
            builder.CloseElement();
            builder.OpenElement(5, "label");
            builder.AddAttribute(6, "for", "user-name");
            builder.AddContent(7, "使用者名稱");
            builder.CloseElement();
            builder.OpenElement(8, "input");
            builder.AddAttribute(9, "id", "user-name");
            builder.CloseElement();
        }
    }
}
