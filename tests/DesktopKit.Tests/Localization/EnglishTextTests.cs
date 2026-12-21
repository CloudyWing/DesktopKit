using System.Text.RegularExpressions;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Updates;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Localization;

[TestFixture]
[SetUICulture("en-US")]
public sealed partial class EnglishTextTests {
    [Test]
    public async Task PromptService_ConfirmAsyncWithoutTexts_UsesEnglishButtonsAsync() {
        IPromptPresenter presenter = Substitute.For<IPromptPresenter>();
        presenter.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(true));
        PromptService sut = new();
        sut.Attach(presenter);

        await sut.ConfirmAsync("Title", "Message");

        await presenter.Received(1).ConfirmAsync("Title", "Message", "OK", "Cancel");
    }

    [Test]
    public void DiagnosticInfo_CreateDefault_UsesEnglishLabels() {
        IReadOnlyList<DiagnosticItem> items = DiagnosticInfo.CreateDefault("1.2.3", @"C:\Data\logs");

        Assert.That(
            items.Select(item => item.Label),
            Is.EqualTo(new[] { "Version", "Operating system", ".NET version", "Log folder" })
        );
    }

    [Test]
    public void UpdateMessages_AllMessages_AreEnglishWithoutCjk() {
        string[] messages = [
            UpdateMessages.InvalidSource,
            UpdateMessages.FeedProviderFailed,
            UpdateMessages.CheckFailed,
            UpdateMessages.DownloadFailed,
            UpdateMessages.SourceChanged,
            UpdateMessages.ApplyTimedOut,
            UpdateMessages.HookFailed,
            UpdateMessages.ApplyFailed,
            UpdateMessages.GateBusyReason,
            UpdateMessages.GateClosingReason
        ];

        Assert.That(messages.Where(message => ContainsCjk(message) || string.IsNullOrWhiteSpace(message)), Is.Empty);
    }

    [Test]
    public void BusyCoordinatorUpdateApplyGateOptions_DefaultReasons_AreEnglish() {
        BusyCoordinatorUpdateApplyGateOptions options = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(options.BusyReason, Is.Null);
            Assert.That(options.ClosingReason, Is.Null);
            Assert.That(ContainsCjk(UpdateMessages.GateBusyReason), Is.False);
            Assert.That(ContainsCjk(UpdateMessages.GateClosingReason), Is.False);
        }
    }

    internal static bool ContainsCjk(string text) {
        return CjkRegex().IsMatch(text);
    }

    [GeneratedRegex(@"\p{IsCJKUnifiedIdeographs}|[\u3000-\u303F\uFF00-\uFFEF]")]
    private static partial Regex CjkRegex();
}
