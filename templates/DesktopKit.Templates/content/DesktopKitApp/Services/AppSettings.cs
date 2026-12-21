using CloudyWing.DesktopKit.Wpf;

namespace DesktopKitApp.Services;

public sealed record AppSettings(CloseBehavior CloseBehavior = CloseBehavior.Exit, bool StartMinimized = false);
