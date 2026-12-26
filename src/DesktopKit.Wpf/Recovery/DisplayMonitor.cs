namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 一台螢幕的邊界與有效 DPI。
/// </summary>
internal readonly record struct DisplayMonitor(int Left, int Top, int Right, int Bottom, uint DpiX, uint DpiY);
