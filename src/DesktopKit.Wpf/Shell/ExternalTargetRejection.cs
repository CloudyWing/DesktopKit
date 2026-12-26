namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 外部目標被拒絕的原因類別，只用於記錄，不含網址與路徑內容。
/// </summary>
internal enum ExternalTargetRejection {
    None,
    Blank,
    InvalidFormat,
    SchemeNotAllowed,
    MissingHost,
    HasUserInfo,
    NotFullyQualified,
    InvalidPath,
    DevicePath,
    AlternateStream,
    ExtensionNotAllowed
}
