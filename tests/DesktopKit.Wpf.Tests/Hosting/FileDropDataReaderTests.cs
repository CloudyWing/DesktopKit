using System.IO;
using System.Text;
using System.Windows;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class FileDropDataReaderTests {
    private ListLogger<FileDropDataReaderTests> logger = null!;

    [SetUp]
    public void SetUp() {
        logger = new ListLogger<FileDropDataReaderTests>();
    }

    [Test]
    public void Read_FileDropWithChineseAndSpaces_ReturnsPathsAndResolvesFolders() {
        string[] paths = [@"C:\data\報 表 一.xlsx", @"C:\data\資料 夾"];
        DataObject data = new(DataFormats.FileDrop, paths);

        FileDropData result = FileDropDataReader.Resolve(
            FileDropDataReader.Read(data, logger),
            path => path == paths[1]
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(FileDropDataReader.IsFileDrag(data), Is.True);
            Assert.That(result.Items, Is.EqualTo(new[] {
                new FileDropItem { Path = paths[0], IsFolder = false },
                new FileDropItem { Path = paths[1], IsFolder = true }
            }));
            Assert.That(result.UnresolvedNames, Is.Empty);
        }
    }

    [Test]
    public void Read_VirtualFiles_ReturnsLastSegmentsAsNames() {
        DataObject data = Virtual(Descriptor(@"資料夾\報 表.xlsx", "note.txt"));

        FileDropDataReader.Payload result = FileDropDataReader.Read(data, logger);

        using (Assert.EnterMultipleScope()) {
            Assert.That(FileDropDataReader.IsFileDrag(data), Is.True);
            Assert.That(result.Paths, Is.Empty);
            Assert.That(result.UnresolvedNames, Is.EqualTo(new[] { "報 表.xlsx", "note.txt" }));
        }
    }

    [Test]
    public void Read_BothFormats_UsesFileDropOnly() {
        DataObject data = Virtual(Descriptor("virtual.txt"));
        data.SetData(DataFormats.FileDrop, new[] { @"C:\data\real.txt" });

        FileDropDataReader.Payload result = FileDropDataReader.Read(data, logger);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Paths, Is.EqualTo(new[] { @"C:\data\real.txt" }));
            Assert.That(result.UnresolvedNames, Is.Empty);
        }
    }

    [TestCase(2)]
    [TestCase(100)]
    [TestCase(595)]
    public void Read_TruncatedDescriptor_ReturnsEmptyAndLogs(int length) {
        DataObject data = Virtual(Descriptor("a.txt")[..length]);

        FileDropDataReader.Payload result = FileDropDataReader.Read(data, logger);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Paths, Is.Empty);
            Assert.That(result.UnresolvedNames, Is.Empty);
            Assert.That(logger.Of(LogLevel.Warning).Single().EventId.Id, Is.EqualTo(4013));
        }
    }

    [Test]
    public void Read_CountLargerThanContent_ReturnsEmptyAndLogs() {
        byte[] bytes = Descriptor("a.txt");
        BitConverter.GetBytes(uint.MaxValue).CopyTo(bytes, 0);

        FileDropDataReader.Payload result = FileDropDataReader.Read(Virtual(bytes), logger);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.UnresolvedNames, Is.Empty);
            Assert.That(logger.Of(LogLevel.Warning).Single().EventId.Id, Is.EqualTo(4013));
        }
    }

    [Test]
    public void IsFileDrag_TextData_IsFalse() {
        Assert.That(FileDropDataReader.IsFileDrag(new DataObject(DataFormats.UnicodeText, "x")), Is.False);
    }

    private static DataObject Virtual(byte[] bytes) {
        DataObject data = new();
        data.SetData(FileDropDataReader.FileGroupDescriptorFormat, new MemoryStream(bytes));
        return data;
    }

    private static byte[] Descriptor(params string[] names) {
        byte[] bytes = new byte[4 + names.Length * 592];
        BitConverter.GetBytes(names.Length).CopyTo(bytes, 0);
        for (int i = 0; i < names.Length; i++) {
            Encoding.Unicode.GetBytes(names[i]).CopyTo(bytes, 4 + i * 592 + 72);
        }

        return bytes;
    }
}
