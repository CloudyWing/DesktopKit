using CloudyWing.DesktopKit.Testing.Components;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Support;

/// <summary>
/// 把 <see cref="ComponentTestBase" /> 的內容建立與釋放掛上 NUnit 的 <c>[SetUp]</c> 與 <c>[TearDown]</c>。
/// </summary>
public abstract class ComponentTestFixture : ComponentTestBase {
    [SetUp]
    public void SetUpComponentContext() {
        SetUpContext();
    }

    [TearDown]
    public async Task TearDownComponentContextAsync() {
        await TearDownContextAsync();
    }
}
