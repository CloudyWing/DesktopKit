using System.Text.RegularExpressions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Architecture;

[TestFixture]
public sealed partial class LoggerEventIdTests {
    [Test]
    public void LoggerMessageEventIds_AcrossSources_AreUnique() {
        string root = FindRepositoryRoot();
        List<(int Id, string Location)> entries = [];
        List<string> missing = [];
        foreach (string file in EnumerateSources(Path.Combine(root, "src"))) {
            string source = File.ReadAllText(file);
            foreach (Match attribute in AttributePattern().Matches(source)) {
                int line = source.AsSpan(0, attribute.Index).Count('\n') + 1;
                string location = $"{Path.GetRelativePath(root, file)}:{line}";
                Match id = EventIdPattern().Match(attribute.Groups["arguments"].Value);
                if (id.Success) {
                    entries.Add((int.Parse(id.Groups["id"].Value), location));
                } else {
                    missing.Add(location);
                }
            }
        }

        string[] duplicates = [.. entries
            .GroupBy(entry => entry.Id)
            .Where(group => group.Count() > 1)
            .OrderBy(group => group.Key)
            .Select(group => $"{group.Key}：{string.Join("、", group.Select(entry => entry.Location))}")
        ];

        using (Assert.EnterMultipleScope()) {
            Assert.That(entries, Is.Not.Empty);
            Assert.That(missing, Is.Empty, "事件編號未明寫：\n" + string.Join('\n', missing));
            Assert.That(duplicates, Is.Empty, "事件編號重複：\n" + string.Join('\n', duplicates));
        }
    }

    // 引數內的字串整段略過，訊息含括號時不會提早結束比對。
    [GeneratedRegex(@"\[\s*LoggerMessage(?:Attribute)?\b\s*(?:\((?<arguments>(?:""(?:\\.|[^""\\])*""|[^"")])*)\))?")]
    private static partial Regex AttributePattern();

    [GeneratedRegex(@"(?:\bEventId\s*=\s*|^\s*(?=\d+\s*,))(?<id>\d+)")]
    private static partial Regex EventIdPattern();

    private static IEnumerable<string> EnumerateSources(string directory) {
        return Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(directory, file)
                .Split(Path.DirectorySeparatorChar)
                .Any(segment => segment is "bin" or "obj")
            );
    }

    private static string FindRepositoryRoot() {
        DirectoryInfo? directory = new(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DesktopKit.slnx"))) {
            directory = directory.Parent;
        }

        Assert.That(directory, Is.Not.Null, "找不到 DesktopKit.slnx。");
        return directory!.FullName;
    }
}
