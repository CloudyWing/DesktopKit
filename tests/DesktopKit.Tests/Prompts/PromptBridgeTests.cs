using AngleSharp.Dom;
using Bunit;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MudBlazor;
using MudBlazor.Services;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Prompts;

[TestFixture]
public sealed class PromptBridgeTests : ComponentTestFixture {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    private IRenderedComponent<MudDialogProvider> dialogs = null!;
    private IPromptService prompts = null!;
    private IDialogReference? shownDialog;

    [SetUp]
    public void SetUp() {
        Context.Services.AddDesktopKitPrompts();
        prompts = Context.Services.GetRequiredService<IPromptService>();
    }

    [Test]
    public async Task ConfirmAsync_ClickConfirmButton_ReturnsTrueAndShowsTitleMessageAndButtonTextsAsync() {
        RenderShell();

        Task<bool> pending = prompts.ConfirmAsync("刪除項目", "確定要刪除這個項目嗎？", new ConfirmOptions { ConfirmText = "刪除", CancelText = "保留" });
        dialogs.WaitForState(() => dialogs.HasButton("刪除"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(dialogs.Markup, Does.Contain("刪除項目"));
            Assert.That(dialogs.Markup, Does.Contain("確定要刪除這個項目嗎？"));
            Assert.That(dialogs.HasButton("保留"), Is.True);
        }
        dialogs.FindButton("刪除").Click();
        bool result = await pending.WaitAsync(WaitLimit);

        Assert.That(result, Is.True);
    }

    [Test]
    public async Task ConfirmAsync_ClickCancelButton_ReturnsFalseAsync() {
        RenderShell();

        Task<bool> pending = prompts.ConfirmAsync("刪除項目", "確定要刪除這個項目嗎？", new ConfirmOptions { ConfirmText = "刪除", CancelText = "保留" });
        dialogs.WaitForState(() => dialogs.HasButton("保留"));
        dialogs.FindButton("保留").Click();
        bool result = await pending.WaitAsync(WaitLimit);

        Assert.That(result, Is.False);
    }

    [Test]
    public async Task ConfirmAsync_NullTexts_ShowsDefaultButtonTextsAsync() {
        RenderShell();

        Task<bool> pending = prompts.ConfirmAsync("標題", "訊息");
        dialogs.WaitForState(() => dialogs.HasButton("確定"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(dialogs.HasButton("確定"), Is.True);
            Assert.That(dialogs.HasButton("取消"), Is.True);
        }
        dialogs.FindButton("確定").Click();
        Assert.That(await pending.WaitAsync(WaitLimit), Is.True);
    }

    [Test]
    public async Task ShowMessageAsync_ClickOkButton_ReturnsTrueWithSingleButtonAsync() {
        RenderShell();

        Task<bool> pending = prompts.ShowMessageAsync("提示", "已完成", new MessageOptions { OkText = "知道了" });
        dialogs.WaitForState(() => dialogs.HasButton("知道了"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(dialogs.Markup, Does.Contain("提示"));
            Assert.That(dialogs.Markup, Does.Contain("已完成"));
            Assert.That(dialogs.FindAll("button"), Has.Count.EqualTo(1));
        }
        dialogs.FindButton("知道了").Click();
        bool result = await pending.WaitAsync(WaitLimit);

        Assert.That(result, Is.True);
    }

    [Test]
    public async Task ShowMessageAsync_NoOptions_ShowsDefaultButtonTextAsync() {
        RenderShell();

        Task<bool> pending = prompts.ShowMessageAsync("提示", "已完成");
        dialogs.WaitForState(() => dialogs.HasButton("確定"));
        dialogs.FindButton("確定").Click();

        Assert.That(await pending.WaitAsync(WaitLimit), Is.True);
    }

    [Test]
    public void Notify_Success_ShowsOneSuccessSnackbarWithMessage() {
        RenderShell();
        ISnackbar snackbar = Context.Services.GetRequiredService<ISnackbar>();

        prompts.Notify(StatusKind.Success, "完成");

        Snackbar shown = snackbar.ShownSnackbars.Single();
        using (Assert.EnterMultipleScope()) {
            Assert.That(shown.Severity, Is.EqualTo(Severity.Success));
            Assert.That(shown.Message, Is.EqualTo("完成"));
        }
    }

    [Test]
    public void AddDesktopKitMudBlazor_Registered_ResolvesPromptServiceAndRegistry() {
        ServiceCollection services = new();

        services.AddDesktopKitMudBlazor();
        using ServiceProvider provider = services.BuildServiceProvider();

        using (Assert.EnterMultipleScope()) {
            Assert.That(provider.GetRequiredService<IPromptService>(), Is.Not.Null);
            Assert.That(provider.GetRequiredService<IPromptPresenterRegistry>(), Is.SameAs(provider.GetRequiredService<IPromptService>()));
        }
    }

    [Test]
    public async Task ConfirmAndShowMessageAsync_ComponentTreeDisposedWhileWaiting_ReturnFalseAsync() {
        RenderShell();

        Task<bool> confirm = prompts.ConfirmAsync("標題", "訊息");
        dialogs.WaitForState(() => dialogs.HasButton("確定"));
        await Context.DisposeComponentsAsync();
        bool confirmResult = await confirm.WaitAsync(WaitLimit);

        RenderShell();
        Task<bool> message = prompts.ShowMessageAsync("標題", "訊息");
        dialogs.WaitForState(() => dialogs.HasButton("確定"));
        await Context.DisposeComponentsAsync();
        bool messageResult = await message.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(confirmResult, Is.False);
            Assert.That(messageResult, Is.False);
        }
    }

    [Test]
    public async Task ConfirmAndShowMessageAsync_NoBridgeRendered_ReturnFalseAsync() {
        bool confirmed = await prompts.ConfirmAsync("標題", "訊息").WaitAsync(WaitLimit);
        bool shown = await prompts.ShowMessageAsync("標題", "訊息").WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(confirmed, Is.False);
            Assert.That(shown, Is.False);
            Assert.DoesNotThrow(() => prompts.Notify(StatusKind.Info, "沒有橋接"));
        }
    }

    [Test]
    public async Task ShowMessageAsync_DialogClosedWithoutAnswer_ReturnsFalseAsync() {
        RenderShell();

        Task<bool> pending = prompts.ShowMessageAsync("提示", "已完成");
        dialogs.WaitForState(() => dialogs.HasButton("確定"));
        await CloseShownDialogWithoutAnswerAsync();
        bool result = await pending.WaitAsync(WaitLimit);

        Assert.That(result, Is.False);
    }

    [Test]
    public async Task ConfirmAsync_DialogClosedWithoutAnswer_ReturnsFalseAsync() {
        RenderShell();

        Task<bool> pending = prompts.ConfirmAsync("標題", "訊息");
        dialogs.WaitForState(() => dialogs.HasButton("確定"));
        await CloseShownDialogWithoutAnswerAsync();
        bool result = await pending.WaitAsync(WaitLimit);

        Assert.That(result, Is.False);
    }

    [Test]
    public async Task Notify_SnackbarServiceThrows_LogsExactlyOneWarningAndLeavesNoUnobservedExceptionAsync() {
        // 類別的 SetUp 已經從共用的 Context 取得服務，之後不能再註冊替身，因此使用獨立的 BunitContext。
        await using BunitContext context = new();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices(options => options.PopoverOptions.CheckForPopoverProvider = false);
        context.Services.AddDesktopKitPrompts();
        ListLogger<PromptBridge> logger = new();
        ISnackbar snackbar = Substitute.For<ISnackbar>();
        snackbar.Add(Arg.Any<string>(), Arg.Any<Severity>(), Arg.Any<Action<SnackbarOptions>?>(), Arg.Any<string?>())
            .Returns(_ => throw new InvalidOperationException("snackbar failure"));
        context.Services.AddSingleton(snackbar);
        context.Services.AddSingleton<ILogger<PromptBridge>>(logger);
        IPromptService bridgePrompts = context.Services.GetRequiredService<IPromptService>();
        List<Exception> unobserved = [];
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs e) {
            unobserved.Add(e.Exception);
        }

        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try {
            context.Render<PromptBridge>();

            bridgePrompts.Notify(StatusKind.Error, "失敗");
            bool logged = SpinWait.SpinUntil(() => logger.Entries.Count >= 1, WaitLimit);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            using (Assert.EnterMultipleScope()) {
                Assert.That(logged, Is.True);
                Assert.That(logger.Entries, Has.Count.EqualTo(1));
                Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Warning));
                Assert.That(logger.Entries[0].EventId.Id, Is.EqualTo(3201));
                Assert.That(logger.Entries[0].Exception, Is.InstanceOf<InvalidOperationException>().With.Message.EqualTo("snackbar failure"));
                Assert.That(unobserved, Is.Empty);
            }
        } finally {
            TaskScheduler.UnobservedTaskException -= OnUnobserved;
        }
    }
    private void RenderShell() {
        IDialogService dialogService = Context.Services.GetRequiredService<IDialogService>();
        dialogService.DialogInstanceAddedAsync += reference => {
            shownDialog = reference;
            return Task.CompletedTask;
        };
        Context.Render<MudPopoverProvider>();
        dialogs = Context.Render<MudDialogProvider>();
        Context.Render<MudSnackbarProvider>();
        Context.Render<PromptBridge>();
    }

    // bUnit 無法產生 MudBlazor 以 JS 偵測的 ESC 事件，因此以 DialogResult.Cancel 結束對話框，
    // 結果與使用者取消對話框相同（回傳 null）。ESC 鍵本身需實機驗證。
    private Task CloseShownDialogWithoutAnswerAsync() {
        IDialogService dialogService = Context.Services.GetRequiredService<IDialogService>();
        IDialogReference reference = shownDialog ?? throw new InvalidOperationException("尚未顯示任何對話框。");
        return dialogs.InvokeAsync(() => dialogService.Close(reference, DialogResult.Cancel()));
    }
}
