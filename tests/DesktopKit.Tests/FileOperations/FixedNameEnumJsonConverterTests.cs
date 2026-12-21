using System.Text.Json;
using System.Text.Json.Serialization;
using NUnit.Framework;
using CoreConverter = CloudyWing.DesktopKit.Core.FixedNameEnumJsonConverter<CloudyWing.DesktopKit.Tests.FileOperations.FixedNameEnumJsonConverterTests.SampleMode>;
using ThemeConverter = CloudyWing.DesktopKit.MudBlazor.FixedNameEnumJsonConverter<CloudyWing.DesktopKit.Tests.FileOperations.FixedNameEnumJsonConverterTests.SampleMode>;
using UpdatesConverter = CloudyWing.DesktopKit.Updates.FixedNameEnumJsonConverter<CloudyWing.DesktopKit.Tests.FileOperations.FixedNameEnumJsonConverterTests.SampleMode>;

namespace CloudyWing.DesktopKit.Tests.FileOperations;

/// <summary>
/// 驗證各組件內部的固定名稱列舉轉換器：寫出的字串取自明確對照，讀入行為與改動前使用的 <see cref="JsonStringEnumConverter" /> 相同。
/// 三個組件各有一份內容相同的轉換器，這裡以同一組輸入逐一驗證。
/// </summary>
[TestFixture]
public sealed class FixedNameEnumJsonConverterTests {
    public enum SampleMode {
        System,
        Light,
        Dark
    }

    public enum LongMode : long {
        First
    }

    public enum ByteMode : byte {
        First
    }

    private static readonly (SampleMode Value, string Name)[] Map = [
        (SampleMode.System, "System"),
        (SampleMode.Light, "Light"),
        (SampleMode.Dark, "Dark")
    ];

    private static readonly Func<IEnumerable<(SampleMode Value, string Name)>, JsonConverter<SampleMode>>[] Factories = [
        map => new CoreConverter(map),
        map => new ThemeConverter(map),
        map => new UpdatesConverter(map)
    ];

    // 寫成 JSON 的 token，涵蓋大小寫不同的名稱、整數、整數字串、未知名稱與型別不符。
    private static readonly string[] Tokens = [
        "\"Dark\"", "\"dark\"", "\"DARK\"", "\" Dark\"", "\"Dark \"", "\"Light, Dark\"", "\"Light,\"", "\",Light\"", "\"Light,,Dark\"",
        "\"1\"", "\"99\"", "\"-1\"", "\"+1\"", "\"1,Dark\"", "\"\"", "\" \"", "\"Unknown\"", "\"4294967296\"",
        "0", "1", "2", "99", "-1", "2147483647", "2147483648", "1.5", "1e0", "true", "false", "null", "{}", "[]"
    ];

    [TestCaseSource(nameof(Tokens))]
    public void Read_SameInputAsDefaultStringEnumConverter_SameResultOrSameErrorType(string token) {
        string expected = Read(new JsonStringEnumConverter(), token);

        using (Assert.EnterMultipleScope()) {
            foreach (Func<IEnumerable<(SampleMode Value, string Name)>, JsonConverter<SampleMode>> factory in Factories) {
                Assert.That(Read(factory(Map), token), Is.EqualTo(expected), $"{factory(Map).GetType().FullName}，輸入 {token}");
            }
        }
    }

    [TestCase("\"Dark\"", "Dark")]
    [TestCase("\"dark\"", "Dark")]
    [TestCase("\"LIGHT\"", "Light")]
    [TestCase("\" system \"", "System")]
    [TestCase("1", "Light")]
    [TestCase("\"2\"", "Dark")]
    [TestCase("99", "99")]
    [TestCase("\"Unknown\"", "JsonException")]
    [TestCase("true", "JsonException")]
    [TestCase("null", "JsonException")]
    [TestCase("1.5", "JsonException")]
    [TestCase("{}", "JsonException")]
    public void Read_KnownInputs_ProducesExpectedResult(string token, string expected) {
        using (Assert.EnterMultipleScope()) {
            foreach (Func<IEnumerable<(SampleMode Value, string Name)>, JsonConverter<SampleMode>> factory in Factories) {
                Assert.That(Read(factory(Map), token), Is.EqualTo(expected), factory(Map).GetType().FullName);
            }
        }
    }

