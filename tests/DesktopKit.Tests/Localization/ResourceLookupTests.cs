using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Resources;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Localization;

[TestFixture]
public sealed class ResourceLookupTests {
    [Test]
    public void FindString_NeutralLanguageSatelliteMissing_ReturnsNullInsteadOfThrowing() {
        // 以附屬組件作為中性語系後援，卻沒有附屬組件的組件，查詢中性語系時 ResourceManager 會擲出 MissingSatelliteAssemblyException。
        Type source = CreateTypeInAssemblyWithSatelliteNeutralLanguage("en");
        CultureInfo culture = CultureInfo.GetCultureInfo("en");

        string? value = null;

        Assert.DoesNotThrow(() => value = ResourceLookup.FindString(source, culture, "Any.Name"));
        Assert.That(value, Is.Null);
    }

    [Test]
    public void FindString_OtherCultureWithoutResources_ReturnsNull() {
        Type source = CreateTypeInAssemblyWithSatelliteNeutralLanguage("en");
        CultureInfo culture = CultureInfo.GetCultureInfo("fr");

        Assert.That(ResourceLookup.FindString(source, culture, "Any.Name"), Is.Null);
    }

    private static Type CreateTypeInAssemblyWithSatelliteNeutralLanguage(string neutralLanguage) {
        AssemblyBuilder assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("DesktopKit.Tests.Dynamic." + Guid.NewGuid().ToString("N")),
            AssemblyBuilderAccess.Run
        );
        ConstructorInfo constructor = typeof(NeutralResourcesLanguageAttribute)
            .GetConstructor([typeof(string), typeof(UltimateResourceFallbackLocation)])!;
        assembly.SetCustomAttribute(new CustomAttributeBuilder(
            constructor,
            [neutralLanguage, UltimateResourceFallbackLocation.Satellite]
        ));

        ModuleBuilder module = assembly.DefineDynamicModule("Main");
        return module.DefineType("Dynamic.Resources", TypeAttributes.Public | TypeAttributes.Class).CreateType();
    }
}
