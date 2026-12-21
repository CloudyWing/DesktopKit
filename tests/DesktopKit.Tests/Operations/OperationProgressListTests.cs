using Bunit;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class OperationProgressListTests : ComponentTestFixture {
    private BusyCoordinator coordinator = null!;

    [SetUp]
    public void SetUpCoordinator() {
        coordinator = new BusyCoordinator();
        Context.Services.AddSingleton<IOperationTracker>(coordinator);
    }

    [Test]
    public async Task Render_DeterminateOperation_ShowsNamePercentAndBarAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出資料表結構");
        operation.ReportProgress(40, "第 10 個資料表");

        IRenderedComponent<OperationProgressList> cut = Context.Render<OperationProgressList>();

        AngleSharp.Dom.IElement bar = cut.Find("[role=progressbar]");
        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("匯出資料表結構"));
            Assert.That(cut.GetVisibleText(), Does.Contain("40%"));
            Assert.That(cut.GetVisibleText(), Does.Contain("第 10 個資料表"));
            Assert.That(bar.GetAttribute("aria-valuenow"), Is.EqualTo("40"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("處理中…"));
        }
    }

    [Test]
    public async Task Render_IndeterminateOperation_ShowsIndeterminateTextAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("同步遠端設定");

        IRenderedComponent<OperationProgressList> cut = Context.Render<OperationProgressList>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("同步遠端設定"));
            Assert.That(cut.GetVisibleText(), Does.Contain("處理中…"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("%"));
        }
    }

    [Test]
    public async Task ClickCancel_CallsTryCancelAndLeaseTokenCancelledAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");
        await using ITrackedOperation other = await coordinator.BeginTrackedOperationAsync("其他");
        IRenderedComponent<OperationProgressList> cut = Context.Render<OperationProgressList>();

        cut.FindAll("button").First(button => button.TextContent.Trim() == "取消").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(operation.CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(other.CancellationToken.IsCancellationRequested, Is.False);
        }
    }

    [Test]
    public async Task ClickCancel_AfterRequested_ButtonDisabledWithCancellingTextAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");
        IRenderedComponent<OperationProgressList> cut = Context.Render<OperationProgressList>();

        cut.FindButton("取消").Click();

        cut.WaitForState(() => cut.HasButton("正在取消…"));
        Assert.That(cut.FindButton("正在取消…").IsDisabled(), Is.True);
    }

    [Test]
    public async Task Render_CancelButton_IsErrorTextVariantAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");

        IRenderedComponent<OperationProgressList> cut = Context.Render<OperationProgressList>();

        AngleSharp.Dom.IElement button = cut.FindButton("取消");
        using (Assert.EnterMultipleScope()) {
            Assert.That(button.ClassList, Does.Contain("mud-button-text-error"));
            Assert.That(button.ClassList, Does.Contain("mud-button-text"));
        }
    }

    [Test]
    public async Task ActivityChanged_ProgressReported_UpdatesPercentAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");
        IRenderedComponent<OperationProgressList> cut = Context.Render<OperationProgressList>();

        await cut.InvokeAsync(() => operation.ReportProgress(75));

        cut.WaitForState(() => cut.GetVisibleText().Contains("75%"));
        Assert.That(cut.GetVisibleText(), Does.Contain("75%"));
    }

    [Test]
    public void Render_Empty_ShowsEmptyText() {
        IRenderedComponent<OperationProgressList> cut = Context.Render<OperationProgressList>();

        Assert.That(cut.GetVisibleText(), Is.EqualTo("目前沒有執行中的作業"));
    }

    [Test]
    public void Render_EmptyContent_ReplacesEmptyText() {
        IRenderedComponent<OperationProgressList> cut = Context.Render<OperationProgressList>(parameters => parameters
            .Add(p => p.EmptyContent, (RenderFragment)(builder => builder.AddContent(0, "自訂空狀態")))
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Is.EqualTo("自訂空狀態"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("目前沒有執行中的作業"));
        }
    }
}
