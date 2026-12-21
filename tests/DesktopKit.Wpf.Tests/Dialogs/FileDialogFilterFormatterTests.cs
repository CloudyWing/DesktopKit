using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Dialogs;

[TestFixture]
public sealed class FileDialogFilterFormatterTests {
    [Test]
    public void Format_NullOrEmpty_ReturnsNull() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(FileDialogFilterFormatter.Format(null), Is.Null);
            Assert.That(FileDialogFilterFormatter.Format([]), Is.Null);
        }
    }

    [Test]
    public void Format_SingleFilterWithTwoExtensions_ReturnsDescriptionPipePatterns() {
        string? result = FileDialogFilterFormatter.Format([new FileTypeFilter {
            Description = "JSON 檔案",
            Extensions = [".json", ".jsonc"]
        }]);

        Assert.That(result, Is.EqualTo("JSON 檔案|*.json;*.jsonc"));
    }

    [Test]
    public void Format_EmptyExtensions_ReturnsAllFilesPattern() {
        string? result = FileDialogFilterFormatter.Format([new FileTypeFilter {
            Description = "所有檔案",
            Extensions = []
        }]);

        Assert.That(result, Is.EqualTo("所有檔案|*.*"));
    }

    [Test]
    public void Format_MultipleFilters_JoinedByPipe() {
        string? result = FileDialogFilterFormatter.Format([
            new FileTypeFilter { Description = "文字", Extensions = [".txt"] },
            new FileTypeFilter { Description = "圖片", Extensions = [".png", ".jpg"] }
        ]);

        Assert.That(result, Is.EqualTo("文字|*.txt|圖片|*.png;*.jpg"));
    }

    [Test]
    public void StripLeadingDot_ReturnsExtensionWithoutDot() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(FileDialogFilterFormatter.StripLeadingDot(".json"), Is.EqualTo("json"));
            Assert.That(FileDialogFilterFormatter.NormalizeDefaultExtension(".json"), Is.EqualTo("json"));
            Assert.That(FileDialogFilterFormatter.NormalizeDefaultExtension(null), Is.Null);
        }
    }

    [TestCase("", ".json")]
    [TestCase("   ", ".json")]
    [TestCase("a|b", ".json")]
    [TestCase("a\u0001b", ".json")]
    [TestCase("說明", "json")]
    [TestCase("說明", ".")]
    [TestCase("說明", ".js*")]
    [TestCase("說明", ".a;b")]
    [TestCase("說明", ".a|b")]
    [TestCase("說明", ".a b")]
    [TestCase("說明", ".a/b")]
    [TestCase("說明", ".a\\b")]
    [TestCase("說明", ".a\"b")]
    [TestCase("說明", ".a:b")]
    [TestCase("說明", ".a<b")]
    [TestCase("說明", ".a?b")]
    public void Format_InvalidInput_ThrowsArgumentException(string description, string extension) {
        Assert.Throws<ArgumentException>(() => FileDialogFilterFormatter.Format([new FileTypeFilter {
            Description = description,
            Extensions = [extension]
        }]));
    }

    [TestCase("json")]
    [TestCase(".")]
    [TestCase(".a b")]
    [TestCase(".a*")]
    public void Format_InvalidDefaultExtension_ThrowsArgumentException(string extension) {
        Assert.Throws<ArgumentException>(() => FileDialogFilterFormatter.NormalizeDefaultExtension(extension));
    }
}
