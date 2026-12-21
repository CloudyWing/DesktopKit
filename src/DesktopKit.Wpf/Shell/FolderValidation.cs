using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Wpf;

internal readonly record struct FolderValidation(ExternalLaunchStatus Status, ExternalTargetRejection Rejection, string? FullPath) {
    internal bool IsValid => Status == ExternalLaunchStatus.Started;
}
