using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 把目錄的存取控制清單設為只允許目前 Windows 使用者。
/// </summary>
[SupportedOSPlatform("windows")]
internal static class CurrentUserAcl {
    /// <summary>
    /// 套用只含目前使用者的受保護存取控制清單。
    /// </summary>
    /// <param name="path">目錄路徑。</param>
    /// <param name="directoryIsNew">目錄是否尚未存在；尚未存在時建立當下即套用，不留下預設權限的空窗。</param>
    /// <exception cref="InvalidOperationException">無法取得目前使用者的 SID。</exception>
    public static void Apply(string path, bool directoryIsNew) {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        SecurityIdentifier userSid = identity.User
            ?? throw new InvalidOperationException("無法取得目前 Windows 使用者的 SID。");

        DirectorySecurity security = new();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(
            userSid,
            FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None,
            AccessControlType.Allow
        ));

        DirectoryInfo directory = new(path);
        if (directoryIsNew) {
            directory.Create(security);
        } else {
            directory.SetAccessControl(security);
        }
    }

    /// <summary>
    /// 確認目錄的存取控制清單是受保護的，且只含目前使用者的允許規則。
    /// </summary>
    /// <param name="path">目錄路徑。</param>
    /// <returns>符合則為 <see langword="true" />；目錄不存在或規則有其他主體、拒絕規則、繼承而來的規則時為 <see langword="false" />。</returns>
    /// <exception cref="InvalidOperationException">無法取得目前使用者的 SID。</exception>
    public static bool IsRestricted(string path) {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        SecurityIdentifier userSid = identity.User
            ?? throw new InvalidOperationException("無法取得目前 Windows 使用者的 SID。");

        DirectorySecurity security;
        try {
            security = new DirectoryInfo(path).GetAccessControl(AccessControlSections.Access);
        } catch (DirectoryNotFoundException) {
            return false;
        }

        if (!security.AreAccessRulesProtected) {
            return false;
        }

        AuthorizationRuleCollection rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier));
        if (rules.Count == 0) {
            return false;
        }

        foreach (FileSystemAccessRule rule in rules) {
            if (rule.AccessControlType != AccessControlType.Allow || !userSid.Equals(rule.IdentityReference)) {
                return false;
            }
        }

        return true;
    }
}
