using System.Collections;
using System.Globalization;
using System.Resources;
using Microsoft.Extensions.Localization;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 讀取 <typeparamref name="TResource" /> 所在組件的內嵌 resx，並優先採用 <see cref="DesktopKitLocalization" /> 登錄的 App 語系資源。
/// </summary>
/// <typeparam name="TResource">標記型別，其完整名稱即為 resx 的資源基底名稱。</typeparam>
/// <remarks>
/// 每次讀取都以 <see cref="DesktopKitLocalization.UICulture" />（未設定時為 <see cref="CultureInfo.CurrentUICulture" />）為起點，沿文化的父系鏈逐層查詢，較具體的文化優先；
/// 同一文化內 App 資源來源優先於內建資源。不依賴 DI 容器，可用於 DI 建立之前。
/// </remarks>
public sealed class DesktopKitStringLocalizer<TResource> : IStringLocalizer<TResource> {
    /// <summary>
    /// 初始化 <see cref="DesktopKitStringLocalizer{TResource}" /> 類別的新執行個體。
    /// </summary>
    public DesktopKitStringLocalizer() {
    }

    /// <inheritdoc />
    public LocalizedString this[string name] {
        get {
            ArgumentNullException.ThrowIfNull(name);

            foreach (CultureInfo culture in GetCultureChain()) {
                foreach (Type source in EnumerateSources()) {
                    string? value = ResourceLookup.FindString(source, culture, name);
                    if (value is not null) {
                        return new LocalizedString(name, value, resourceNotFound: false, searchedLocation: source.FullName);
                    }
                }
            }

            return new LocalizedString(name, name, resourceNotFound: true);
        }
    }

    /// <inheritdoc />
    public LocalizedString this[string name, params object[] arguments] {
        get {
            ArgumentNullException.ThrowIfNull(arguments);

            LocalizedString localized = this[name];
            string value = string.Format(CultureInfo.CurrentCulture, localized.Value, arguments);
            return new LocalizedString(name, value, localized.ResourceNotFound, localized.SearchedLocation);
        }
    }

    /// <inheritdoc />
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) {
        HashSet<string> names = new(StringComparer.Ordinal);

        foreach (CultureInfo culture in GetCultureChain()) {
            foreach (Type source in EnumerateSources()) {
                ResourceSet? resourceSet = ResourceLookup.GetResourceSet(source, culture);
                if (resourceSet is null) {
                    continue;
                }

                IDictionaryEnumerator enumerator = resourceSet.GetEnumerator();
                while (enumerator.MoveNext()) {
                    if (enumerator.Key is string key && enumerator.Value is string value && names.Add(key)) {
                        yield return new LocalizedString(key, value, resourceNotFound: false, searchedLocation: source.FullName);
                    }
                }
            }

            if (!includeParentCultures) {
                yield break;
            }
        }
    }

    private static IEnumerable<Type> EnumerateSources() {
        foreach (Type source in DesktopKitLocalization.ResourceSources) {
            yield return source;
        }

        yield return typeof(TResource);
    }

    private static List<CultureInfo> GetCultureChain() {
        List<CultureInfo> chain = [];
        CultureInfo culture = DesktopKitLocalization.UICulture ?? CultureInfo.CurrentUICulture;

        while (culture.Name.Length > 0) {
            chain.Add(culture);
            culture = culture.Parent;
        }

        chain.Add(CultureInfo.InvariantCulture);
        return chain;
    }
}
