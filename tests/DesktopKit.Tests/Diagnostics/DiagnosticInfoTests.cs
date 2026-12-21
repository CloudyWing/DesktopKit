using System.Runtime.InteropServices;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Diagnostics;

[TestFixture]
public sealed class DiagnosticInfoTests {
    [Test]
    public void CreateDefault_WithLogDirectory_ReturnsFourItemsInOrder() {
        IReadOnlyList<DiagnosticItem> items = DiagnosticInfo.CreateDefault("1.2.3", @"C:\Data\logs");

        Assert.That(items, Is.EqualTo(new[] {
            new DiagnosticItem { Label = "版本", Value = "1.2.3" },
            new DiagnosticItem { Label = "作業系統", Value = RuntimeInformation.OSDescription },
            new DiagnosticItem { Label = ".NET 版本", Value = RuntimeInformation.FrameworkDescription },
            new DiagnosticItem { Label = "記錄資料夾", Value = @"C:\Data\logs" }
        }));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void CreateDefault_LogDirectoryNull_OmitsLogDirectoryItem(string? logDirectory) {
        IReadOnlyList<DiagnosticItem> items = DiagnosticInfo.CreateDefault("1.2.3", logDirectory);

        using (Assert.EnterMultipleScope()) {
            Assert.That(items, Has.Count.EqualTo(3));
            Assert.That(items.Select(item => item.Label), Does.Not.Contain("記錄資料夾"));
        }
    }

    [Test]
    public void CreateDefault_VersionNull_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => DiagnosticInfo.CreateDefault(null!, null));
    }

    [Test]
    public void Format_Items_JoinsLabelColonValueLines() {
        DiagnosticItem[] items = [
            new() { Label = "版本", Value = "1.2.3" },
            new() { Label = "記錄資料夾", Value = @"C:\Data\logs" }
        ];

        string text = DiagnosticInfo.Format(items);

        Assert.That(text, Is.EqualTo("版本: 1.2.3" + Environment.NewLine + @"記錄資料夾: C:\Data\logs"));
    }

    [Test]
    public void Format_Empty_ReturnsEmptyString() {
        string text = DiagnosticInfo.Format([]);

        Assert.That(text, Is.EqualTo(""));
    }

    [Test]
    public void Format_Null_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => DiagnosticInfo.Format(null!));
    }
}
