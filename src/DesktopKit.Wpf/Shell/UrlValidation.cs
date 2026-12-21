namespace CloudyWing.DesktopKit.Wpf;

internal readonly record struct UrlValidation(ExternalTargetRejection Rejection, Uri? Uri) {
    internal bool IsValid => Rejection == ExternalTargetRejection.None;
}