    [Test]
    public void Write_UsesExplicitNamesNotMemberNames() {
        (SampleMode, string)[] renamed = [(SampleMode.System, "sys"), (SampleMode.Light, "lite"), (SampleMode.Dark, "night")];

        using (Assert.EnterMultipleScope()) {
            foreach (Func<IEnumerable<(SampleMode Value, string Name)>, JsonConverter<SampleMode>> factory in Factories) {
                JsonSerializerOptions options = new() { Converters = { factory(renamed) } };
                Assert.That(JsonSerializer.Serialize(SampleMode.Dark, options), Is.EqualTo("\"night\""));
                Assert.That(JsonSerializer.Deserialize<SampleMode>("\"LITE\"", options), Is.EqualTo(SampleMode.Light));
                Assert.That(() => JsonSerializer.Deserialize<SampleMode>("\"Dark\"", options), Throws.InstanceOf<JsonException>());
            }
        }
    }

    [TestCase(SampleMode.System, "\"System\"")]
    [TestCase(SampleMode.Light, "\"Light\"")]
    [TestCase(SampleMode.Dark, "\"Dark\"")]
    [TestCase((SampleMode)99, "99")]
    [TestCase((SampleMode)(-1), "-1")]
    public void Write_DefinedAndUndefinedValues_SameAsDefaultStringEnumConverter(SampleMode value, string expected) {
        JsonSerializerOptions stock = new() { Converters = { new JsonStringEnumConverter() } };

        using (Assert.EnterMultipleScope()) {
            Assert.That(JsonSerializer.Serialize(value, stock), Is.EqualTo(expected));
            foreach (Func<IEnumerable<(SampleMode Value, string Name)>, JsonConverter<SampleMode>> factory in Factories) {
                JsonSerializerOptions options = new() { Converters = { factory(Map) } };
                Assert.That(JsonSerializer.Serialize(value, options), Is.EqualTo(expected));
            }
        }
    }

    [Test]
    public void Constructor_DuplicateValueOrName_Throws() {
        using (Assert.EnterMultipleScope()) {
            foreach (Func<IEnumerable<(SampleMode Value, string Name)>, JsonConverter<SampleMode>> factory in Factories) {
                Assert.That(() => factory([(SampleMode.System, "A"), (SampleMode.System, "B")]), Throws.InstanceOf<ArgumentException>());
                Assert.That(() => factory([(SampleMode.System, "A"), (SampleMode.Light, "a")]), Throws.InstanceOf<ArgumentException>());
                Assert.That(() => factory([(SampleMode.System, " ")]), Throws.InstanceOf<ArgumentException>());
            }
        }
    }

    [Test]
    public void Constructor_UnderlyingTypeIsNotInt_ThrowsNotSupportedException() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(
                () => new CloudyWing.DesktopKit.Core.FixedNameEnumJsonConverter<LongMode>([(LongMode.First, "First")]),
                Throws.TypeOf<NotSupportedException>().With.Message.Contain("int")
            );
            Assert.That(
                () => new CloudyWing.DesktopKit.MudBlazor.FixedNameEnumJsonConverter<LongMode>([(LongMode.First, "First")]),
                Throws.TypeOf<NotSupportedException>().With.Message.Contain("int")
            );
            Assert.That(
                () => new CloudyWing.DesktopKit.Updates.FixedNameEnumJsonConverter<LongMode>([(LongMode.First, "First")]),
                Throws.TypeOf<NotSupportedException>().With.Message.Contain("int")
            );
            Assert.That(
                () => new CloudyWing.DesktopKit.Core.FixedNameEnumJsonConverter<ByteMode>([(ByteMode.First, "First")]),
                Throws.TypeOf<NotSupportedException>().With.Message.Contain("int")
            );
            Assert.That(
                () => new CloudyWing.DesktopKit.MudBlazor.FixedNameEnumJsonConverter<ByteMode>([(ByteMode.First, "First")]),
                Throws.TypeOf<NotSupportedException>().With.Message.Contain("int")
            );
            Assert.That(
                () => new CloudyWing.DesktopKit.Updates.FixedNameEnumJsonConverter<ByteMode>([(ByteMode.First, "First")]),
                Throws.TypeOf<NotSupportedException>().With.Message.Contain("int")
            );
        }
    }

    private static string Read(JsonConverter converter, string token) {
        JsonSerializerOptions options = new() { Converters = { converter } };
        try {
            SampleMode value = JsonSerializer.Deserialize<SampleMode>(token, options);
            return Enum.IsDefined(value) ? value.ToString() : ((int)value).ToString();
        } catch (JsonException) {
            return nameof(JsonException);
        }
    }
}
