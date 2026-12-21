using CloudyWing.DesktopKit.Core;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

[assembly: SetUICulture("zh-TW")]
[assembly: CloudyWing.DesktopKit.Hosting.Tests.ResetUICultureOverride]

namespace CloudyWing.DesktopKit.Hosting.Tests;

/// <summary>
/// 每個測試前後把程序層級的 <see cref="DesktopKitLocalization.UICulture" /> 設回 <see langword="null" />，避免切換語言的測試影響其他測試。
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
internal sealed class ResetUICultureOverrideAttribute : Attribute, ITestAction {
    public ActionTargets Targets => ActionTargets.Test;

    public void BeforeTest(ITest test) {
        DesktopKitLocalization.UICulture = null;
    }

    public void AfterTest(ITest test) {
        DesktopKitLocalization.UICulture = null;
    }
}
