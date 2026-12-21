using System.Collections.Concurrent;
using System.Globalization;
using System.Resources;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 以型別為單位讀取內嵌 resx，並快取 <see cref="ResourceManager" /> 與各文化的資源集合（含查無資源的結果）。
/// </summary>
internal static class ResourceLookup {
    private static readonly ConcurrentDictionary<Type, ResourceManager> Managers = new();
    private static readonly ConcurrentDictionary<(Type Source, string CultureName), ResourceSet?> ResourceSets = new();

    /// <summary>
    /// 只在指定文化本身的資源（不含父文化）中查詢字串。
    /// </summary>
    public static string? FindString(Type source, CultureInfo culture, string name) {
        return GetResourceSet(source, culture)?.GetObject(name) as string;
    }

    public static ResourceSet? GetResourceSet(Type source, CultureInfo culture) {
        return ResourceSets.GetOrAdd((source, culture.Name), key => {
            ResourceManager manager = Managers.GetOrAdd(key.Source, static type => new ResourceManager(type));

            try {
                return manager.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
            } catch (MissingManifestResourceException) {
                // 型別沒有對應的資源清單時視為該來源在此文化沒有資源。
                return null;
            } catch (MissingSatelliteAssemblyException) {
                // 資源以附屬組件作為中性語系的後援，而附屬組件遺失時（例如 App 的發佈輸出漏掉），視為該文化沒有資源，
                // 讓呼叫端退回預設語系，而不是讓例外外洩到畫面。
                return null;
            }
        });
    }
}
