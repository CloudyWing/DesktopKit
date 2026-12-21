using Bunit;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class BusyIndicatorTests : ComponentTestFixture {
    private const string LongName = "匯出資料表結構（共 24 個資料表）";

    private BusyCoordinator coordinator = null!;

    [SetUp]
    public void SetUpCoordinator() {
        coordinator = new BusyCoordinator();
        Context.Services.AddSingleton<IOperationTracker>(coordinator);
        Context.Services.AddSingleton<IBusyCoordinator>(coordinator);
    }

    [Test]
    public async Task Render_OneTrackedOperation_ShowsNameAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("同步設定");

        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        Assert.That(cut.GetVisibleText(), Is.EqualTo("同步設定"));
    }

    [Test]
    public async Task Render_TwoOperations_ShowsCountTextAsync() {
        await using ITrackedOperation first = await coordinator.BeginTrackedOperationAsync("甲");
        await using IOperationLease second = await coordinator.BeginOperationAsync();

        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        Assert.That(cut.GetVisibleText(), Is.EqualTo("2 個作業進行中"));
    }

    [Test]
    public async Task Render_OneUnnamedOperation_ShowsUnnamedTextAsync() {
        await using IOperationLease lease = await coordinator.BeginOperationAsync();

        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        Assert.That(cut.GetVisibleText(), Is.EqualTo("作業進行中"));
    }

    [Test]
    public async Task ActivityChanged_LastOperationEnds_HidesAsync() {
        ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");
        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();
        Assert.That(cut.FindAll(".dk-busy-indicator"), Has.Count.EqualTo(1));

        await cut.InvokeAsync(async () => await operation.DisposeAsync());

        cut.WaitForState(() => cut.FindAll(".dk-busy-indicator").Count == 0);
        Assert.That(cut.FindAll(".dk-busy-indicator"), Is.Empty);
    }

    [Test]
    public async Task ActivityChanged_OperationStartsAfterRender_ShowsAsync() {
        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();
        Assert.That(cut.FindAll(".dk-busy-indicator"), Is.Empty);

        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");

        cut.WaitForState(() => cut.FindAll(".dk-busy-indicator").Count == 1);
        Assert.That(cut.GetVisibleText(), Is.EqualTo("匯出"));
    }

    [Test]
    public async Task Render_Shown_HasStatusRoleAndPoliteLiveRegionAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");

        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        AngleSharp.Dom.IElement root = cut.Find(".dk-busy-indicator");
        using (Assert.EnterMultipleScope()) {
            Assert.That(root.GetAttribute("role"), Is.EqualTo("status"));
            Assert.That(root.GetAttribute("aria-live"), Is.EqualTo("polite"));
        }
    }

    [Test]
    public async Task Render_OneTrackedOperation_TitleAndAriaLabelEqualFullNameAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync(LongName);

        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        AngleSharp.Dom.IElement root = cut.Find(".dk-busy-indicator");
        using (Assert.EnterMultipleScope()) {
            Assert.That(root.GetAttribute("title"), Is.EqualTo(LongName));
            Assert.That(root.GetAttribute("aria-label"), Is.EqualTo(LongName));
        }
    }

    [Test]
    public async Task Render_TwoOperations_TitleAndAriaLabelEqualCountTextAsync() {
        await using ITrackedOperation first = await coordinator.BeginTrackedOperationAsync("甲");
        await using ITrackedOperation second = await coordinator.BeginTrackedOperationAsync("乙");

        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        AngleSharp.Dom.IElement root = cut.Find(".dk-busy-indicator");
        using (Assert.EnterMultipleScope()) {
            Assert.That(root.GetAttribute("title"), Is.EqualTo("2 個作業進行中"));
            Assert.That(root.GetAttribute("aria-label"), Is.EqualTo("2 個作業進行中"));
        }
    }

    [Test]
    public async Task Render_Shown_LabelInsideDkBusyIndicatorLabelSpanAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync(LongName);

        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        AngleSharp.Dom.IElement label = cut.Find(".dk-busy-indicator .dk-busy-indicator-label");
        using (Assert.EnterMultipleScope()) {
            Assert.That(label.TagName, Is.EqualTo("SPAN"));
            Assert.That(label.TextContent, Is.EqualTo(LongName));
        }
    }

    [Test]
    public async Task Render_CustomTexts_UsesThemAsync() {
        await using IOperationLease unnamed = await coordinator.BeginOperationAsync();
        IRenderedComponent<BusyIndicator> single = Context.Render<BusyIndicator>(parameters => parameters
            .Add(p => p.UnnamedText, "處理中")
        );
        string singleText = single.GetVisibleText();
        await using IOperationLease second = await coordinator.BeginOperationAsync();

        IRenderedComponent<BusyIndicator> multiple = Context.Render<BusyIndicator>(parameters => parameters
            .Add(p => p.MultipleTextFormat, "共 {0} 項")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(singleText, Is.EqualTo("處理中"));
            Assert.That(multiple.GetVisibleText(), Is.EqualTo("共 2 項"));
        }
    }

    [Test]
    public void Render_OneRender_ReadsActivityOnceAndKeepsTextsConsistent() {
        OperationActivity busy = new() {
            ActiveOperationCount = 1,
            TrackedOperations = [
                new TrackedOperationSnapshot {
                    Id = Guid.NewGuid(),
                    DisplayName = "甲",
                    IsCancellationRequested = false
                }
            ]
        };
        OperationActivity idle = new() {
            ActiveOperationCount = 0,
            TrackedOperations = []
        };
        IOperationTracker tracker = Substitute.For<IOperationTracker>();
        tracker.GetActivity().Returns(busy, idle);
        Context.Services.RemoveAll<IOperationTracker>();
        Context.Services.AddSingleton(tracker);

        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        AngleSharp.Dom.IElement root = cut.Find(".dk-busy-indicator");
        using (Assert.EnterMultipleScope()) {
            tracker.Received(1).GetActivity();
            Assert.That(root.GetAttribute("title"), Is.EqualTo("甲"));
            Assert.That(root.GetAttribute("aria-label"), Is.EqualTo("甲"));
            Assert.That(cut.Find(".dk-busy-indicator-label").TextContent, Is.EqualTo("甲"));
        }
    }

    [Test]
    public void Render_NoOperations_RendersNothing() {
        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        Assert.That(cut.Markup.Trim(), Is.Empty);
    }

    [Test]
    public async Task Render_ExclusiveLeaseOnly_RendersNothingAsync() {
        await using IAsyncDisposable exclusive = await coordinator.AcquireExclusiveAsync();

        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.IsBusy, Is.True);
            Assert.That(cut.Markup.Trim(), Is.Empty);
        }
    }

    [Test]
    public void Render_TrackerNotRegistered_RendersNothing() {
        Context.Services.RemoveAll<IOperationTracker>();

        IRenderedComponent<BusyIndicator> cut = Context.Render<BusyIndicator>();

        Assert.That(cut.Markup.Trim(), Is.Empty);
    }
}
