using System.Reflection;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Updates;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Architecture;

[TestFixture]
public sealed class PublicApiEvolutionTests {
    [Test]
    public void IBusyCoordinator_OptionalParameters_AreOnlyOptionsObjectAndCancellationToken() {
        List<string> unexpected = [];

        foreach (MethodInfo method in typeof(IBusyCoordinator).GetMethods()) {
            foreach (ParameterInfo parameter in method.GetParameters().Where(parameter => parameter.IsOptional)) {
                bool allowed = parameter.ParameterType == typeof(CancellationToken)
                    || parameter.ParameterType == typeof(BusyOperationOptions)
                    || parameter.ParameterType == typeof(StopAcceptingOptions);
                if (!allowed) {
                    unexpected.Add($"{method.Name}({parameter.ParameterType.Name} {parameter.Name})");
                }
            }
        }

        Assert.That(unexpected, Is.Empty);
    }

    [Test]
    public void IBusyCoordinator_Methods_DoNotTakeKeyOrCancelFlagParameters() {
        MethodInfo begin = typeof(IBusyCoordinator).GetMethod(nameof(IBusyCoordinator.BeginOperationAsync))!;
        MethodInfo stop = typeof(IBusyCoordinator).GetMethod(nameof(IBusyCoordinator.StopAccepting))!;

        using (Assert.EnterMultipleScope()) {
            Assert.That(typeof(IBusyCoordinator).GetMethods().Count(method => method.Name == begin.Name), Is.EqualTo(1));
            Assert.That(typeof(IBusyCoordinator).GetMethods().Count(method => method.Name == stop.Name), Is.EqualTo(1));
            Assert.That(
                begin.GetParameters().Select(parameter => parameter.ParameterType),
                Is.EqualTo(new[] { typeof(BusyOperationOptions), typeof(CancellationToken) })
            );
            Assert.That(
                stop.GetParameters().Select(parameter => parameter.ParameterType),
                Is.EqualTo(new[] { typeof(StopAcceptingOptions) })
            );
        }
    }

    [Test]
    public void IOperationTracker_OptionalParameters_AreOnlyOptionsObjectAndCancellationToken() {
        List<string> unexpected = [];

        foreach (MethodInfo method in typeof(IOperationTracker).GetMethods()) {
            foreach (ParameterInfo parameter in method.GetParameters().Where(parameter => parameter.IsOptional)) {
                bool allowed = parameter.ParameterType == typeof(CancellationToken)
                    || parameter.ParameterType == typeof(TrackedOperationOptions);
                if (!allowed) {
                    unexpected.Add($"{method.Name}({parameter.ParameterType.Name} {parameter.Name})");
                }
            }
        }

        Assert.That(unexpected, Is.Empty);
    }

    [Test]
    public void IOperationTracker_BeginTrackedOperationAsync_HasSingleOverloadWithoutKeyParameter() {
        MethodInfo[] begin = [.. typeof(IOperationTracker).GetMethods()
            .Where(method => method.Name == nameof(IOperationTracker.BeginTrackedOperationAsync))
        ];

        using (Assert.EnterMultipleScope()) {
            Assert.That(begin, Has.Length.EqualTo(1));
            Assert.That(
                begin[0].GetParameters().Select(parameter => parameter.ParameterType),
                Is.EqualTo(new[] { typeof(string), typeof(TrackedOperationOptions), typeof(CancellationToken) })
            );
        }
    }

