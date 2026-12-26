using System.IO;
using System.Text;
using System.Windows;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 讀取檔案拖放的資料。
/// </summary>
internal static partial class FileDropDataReader {
    internal const string FileGroupDescriptorFormat = "FileGroupDescriptorW";

    // FILEDESCRIPTORW 固定 592 位元組，檔名是位移 72 起的 260 個 UTF-16 字元。
    private const int DescriptorSize = 592;
    private const int NameOffset = 72;
    private const int NameByteLength = 520;
    private const int CountSize = 4;
    private const int MaxDescriptorCount = 10000;

    /// <summary>
    /// 拖放事件中讀出的原始內容。事件結束後資料物件不再有效，因此先讀成字串。
    /// </summary>
    internal sealed record Payload(IReadOnlyList<string> Paths, IReadOnlyList<string> UnresolvedNames);

    internal static bool IsFileDrag(IDataObject data) {
        return data.GetDataPresent(DataFormats.FileDrop) || data.GetDataPresent(FileGroupDescriptorFormat);
    }

    /// <summary>
    /// 在拖放事件中同步讀取。有實體路徑時只取路徑；否則取虛擬項目的名稱。
    /// </summary>
    internal static Payload Read(IDataObject data, ILogger logger) {
        if (data.GetDataPresent(DataFormats.FileDrop)) {
            return new Payload(data.GetData(DataFormats.FileDrop) as string[] ?? [], []);
        }

        if (data.GetData(FileGroupDescriptorFormat) is MemoryStream stream
            && TryParseNames(stream.ToArray(), out IReadOnlyList<string> names)
        ) {
            return new Payload([], names);
        }

        LogDescriptorUnparsable(logger);
        return new Payload([], []);
    }

    internal static FileDropData Resolve(Payload payload, Func<string, bool> directoryExists) {
        return new FileDropData {
            Items = [.. payload.Paths.Select(path => new FileDropItem { Path = path, IsFolder = directoryExists(path) })],
            UnresolvedNames = payload.UnresolvedNames
        };
    }

    private static bool TryParseNames(byte[] bytes, out IReadOnlyList<string> names) {
        names = [];
        if (bytes.Length < CountSize) {
            return false;
        }

        uint count = BitConverter.ToUInt32(bytes, 0);
        if (count > MaxDescriptorCount || count > (bytes.Length - CountSize) / DescriptorSize) {
            return false;
        }

        List<string> result = [];
        for (int index = 0; index < count; index++) {
            string name = Encoding.Unicode.GetString(bytes, CountSize + index * DescriptorSize + NameOffset, NameByteLength);
            int terminator = name.IndexOf('\0');
            if (terminator >= 0) {
                name = name[..terminator];
            }

            string[] segments = name.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length > 0) {
                result.Add(segments[^1]);
            }
        }

        names = result;
        return true;
    }

    [LoggerMessage(EventId = 4013, Level = LogLevel.Warning, Message = "無法解析拖放的虛擬檔案清單。")]
    private static partial void LogDescriptorUnparsable(ILogger logger);
}
