using Microsoft.Win32;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
public sealed class RegistryRunKeyStoreTests {
    private const string TestParentPath = @"Software\CloudyWing.DesktopKit.Tests";

    private string rootPath = null!;
    private string keyPath = null!;
    private RegistryRunKeyStore sut = null!;

    [OneTimeTearDown]
    public void OneTimeTearDown() {
        // 每個測試只刪自己的子機碼，父機碼在所有測試結束後才清除；仍有其他內容時不刪，避免誤刪非本測試建立的資料。
        using RegistryKey? parent = Registry.CurrentUser.OpenSubKey(TestParentPath);
        if (parent is null || parent.SubKeyCount > 0 || parent.ValueCount > 0) {
            return;
        }

        parent.Close();
        Registry.CurrentUser.DeleteSubKey(TestParentPath, false);
    }

    [SetUp]
    public void SetUp() {
        // 只寫入暫存機碼，不碰真實的 Run 機碼。
        rootPath = TestParentPath + @"\" + Guid.NewGuid().ToString("N");
        keyPath = rootPath + @"\Run";
        sut = new RegistryRunKeyStore(keyPath);
    }

    [TearDown]
    public void TearDown() {
        Registry.CurrentUser.DeleteSubKeyTree(rootPath, false);
    }

    [Test]
    public void Write_ThenRead_RoundTripsString() {
        sut.Write("Value", "\"C:\\app.exe\" --x");

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Read("Value"), Is.EqualTo("\"C:\\app.exe\" --x"));
            Assert.That(sut.Exists("Value"), Is.True);
        }
    }

    [Test]
    public void Delete_RemovesValue() {
        sut.Write("Value", "x");

        sut.Delete("Value");

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Read("Value"), Is.Null);
            Assert.That(sut.Exists("Value"), Is.False);
        }
    }

    [Test]
    public void Delete_MissingValue_DoesNotThrow() {
        Assert.That(() => sut.Delete("Missing"), Throws.Nothing);
    }

    [Test]
    public void Read_MissingValue_ReturnsNull() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Read("Missing"), Is.Null);
            Assert.That(sut.Exists("Missing"), Is.False);
        }
    }

    [Test]
    public void Read_NonStringValue_ReturnsNull() {
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath, true)) {
            key.SetValue("Number", 5, RegistryValueKind.DWord);
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Read("Number"), Is.Null);
            Assert.That(sut.Exists("Number"), Is.True);
        }
    }
}
