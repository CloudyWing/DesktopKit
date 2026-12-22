using CloudyWing.DesktopKit.Tests.Support;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;

[assembly: NoSynchronizationContext]

namespace CloudyWing.DesktopKit.Tests.Support;

/// <summary>
/// 測試開始前移除 NUnit 安裝的 <see cref="SafeSynchronizationContext" />。
/// 有同步內容時，<see cref="TaskCompletionSource" /> 完成後的接續工作改在其他執行緒執行，測試會在接續工作完成前就檢查結果。
/// </summary>
/// <remarks>
/// 只移除 NUnit 直接安裝的型別，執行緒原有的其他同步內容保留。STA 非同步測試不受影響，NUnit 執行測試方法時會另外安裝單一執行緒的同步內容。
/// </remarks>
[AttributeUsage(AttributeTargets.Assembly)]
internal sealed class NoSynchronizationContextAttribute : Attribute, ITestAction {
    public ActionTargets Targets => ActionTargets.Test;

    public void BeforeTest(ITest test) {
        if (SynchronizationContext.Current?.GetType() == typeof(SafeSynchronizationContext)) {
            SynchronizationContext.SetSynchronizationContext(null);
        }
    }

    public void AfterTest(ITest test) {
    }
}
