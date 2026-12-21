using System.Reflection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Architecture;

[TestFixture]
public sealed class PackageBoundaryTests {
    private const string CoreAssembly = "CloudyWing.DesktopKit.Core";
    private const string SecurityAssembly = "CloudyWing.DesktopKit.Security";
    private const string UpdatesAssembly = "CloudyWing.DesktopKit.Updates";
    private const string MudBlazorAssembly = "CloudyWing.DesktopKit.MudBlazor";
    private const string UpdatesMudBlazorAssembly = "CloudyWing.DesktopKit.Updates.MudBlazor";
    private const string WpfAssembly = "CloudyWing.DesktopKit.Wpf";
    private const string HostingAssembly = "CloudyWing.DesktopKit.Hosting";
    private const string TestingComponentsAssembly = "CloudyWing.DesktopKit.Testing.Components";
    private const string TestingDesktopAssembly = "CloudyWing.DesktopKit.Testing.Desktop";
    private const string ProtectedDataAssembly = "System.Security.Cryptography.ProtectedData";

    [Test]
    public void CoreAssembly_References_DoNotContainUiFrameworksOrOtherPackages() {
        string[] referenceNames = GetReferenceNames(CoreAssembly);

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Has.None.EqualTo("Velopack"));
            Assert.That(referenceNames, Has.None.EqualTo("MudBlazor"));
            Assert.That(referenceNames, Has.None.StartsWith("Microsoft.AspNetCore"));
            Assert.That(referenceNames, Has.None.EqualTo("PresentationFramework"));
            Assert.That(referenceNames, Has.None.EqualTo("PresentationCore"));
            Assert.That(referenceNames, Has.None.EqualTo("WindowsBase"));
            Assert.That(referenceNames, Has.None.EqualTo(ProtectedDataAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(SecurityAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(UpdatesAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(MudBlazorAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(UpdatesMudBlazorAssembly));
        }
    }

    [Test]
    public void CoreAssembly_References_DoNotContainLoggingImplementationPackages() {
        string[] referenceNames = GetReferenceNames(CoreAssembly);

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Has.None.EqualTo("Microsoft.Extensions.Logging"));
            Assert.That(referenceNames, Has.None.EqualTo("Microsoft.Extensions.Logging.Configuration"));
            Assert.That(referenceNames, Has.None.EqualTo("Microsoft.Extensions.Options"));
        }
    }