    [TestCase(typeof(JsonSettingsLoadResult<object>))]
    [TestCase(typeof(JsonSettingsSaveResult<object>))]
    [TestCase(typeof(ConfigReadResult<object>))]
    [TestCase(typeof(AtomicWriteResult))]
    [TestCase(typeof(FileReadResult))]
    [TestCase(typeof(UpdateApplyResult))]
    [TestCase(typeof(UpdateHookResult))]
    [TestCase(typeof(OperationActivity))]
    [TestCase(typeof(TrackedOperationSnapshot))]
    [TestCase(typeof(StoreAppLicenseResult))]
    [TestCase(typeof(StoreAddOnLicense))]
    [TestCase(typeof(StorePurchaseResult))]
    [TestCase(typeof(StoreProductInfo))]
    [TestCase(typeof(StoreProductInfoResult))]
    [TestCase(typeof(FileOperationGroup))]
    [TestCase(typeof(FileOperationEntry))]
    [TestCase(typeof(FileOperationProgress))]
    [TestCase(typeof(FileUndoResult))]
    [TestCase(typeof(FileUndoSkip))]
    [TestCase(typeof(RecycleResult))]
    [TestCase(typeof(RecycleRestoreOutcome))]
    [TestCase(typeof(DiagnosticItem))]
    [TestCase(typeof(FileTypeFilter))]
    [TestCase(typeof(AppNavItem))]
    [TestCase(typeof(SettingOption<>))]
    [TestCase(typeof(ThirdPartyNotice))]
    [TestCase(typeof(UpdateApplyAvailability))]
    [TestCase(typeof(UpdateSourceSelection))]
    [TestCase(typeof(UpdateOffer))]
    [TestCase(typeof(UpdateState))]
    [TestCase(typeof(MessageOptions))]
    [TestCase(typeof(AtomicWriteOptions))]
    [TestCase(typeof(BusyOperationOptions))]
    [TestCase(typeof(ConfirmOptions))]
    [TestCase(typeof(FilePickerOptions))]
    [TestCase(typeof(FileDropItem))]
    [TestCase(typeof(FileDropData))]
    [TestCase(typeof(FileDropRejection))]
    [TestCase(typeof(FileDropResult))]
    [TestCase(typeof(FolderPickerOptions))]
    [TestCase(typeof(SaveFilePickerOptions))]
    [TestCase(typeof(StopAcceptingOptions))]
    [TestCase(typeof(TrackedOperationOptions))]
    [TestCase(typeof(DesktopKitThemeOptions))]
    public void PublicRecords_AreNotPositionalRecords(Type recordType) {
        ConstructorInfo[] publicConstructors = recordType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);

        using (Assert.EnterMultipleScope()) {
            Assert.That(publicConstructors, Has.Length.EqualTo(1));
            Assert.That(publicConstructors[0].GetParameters(), Is.Empty);
            Assert.That(recordType.GetMethod("Deconstruct"), Is.Null);
        }
    }

    [Test]
    public void IPromptService_ConfirmAsync_HasSingleOverloadWithOptionsObject() {
        MethodInfo[] confirm = [.. typeof(IPromptService).GetMethods()
            .Where(method => method.Name == nameof(IPromptService.ConfirmAsync))
        ];

        using (Assert.EnterMultipleScope()) {
            Assert.That(confirm, Has.Length.EqualTo(1));
            Assert.That(
                confirm[0].GetParameters().Select(parameter => parameter.ParameterType),
                Is.EqualTo(new[] { typeof(string), typeof(string), typeof(ConfirmOptions) })
            );
            Assert.That(confirm[0].GetParameters()[2].IsOptional, Is.True);
        }
    }

    [Test]
    public void IPromptService_ShowMessageAsync_HasSingleOverloadWithOptionsObject() {
        MethodInfo[] showMessage = [.. typeof(IPromptService).GetMethods()
            .Where(method => method.Name == nameof(IPromptService.ShowMessageAsync))
        ];

        using (Assert.EnterMultipleScope()) {
            Assert.That(showMessage, Has.Length.EqualTo(1));
            Assert.That(
                showMessage[0].GetParameters().Select(parameter => parameter.ParameterType),
                Is.EqualTo(new[] { typeof(string), typeof(string), typeof(MessageOptions) })
            );
            Assert.That(showMessage[0].GetParameters()[2].IsOptional, Is.True);
        }
    }

    [Test]
    public void DesktopKitTheme_Create_HasSingleOverloadWithOptionsObject() {
        MethodInfo[] create = [.. typeof(DesktopKitTheme).GetMethods()
            .Where(method => method.Name == nameof(DesktopKitTheme.Create))
        ];

        using (Assert.EnterMultipleScope()) {
            Assert.That(create, Has.Length.EqualTo(1));
            Assert.That(
                create[0].GetParameters().Select(parameter => parameter.ParameterType),
                Is.EqualTo(new[] { typeof(DesktopKitThemeOptions) })
            );
            Assert.That(create[0].GetParameters()[0].IsOptional, Is.True);
        }
    }

    [Test]
    public void Options_Defaults_MatchPreviousOptionalParameterDefaults() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(new BusyOperationOptions().Key, Is.Null);
            Assert.That(new TrackedOperationOptions().Key, Is.Null);
            Assert.That(new StopAcceptingOptions().CancelActiveOperations, Is.True);
            Assert.That(new ConfirmOptions().ConfirmText, Is.Null);
            Assert.That(new ConfirmOptions().CancelText, Is.Null);
            Assert.That(new MessageOptions().OkText, Is.Null);
        }
    }
}
