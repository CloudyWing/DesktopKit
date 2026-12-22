using System.Reflection;
using System.Runtime.InteropServices;
using Bunit;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.About;

[TestFixture]
public sealed class AboutSectionTests : ComponentTestFixture {
    private IClipboardService clipboard = null!;
    private IExternalLauncher launcher = null!;
    private ISnackbar snackbar = null!;
    private string logDirectory = null!;
    private string dataDirectory = null!;
    private string? copiedText;
    private bool registerClipboard;
    private bool registerLauncher;

    [SetUp]
    public void SetUpServices() {
        logDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        dataDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        copiedText = null;
        registerClipboard = true;
        registerLauncher = true;

        clipboard = Substitute.For<IClipboardService>();
        clipboard.TrySetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => {
                copiedText = callInfo.ArgAt<string>(0);
                return Task.FromResult(true);
            });

        launcher = Substitute.For<IExternalLauncher>();
        launcher.OpenFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ExternalLaunchStatus.Started));

        snackbar = Substitute.For<ISnackbar>();
        Context.Services.AddSingleton(snackbar);
    }

    [TearDown]
    public void DeleteLogDirectory() {
        if (Directory.Exists(logDirectory)) {
            Directory.Delete(logDirectory, true);
        }

        if (File.Exists(logDirectory)) {
            File.Delete(logDirectory);
        }
    }

    [Test]
    public void Render_Version_ShowsAppNameVersionChipAndRow() {
        IRenderedComponent<AboutSection> cut = RenderSection();

        IReadOnlyList<(string Label, string Value)> rows = GetRows(cut, 0);
        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("工作台工具"));
            Assert.That(cut.Find(".mud-chip").TextContent.Trim(), Is.EqualTo("v2.4.0"));
            Assert.That(rows, Is.EqualTo(new[] { ("目前版本", "2.4.0") }));
        }
    }

    [Test]
    public void Render_NoBuildItems_ShowsVersionRowOnly() {
        IRenderedComponent<AboutSection> cut = RenderSection();

        Assert.That(GetRows(cut, 0), Has.Count.EqualTo(1));
    }

    [Test]
    public void Render_BuildItems_ShowsEachRow() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.BuildItems, [new DiagnosticItem {
                Label = "建置日期",
                Value = "2026-05-01"
            }, new DiagnosticItem {
                Label = "建置 Commit",
                Value = "a1b2c3d"
            }])
        );

        Assert.That(GetRows(cut, 0), Is.EqualTo(new[] {
            ("目前版本", "2.4.0"),
            ("建置日期", "2026-05-01"),
            ("建置 Commit", "a1b2c3d")
        }));
    }

    [Test]
    public void Render_NullBuildItems_TreatedAsEmpty() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.BuildItems, null!)
        );

        Assert.That(GetRows(cut, 0), Is.EqualTo(new[] { ("目前版本", "2.4.0") }));
    }

    [Test]
    public void Render_NullAdditionalDiagnosticItems_TreatedAsEmpty() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
            .Add(section => section.AdditionalDiagnosticItems, null!)
        );

        Assert.That(GetRows(cut, 1), Has.Count.EqualTo(4));
    }

    [Test]
    public void Render_NullNotices_TreatedAsEmptyAndHidesNoticesCard() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.Notices, null!)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("授權與第三方聲明"));
            Assert.That(cut.FindAll(".mud-expand-panel"), Is.Empty);
        }
    }

    [Test]
    public void Render_Default_ShowsDefaultDiagnosticItemsInOrder() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
        );

        Assert.That(GetRows(cut, 1), Is.EqualTo(new[] {
            ("版本", "2.4.0"),
            ("作業系統", RuntimeInformation.OSDescription),
            (".NET 版本", RuntimeInformation.FrameworkDescription),
            ("記錄資料夾", logDirectory)
        }));
    }

    [Test]
    public void Render_AdditionalDiagnosticItems_AppendsAfterDefaults() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
            .Add(section => section.AdditionalDiagnosticItems, [new DiagnosticItem {
                Label = "資料庫",
                Value = "SQLite 3.45"
            }])
        );

        IReadOnlyList<(string Label, string Value)> rows = GetRows(cut, 1);
        using (Assert.EnterMultipleScope()) {
            Assert.That(rows, Has.Count.EqualTo(5));
            Assert.That(rows[4], Is.EqualTo(("資料庫", "SQLite 3.45")));
        }
    }

    [Test]
    public void Render_LogDirectoryNull_OpenButtonDisabledWithReason() {
        IRenderedComponent<AboutSection> cut = RenderSection();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindButton("開啟記錄資料夾").IsDisabled(), Is.True);
            Assert.That(cut.GetVisibleText(), Does.Contain("尚未設定記錄資料夾。"));
            Assert.That(GetRows(cut, 1).Select(row => row.Label), Does.Not.Contain("記錄資料夾"));
        }
    }

    [Test]
    public void Render_LogDirectorySet_OpenButtonEnabledWithoutReason() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindButton("開啟記錄資料夾").IsDisabled(), Is.False);
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("尚未設定記錄資料夾。"));
            Assert.That(cut.FindButton("複製診斷資訊").IsDisabled(), Is.False);
        }
    }

    [Test]
    public void Render_LauncherNotRegistered_HidesOpenButton() {
        registerLauncher = false;

        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.HasButton("開啟記錄資料夾"), Is.False);
            Assert.That(cut.HasButton("複製診斷資訊"), Is.True);
        }
    }

    [Test]
    public void Render_ClipboardNotRegistered_HidesCopyButton() {
        registerClipboard = false;

        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.HasButton("複製診斷資訊"), Is.False);
            Assert.That(cut.HasButton("開啟記錄資料夾"), Is.True);
        }
    }

    [Test]
    public void Render_NoNotices_HidesNoticeCard() {
        IRenderedComponent<AboutSection> cut = RenderSection();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("授權與第三方聲明"));
            Assert.That(cut.HasButton("全部展開"), Is.False);
            Assert.That(cut.FindAll(".mud-expand-panel"), Is.Empty);
        }
    }

    [Test]
    public void Render_Notices_RendersCollapsedPanels() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.Notices, CreateNotices())
        );

        IReadOnlyList<AngleSharp.Dom.IElement> panels = cut.FindAll(".mud-expand-panel");
        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("授權與第三方聲明"));
            Assert.That(panels, Has.Count.EqualTo(2));
            Assert.That(panels.Any(panel => panel.ClassList.Contains("mud-panel-expanded")), Is.False);
            Assert.That(panels[0].TextContent, Does.Contain("MudBlazor"));
            Assert.That(panels[0].TextContent, Does.Contain("v9.11.0"));
            Assert.That(panels[0].TextContent, Does.Contain("MIT"));
            Assert.That(cut.FindButton("全部展開"), Is.Not.Null);
        }
    }

    [Test]
    public void Render_NoticeWithoutVersion_OmitsVersionText() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.Notices, [new ThirdPartyNotice {
                Name = "內部元件",
                License = "專有授權",
                NoticeText = "僅供內部使用。"
            }])
        );

        Assert.That(cut.Find(".mud-expand-panel").TextContent, Does.Not.Contain("v"));
    }

    [Test]
    public void ClickExpandAll_ExpandsAllPanelsAndTogglesText() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.Notices, CreateNotices())
        );

        cut.FindButton("全部展開").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindAll(".mud-expand-panel.mud-panel-expanded"), Has.Count.EqualTo(2));
            Assert.That(cut.HasButton("全部收合"), Is.True);
            Assert.That(cut.HasButton("全部展開"), Is.False);
        }

        cut.FindButton("全部收合").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindAll(".mud-expand-panel.mud-panel-expanded"), Is.Empty);
            Assert.That(cut.HasButton("全部展開"), Is.True);
        }
    }

    [Test]
    public void ClickExpandAll_OnePanelExpandedManually_ExpandsRemainingPanels() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.Notices, CreateNotices())
        );
        cut.Find(".mud-expand-panel .mud-expand-panel-header").Click();

        cut.FindButton("全部展開").Click();

        Assert.That(cut.FindAll(".mud-expand-panel.mud-panel-expanded"), Has.Count.EqualTo(2));
    }

    [Test]
    public void ClickCopy_ClipboardSucceeds_SetsFormattedTextAndShowsSuccess() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
            .Add(section => section.AdditionalDiagnosticItems, [new DiagnosticItem {
                Label = "資料庫",
                Value = "SQLite 3.45"
            }])
        );

        cut.FindButton("複製診斷資訊").Click();

        string newLine = Environment.NewLine;
        string expected = $"版本: 2.4.0{newLine}作業系統: {RuntimeInformation.OSDescription}{newLine}"
            + $".NET 版本: {RuntimeInformation.FrameworkDescription}{newLine}記錄資料夾: {logDirectory}{newLine}資料庫: SQLite 3.45";
        using (Assert.EnterMultipleScope()) {
            Assert.That(copiedText, Is.EqualTo(expected));
            Assert.That(AddedMessages(), Is.EqualTo(new[] { ("已複製診斷資訊。", Severity.Success) }));
        }
    }

    [Test]
    public void ClickCopy_ClipboardFails_ShowsFailureMessage() {
        clipboard.TrySetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(false));
        IRenderedComponent<AboutSection> cut = RenderSection();

        cut.FindButton("複製診斷資訊").Click();

        Assert.That(AddedMessages(), Is.EqualTo(new[] { ("無法複製診斷資訊，請再試一次。", Severity.Error) }));
    }

    [Test]
    public void ClickOpenLogs_DirectoryExists_OpensAndShowsOpenedMessage() {
        Directory.CreateDirectory(logDirectory);
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
        );

        cut.FindButton("開啟記錄資料夾").Click();

        using (Assert.EnterMultipleScope()) {
            launcher.Received(1).OpenFolderAsync(logDirectory, Arg.Any<CancellationToken>());
            Assert.That(AddedMessages(), Is.EqualTo(new[] { ($"已開啟記錄資料夾：{logDirectory}", Severity.Info) }));
        }
    }

    [Test]
    public void ClickOpenLogs_DirectoryMissing_CreatesThenOpensAndShowsCreatedMessage() {
        bool existedWhenOpened = false;
        launcher.OpenFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => {
                existedWhenOpened = Directory.Exists(callInfo.ArgAt<string>(0));
                return Task.FromResult(ExternalLaunchStatus.Started);
            });
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
        );

        cut.FindButton("開啟記錄資料夾").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(existedWhenOpened, Is.True);
            Assert.That(Directory.Exists(logDirectory), Is.True);
            Assert.That(AddedMessages(), Is.EqualTo(new[] { ($"已建立並開啟記錄資料夾：{logDirectory}", Severity.Success) }));
        }
    }

    [Test]
    public void ClickOpenLogs_LauncherReturnsFailed_ShowsFailureMessage() {
        Directory.CreateDirectory(logDirectory);
        launcher.OpenFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ExternalLaunchStatus.Failed));
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
        );

        cut.FindButton("開啟記錄資料夾").Click();

        Assert.That(AddedMessages(), Is.EqualTo(new[] { ("無法開啟記錄資料夾，請再試一次。", Severity.Error) }));
    }

    [Test]
    public void ClickOpenLogs_CreateDirectoryFails_ShowsCreateFailedMessageWithoutOpening() {
        // 上層路徑是檔案，建立子資料夾必定失敗。
        File.WriteAllText(logDirectory, "");
        string blocked = Path.Combine(logDirectory, "logs");
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, blocked)
        );

        cut.FindButton("開啟記錄資料夾").Click();

        using (Assert.EnterMultipleScope()) {
            launcher.DidNotReceiveWithAnyArgs().OpenFolderAsync(default!, default);
            Assert.That(
                AddedMessages(),
                Is.EqualTo(new[] { ("無法建立記錄資料夾，請確認資料夾位置可寫入。", Severity.Error) })
            );
        }
    }

    [Test]
    public void ClickOpenLogs_RelativePath_DoesNotCreateDirectoryAndShowsRejectedMessage() {
        string relative = "dk-about-" + Guid.NewGuid().ToString("N");
        launcher.OpenFolderAsync(relative, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ExternalLaunchStatus.Rejected));
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, relative)
        );

        cut.FindButton("開啟記錄資料夾").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(Directory.Exists(relative), Is.False);
            Assert.That(AddedMessages(), Is.EqualTo(new[] { ("無法開啟記錄資料夾，資料夾路徑無效。", Severity.Error) }));
        }
    }

    [Test]
    public void ClickOpenLogs_LauncherReturnsNotFound_ShowsNotFoundMessage() {
        Directory.CreateDirectory(logDirectory);
        launcher.OpenFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ExternalLaunchStatus.NotFound));
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
        );

        cut.FindButton("開啟記錄資料夾").Click();

        Assert.That(
            AddedMessages(),
            Is.EqualTo(new[] { ("找不到記錄資料夾，請確認該位置存在且是資料夾。", Severity.Error) })
        );
    }

    [Test]
    public async Task CopyAsync_InvokedAgainBeforeFirstCompletes_CopiesOnceAsync() {
        TaskCompletionSource<bool> pending = new();
        clipboard.TrySetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(pending.Task);
        IRenderedComponent<AboutSection> cut = RenderSection();

        // 按鈕的 Disabled 要等下一次 render 才生效，這裡直接呼叫處理常式重現 render 之前的連點。
        Task first = InvokeHandler(cut, "CopyAsync");
        Task second = InvokeHandler(cut, "CopyAsync");
        pending.SetResult(true);
        await Task.WhenAll(first, second);

        using (Assert.EnterMultipleScope()) {
            await clipboard.Received(1).TrySetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
            Assert.That(AddedMessages(), Is.EqualTo(new[] { ("已複製診斷資訊。", Severity.Success) }));
        }
    }

    [Test]
    public async Task OpenLogsAsync_InvokedAgainBeforeFirstCompletes_OpensOnceAsync() {
        Directory.CreateDirectory(logDirectory);
        TaskCompletionSource<ExternalLaunchStatus> pending = new();
        launcher.OpenFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(pending.Task);
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
        );

        Task first = InvokeHandler(cut, "OpenLogsAsync");
        Task second = InvokeHandler(cut, "OpenLogsAsync");
        pending.SetResult(ExternalLaunchStatus.Started);
        await Task.WhenAll(first, second);

        using (Assert.EnterMultipleScope()) {
            await launcher.Received(1).OpenFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
            Assert.That(AddedMessages(), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task CopyAsync_FirstFinishedThenInvokedAgain_CopiesAgainAsync() {
        IRenderedComponent<AboutSection> cut = RenderSection();

        await InvokeHandler(cut, "CopyAsync");
        await InvokeHandler(cut, "CopyAsync");

        await clipboard.Received(2).TrySetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Render_DataDirectoryBlank_HasNoDataButtonOrText(string? dataDirectory) {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.DataDirectory, dataDirectory)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.HasButton("開啟資料資料夾"), Is.False);
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("資料資料夾"));
        }
    }

    [Test]
    public void Render_DataDirectorySet_ShowsButtonWithoutAddingDiagnostics() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
            .Add(section => section.DataDirectory, dataDirectory)
        );

        cut.FindButton("複製診斷資訊").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindButton("開啟資料資料夾").IsDisabled(), Is.False);
            Assert.That(GetRows(cut, 1), Has.Count.EqualTo(4));
            Assert.That(copiedText, Does.Not.Contain(dataDirectory));
        }
    }

    [Test]
    public void Render_DataDirectorySetAndLauncherNotRegistered_HidesDataButton() {
        registerLauncher = false;

        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.DataDirectory, dataDirectory)
        );

        Assert.That(cut.HasButton("開啟資料資料夾"), Is.False);
    }

    [Test]
    public void Render_OpenDataDirectoryButtonTextOverride_ShowsCustomText() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.DataDirectory, dataDirectory)
            .Add(section => section.OpenDataDirectoryButtonText, "自訂資料按鈕")
        );

        Assert.That(cut.HasButton("自訂資料按鈕"), Is.True);
    }

    [TestCase(ExternalLaunchStatus.Started, "已開啟資料資料夾：{0}", Severity.Info)]
    [TestCase(ExternalLaunchStatus.Rejected, "無法開啟資料資料夾，資料夾路徑無效。", Severity.Error)]
    [TestCase(ExternalLaunchStatus.NotFound, "找不到資料資料夾，請確認該位置存在且是資料夾。", Severity.Error)]
    [TestCase(ExternalLaunchStatus.Failed, "無法開啟資料資料夾，請再試一次。", Severity.Error)]
    public void ClickOpenDataDirectory_MissingDirectory_DoesNotCreateAndShowsMessageForStatus(
        ExternalLaunchStatus status,
        string format,
        Severity severity
    ) {
        launcher.OpenFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(status));
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.DataDirectory, dataDirectory)
        );

        cut.FindButton("開啟資料資料夾").Click();

        using (Assert.EnterMultipleScope()) {
            launcher.Received(1).OpenFolderAsync(dataDirectory, Arg.Any<CancellationToken>());
            Assert.That(Directory.Exists(dataDirectory), Is.False);
            Assert.That(AddedMessages(), Is.EqualTo(new[] { (string.Format(format, dataDirectory), severity) }));
        }
    }

    [Test]
    public async Task OpenDataDirectoryAsync_InvokedAgainBeforeFirstCompletes_OpensOnceAsync() {
        TaskCompletionSource<ExternalLaunchStatus> pending = new();
        launcher.OpenFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(pending.Task);
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.LogDirectory, logDirectory)
            .Add(section => section.DataDirectory, dataDirectory)
        );

        Task first = InvokeHandler(cut, "OpenDataDirectoryAsync");
        Task second = InvokeHandler(cut, "OpenDataDirectoryAsync");
        Task logs = InvokeHandler(cut, "OpenLogsAsync");
        pending.SetResult(ExternalLaunchStatus.Started);
        await Task.WhenAll(first, second, logs);

        await launcher.Received(1).OpenFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    public static IEnumerable<TestCaseData> TextOverrideCases() {
        yield return Case("VersionLabel", "自訂版本標籤", parameters => parameters.Add(section => section.VersionLabel, "自訂版本標籤"));
        yield return Case("CopyButtonText", "自訂複製", parameters => parameters.Add(section => section.CopyButtonText, "自訂複製"));
        yield return Case("OpenLogsButtonText", "自訂開啟", parameters => parameters.Add(section => section.OpenLogsButtonText, "自訂開啟"));
        yield return Case("DiagnosticsTitle", "自訂診斷標題", parameters => parameters.Add(section => section.DiagnosticsTitle, "自訂診斷標題"));
        yield return Case("DiagnosticsDescription", "自訂診斷說明", parameters => parameters.Add(section => section.DiagnosticsDescription, "自訂診斷說明"));
        yield return Case("NoticesTitle", "自訂授權標題", parameters => parameters.Add(section => section.NoticesTitle, "自訂授權標題"));
        yield return Case("NoticesDescription", "自訂授權說明", parameters => parameters.Add(section => section.NoticesDescription, "自訂授權說明"));
        yield return Case("ExpandAllText", "自訂展開", parameters => parameters.Add(section => section.ExpandAllText, "自訂展開"));
    }

    [TestCaseSource(nameof(TextOverrideCases))]
    public void Render_TextOverride_ShowsCustomText(Action<ComponentParameterCollectionBuilder<AboutSection>> configure, string expected) {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => {
            parameters
                .Add(section => section.LogDirectory, logDirectory)
                .Add(section => section.Notices, CreateNotices());
            configure(parameters);
        });

        Assert.That(cut.GetVisibleText(), Does.Contain(expected));
    }

    [Test]
    public void Render_CollapseAllTextOverride_ShowsCustomTextAfterExpandAll() {
        IRenderedComponent<AboutSection> cut = RenderSection(parameters => parameters
            .Add(section => section.Notices, CreateNotices())
            .Add(section => section.CollapseAllText, "自訂收合")
            .Add(section => section.ExpandAllText, "自訂展開")
        );

        cut.FindButton("自訂展開").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.HasButton("自訂收合"), Is.True);
            Assert.That(cut.HasButton("全部收合"), Is.False);
        }
    }

    private static TestCaseData Case(string name, string expected, Action<ComponentParameterCollectionBuilder<AboutSection>> configure) {
        return new TestCaseData(configure, expected).SetName($"Render_TextOverride_ShowsCustomText({name})");
    }

    private static Task InvokeHandler(IRenderedComponent<AboutSection> cut, string methodName) {
        MethodInfo method = typeof(AboutSection).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (Task)method.Invoke(cut.Instance, null)!;
    }

    private static IReadOnlyList<ThirdPartyNotice> CreateNotices() {
        return [
            new ThirdPartyNotice {
                Name = "MudBlazor",
                Version = "9.11.0",
                License = "MIT",
                NoticeText = "MIT License\nCopyright (c) MudBlazor"
            },
            new ThirdPartyNotice {
                Name = "Velopack",
                Version = "1.2.161",
                License = "MIT",
                NoticeText = "MIT License\nCopyright (c) Velopack"
            }
        ];
    }

    private IRenderedComponent<AboutSection> RenderSection(
        Action<ComponentParameterCollectionBuilder<AboutSection>>? configure = null
    ) {
        if (registerClipboard) {
            Context.Services.AddSingleton(clipboard);
        }

        if (registerLauncher) {
            Context.Services.AddSingleton(launcher);
        }

        return Context.Render<AboutSection>(parameters => {
            parameters
                .Add(section => section.AppName, "工作台工具")
                .Add(section => section.Version, "2.4.0");
            configure?.Invoke(parameters);
        });
    }

    private static IReadOnlyList<(string Label, string Value)> GetRows(IRenderedComponent<AboutSection> cut, int listIndex) {
        AngleSharp.Dom.IElement list = cut.FindAll("dl.dk-detail-list")[listIndex];
        return [.. list.QuerySelectorAll(":scope > div")
            .Select(row => (
                row.QuerySelector("dt")!.TextContent.Trim(),
                row.QuerySelector("dd")!.TextContent.Trim()
            ))
        ];
    }

    private List<(string Message, Severity Severity)> AddedMessages() {
        return [.. snackbar.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ISnackbar.Add) && call.GetArguments()[0] is string)
            .Select(call => ((string)call.GetArguments()[0]!, (Severity)call.GetArguments()[1]!))
        ];
    }
}