    [Test]
    public void SecurityAssembly_References_DoNotContainUiFrameworksOrOtherPackages() {
        string[] referenceNames = GetReferenceNames(SecurityAssembly);

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Has.None.EqualTo("Velopack"));
            Assert.That(referenceNames, Has.None.EqualTo("MudBlazor"));
            Assert.That(referenceNames, Has.None.StartsWith("Microsoft.AspNetCore"));
            Assert.That(referenceNames, Has.None.EqualTo("PresentationFramework"));
            Assert.That(referenceNames, Has.None.EqualTo("PresentationCore"));
            Assert.That(referenceNames, Has.None.EqualTo("WindowsBase"));
            Assert.That(referenceNames, Has.None.EqualTo(CoreAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(UpdatesAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(MudBlazorAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(UpdatesMudBlazorAssembly));
        }
    }

    [Test]
    public void UpdatesAssembly_References_DoNotContainUiFrameworks() {
        string[] referenceNames = GetReferenceNames(UpdatesAssembly);

        Assert.That(referenceNames, Has.None.EqualTo("MudBlazor"));
        Assert.That(referenceNames, Has.None.StartsWith("Microsoft.AspNetCore"));
        Assert.That(referenceNames, Has.None.EqualTo("PresentationFramework"));
        Assert.That(referenceNames, Has.None.EqualTo("PresentationCore"));
        Assert.That(referenceNames, Has.None.EqualTo("WindowsBase"));
        Assert.That(referenceNames, Has.None.EqualTo(MudBlazorAssembly));
    }

    [Test]
    public void UpdatesAssembly_References_DoNotContainSecurity() {
        string[] referenceNames = GetReferenceNames(UpdatesAssembly);

        Assert.That(referenceNames, Has.None.EqualTo(ProtectedDataAssembly));
        Assert.That(referenceNames, Has.None.EqualTo(SecurityAssembly));
    }

    [Test]
    public void MudBlazorAssembly_References_DoNotContainUpdates() {
        string[] referenceNames = GetReferenceNames(MudBlazorAssembly);

        Assert.That(referenceNames, Has.None.EqualTo("Velopack"));
        Assert.That(referenceNames, Has.None.EqualTo(UpdatesAssembly));
    }

    [Test]
    public void MudBlazorAssembly_References_DoNotContainSecurity() {
        string[] referenceNames = GetReferenceNames(MudBlazorAssembly);

        Assert.That(referenceNames, Has.None.EqualTo(ProtectedDataAssembly));
        Assert.That(referenceNames, Has.None.EqualTo(SecurityAssembly));
    }

    [Test]
    public void UpdatesMudBlazorAssembly_References_DoNotContainVelopack() {
        string[] referenceNames = GetReferenceNames(UpdatesMudBlazorAssembly);

        Assert.That(referenceNames, Has.None.EqualTo("Velopack"));
    }

    [TestCase(CoreAssembly)]
    [TestCase(SecurityAssembly)]
    [TestCase(UpdatesAssembly)]
    [TestCase(MudBlazorAssembly)]
    [TestCase(UpdatesMudBlazorAssembly)]
    public void FivePackages_References_DoNotContainWpfOrWebView(string assemblyName) {
        string[] referenceNames = GetReferenceNames(assemblyName);

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Has.None.EqualTo(WpfAssembly));
            Assert.That(referenceNames, Has.None.StartsWith("Microsoft.AspNetCore.Components.WebView"));
            Assert.That(referenceNames, Has.None.StartsWith("Microsoft.Web.WebView2"));
            Assert.That(referenceNames, Has.None.EqualTo("System.Windows.Forms"));
        }
    }

    [Test]
    public void TestingComponentsAssembly_References_DoNotContainTestFrameworks() {
        string[] referenceNames = GetReferenceNames(TestingComponentsAssembly);
        string[] forbiddenPrefixes = ["nunit", "xunit", "Microsoft.VisualStudio.TestPlatform", "MSTest"];

        using (Assert.EnterMultipleScope()) {
            foreach (string prefix in forbiddenPrefixes) {
                Assert.That(referenceNames, Has.None.StartsWith(prefix).IgnoreCase, prefix);
            }

            Assert.That(referenceNames, Has.None.EqualTo(HostingAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(WpfAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(TestingDesktopAssembly));
        }
    }

    [TestCase(CoreAssembly)]
    [TestCase(SecurityAssembly)]
    [TestCase(UpdatesAssembly)]
    [TestCase(MudBlazorAssembly)]
    [TestCase(UpdatesMudBlazorAssembly)]
    public void ExistingPackages_References_DoNotContainHostingOrTestingPackages(string assemblyName) {
        string[] referenceNames = GetReferenceNames(assemblyName);

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Has.None.EqualTo(HostingAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(TestingComponentsAssembly));
            Assert.That(referenceNames, Has.None.EqualTo(TestingDesktopAssembly));
        }
    }

    [Test]
    public void UpdatesAssembly_PublicTypes_DoNotExposeVelopackTypes() {
        Assembly assembly = Assembly.Load(UpdatesAssembly);

        foreach (Type type in assembly.GetExportedTypes()) {
            foreach (MemberInfo member in type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)) {
                if (!IsExposed(member)) {
                    continue;
                }

                foreach (Type usedType in GetSignatureTypes(member)) {
                    Assert.That(usedType.Namespace ?? "", Does.Not.StartWith("Velopack"), $"{type.FullName}.{member.Name}");
                }
            }
        }
    }

    [Test]
    public void CorePublicTypes_DoNotExposeWindowsUiTypes() {
        string[] forbiddenPrefixes = ["System.Windows", "System.Drawing", "Microsoft.Win32"];
        Assembly assembly = Assembly.Load(CoreAssembly);

        foreach (Type type in assembly.GetExportedTypes()) {
            foreach (MemberInfo member in type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)) {
                if (!IsExposed(member)) {
                    continue;
                }

                foreach (Type usedType in GetSignatureTypes(member)) {
                    string typeNamespace = usedType.Namespace ?? "";
                    Assert.That(
                        forbiddenPrefixes.Any(prefix => typeNamespace.StartsWith(prefix, StringComparison.Ordinal)),
                        Is.False,
                        $"{type.FullName}.{member.Name} 的簽章含 {usedType.FullName}"
                    );
                }
            }
        }
    }

    private static string[] GetReferenceNames(string assemblyName) {
        return Assembly.Load(assemblyName)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .ToArray();
    }

    private static bool IsExposed(MemberInfo member) {
        return member switch {
            MethodBase method => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly,
            FieldInfo field => field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly,
            PropertyInfo property => (property.GetMethod?.IsPublic ?? false) || (property.GetMethod?.IsFamily ?? false),
            EventInfo eventInfo => eventInfo.AddMethod?.IsPublic ?? false,
            _ => false
        };
    }

    private static IEnumerable<Type> GetSignatureTypes(MemberInfo member) {
        IEnumerable<Type> types = member switch {
            MethodInfo method => method.GetParameters().Select(parameter => parameter.ParameterType).Append(method.ReturnType),
            ConstructorInfo constructor => constructor.GetParameters().Select(parameter => parameter.ParameterType),
            FieldInfo field => [field.FieldType],
            PropertyInfo property => [property.PropertyType],
            EventInfo eventInfo => eventInfo.EventHandlerType is null ? [] : [eventInfo.EventHandlerType],
            _ => []
        };

        foreach (Type type in types) {
            foreach (Type expanded in Expand(type)) {
                yield return expanded;
            }
        }
    }

    private static IEnumerable<Type> Expand(Type type) {
        yield return type;

        if (type.HasElementType && type.GetElementType() is Type elementType) {
            foreach (Type nested in Expand(elementType)) {
                yield return nested;
            }
        }

        if (type.IsGenericType) {
            foreach (Type argument in type.GetGenericArguments()) {
                foreach (Type nested in Expand(argument)) {
                    yield return nested;
                }
            }
        }
    }
}
