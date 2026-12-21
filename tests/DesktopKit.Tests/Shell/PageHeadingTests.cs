using Bunit;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.AspNetCore.Components;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Shell;

[TestFixture]
public sealed class PageHeadingTests : ComponentTestFixture {
    [Test]
    public void Render_TitleAndDescription_UsesHeaderPageHeading() {
        IRenderedComponent<PageHeading> cut = Context.Render<PageHeading>(parameters => parameters
            .Add(p => p.Title, "設定")
            .Add(p => p.Description, "調整外觀與啟動行為。")
        );

        AngleSharp.Dom.IElement header = cut.Find("header.page-heading");
        using (Assert.EnterMultipleScope()) {
            Assert.That(header.QuerySelector("h4")?.TextContent, Is.EqualTo("設定"));
            Assert.That(header.TextContent, Does.Contain("調整外觀與啟動行為。"));
        }
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Render_NoDescription_OmitsDescription(string? description) {
        IRenderedComponent<PageHeading> cut = Context.Render<PageHeading>(parameters => parameters
            .Add(p => p.Title, "設定")
            .Add(p => p.Description, description)
        );

        Assert.That(cut.Find("header.page-heading").Children, Has.Length.EqualTo(1));
    }

    [Test]
    public void Render_ChildContent_RendersInTitleRow() {
        IRenderedComponent<PageHeading> cut = Context.Render<PageHeading>(parameters => parameters
            .Add(p => p.Title, "設定")
            .Add(p => p.ChildContent, (RenderFragment)(builder => builder.AddMarkupContent(0, "<button class=\"page-action\">重新整理</button>")))
        );

        Assert.That(cut.Find("header.page-heading .page-action").TextContent, Is.EqualTo("重新整理"));
    }
}
