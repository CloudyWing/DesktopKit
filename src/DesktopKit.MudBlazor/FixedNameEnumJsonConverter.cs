using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 以明確的「列舉值對固定字串」對照讀寫列舉的 JSON 轉換器。檔案中的字串不由成員名稱、<c>ToString</c> 或反射取得，
/// 因此成員被混淆工具改名也不會改變檔案格式。公開的列舉不加序列化屬性，名稱只固定在 DesktopKit 自己的序列化選項。
/// </summary>
/// <remarks>
/// 讀取行為與預設的 <see cref="JsonStringEnumConverter" /> 相同：名稱不分大小寫並忽略前後空白，接受以逗號分隔的多個名稱
/// （取聯集）、整數值與整數字串（含未定義的值），無法辨識或型別不符時擲出 <see cref="JsonException" />。
/// 寫出時對照中有的值寫成固定字串，沒有的值寫成整數。
/// </remarks>
/// <typeparam name="TEnum">列舉型別，底層型別須為 <see cref="int" />；其他底層型別（如 <see cref="long" />、<see cref="byte" />）在建構時擲出 <see cref="NotSupportedException" />。</typeparam>
internal sealed class FixedNameEnumJsonConverter<TEnum> : JsonConverter<TEnum> where TEnum : struct, Enum {
    private readonly Dictionary<TEnum, string> namesByValue = [];
    private readonly Dictionary<string, TEnum> valuesByName = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 以指定的對照建立轉換器。
    /// </summary>
    /// <param name="map">列舉值與固定字串的對照，值與名稱（不分大小寫）都不可重複。</param>
    /// <exception cref="NotSupportedException"><typeparamref name="TEnum" /> 的底層型別不是 <see cref="int" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="map" /> 含有重複的值或名稱，或名稱為空白。</exception>
    public FixedNameEnumJsonConverter(IEnumerable<(TEnum Value, string Name)> map) {
        ArgumentNullException.ThrowIfNull(map);

        if (Enum.GetUnderlyingType(typeof(TEnum)) != typeof(int)) {
            throw new NotSupportedException($"{typeof(TEnum).Name} 的底層型別為 {Enum.GetUnderlyingType(typeof(TEnum)).Name}，只支援底層型別為 int 的列舉。");
        }

        foreach ((TEnum value, string name) in map) {
            ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(map));
            if (!namesByValue.TryAdd(value, name) || !valuesByName.TryAdd(name, value)) {
                throw new ArgumentException($"對照含有重複的值或名稱：{name}。", nameof(map));
            }
        }
    }

    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) {
        switch (reader.TokenType) {
            case JsonTokenType.String when TryParse(reader.GetString(), out TEnum value):
                return value;
            case JsonTokenType.Number when reader.TryGetInt32(out int number):
                return FromNumber(number);
            default:
                throw new JsonException($"JSON 值無法轉換為 {typeof(TEnum).Name}。");
        }
    }

    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) {
        if (namesByValue.TryGetValue(value, out string? name)) {
            writer.WriteStringValue(name);
        } else {
            writer.WriteNumberValue(Convert.ToInt32(value, CultureInfo.InvariantCulture));
        }
    }

    private bool TryParse(string? text, out TEnum value) {
        value = default;
        string trimmed = text?.Trim() ?? "";
        if (trimmed.Length == 0) {
            return false;
        }

        // 以數字開頭時整串當成整數，不與名稱混用。
        if (char.IsAsciiDigit(trimmed[0]) || trimmed[0] is '-' or '+') {
            if (!int.TryParse(trimmed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number)) {
                return false;
            }

            value = FromNumber(number);
            return true;
        }

        // 結尾可有一個多餘的逗號。
        if (trimmed[^1] == ',') {
            trimmed = trimmed[..^1];
        }

        int combined = 0;
        foreach (string part in trimmed.Split(',')) {
            if (!valuesByName.TryGetValue(part.Trim(), out TEnum named)) {
                return false;
            }

            combined |= Convert.ToInt32(named, CultureInfo.InvariantCulture);
        }

        value = FromNumber(combined);
        return true;
    }

    private static TEnum FromNumber(int number) {
        return (TEnum)Enum.ToObject(typeof(TEnum), number);
    }
}
