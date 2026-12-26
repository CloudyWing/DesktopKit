using System.Reflection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Architecture;

[TestFixture]
public sealed class WpfPackageBoundaryTests {
    private const string WpfAssembly = "CloudyWing.DesktopKit.Wpf";

    [Test]
    public void WpfAssembly_References_DoNotContainOtherPackagesOrHeavyDependencies() {
        string[] referenceNames = GetReferenceNames();

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Has.None.EqualTo("Velopack"));
            Assert.That(referenceNames, Has.None.EqualTo("MudBlazor"));
            Assert.That(referenceNames, Has.None.EqualTo("System.Security.Cryptography.ProtectedData"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.Security"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.Updates"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.MudBlazor"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.Updates.MudBlazor"));
        }
    }

    [Test]
    public void WpfAssembly_References_ContainStorePackage() {
        Assert.That(GetReferenceNames(), Has.One.EqualTo("CloudyWing.DesktopKit.Store"));
    }

    [Test]
    public void WpfAssembly_References_DoNotContainHostingOrTestingPackages() {
        string[] referenceNames = GetReferenceNames();

        using (Assert.EnterMultipleScope()) {
            Assert.That(referenceNames, Has.None.EqualTo("Microsoft.Extensions.Hosting"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.Hosting"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.Testing.Components"));
            Assert.That(referenceNames, Has.None.EqualTo("CloudyWing.DesktopKit.Testing.Desktop"));
        }
    }

    [Test]
    public void WpfAssembly_PublicTypes_DoNotExposeWinFormsOrDrawingTypes() {
        Assembly assembly = Assembly.Load(WpfAssembly);

        foreach (Type type in assembly.GetExportedTypes()) {
            foreach (Type usedType in GetExposedTypes(type)) {
                string typeNamespace = usedType.Namespace ?? "";
                Assert.That(IsForbidden(typeNamespace), Is.False, $"{type.FullName} 暴露 {usedType.FullName}");
            }
        }
    }

    [Test]
    public void GetExposedTypes_PropertyWithOnlyPublicSetter_IsDetected() {
        Assert.That(GetExposedTypes(typeof(SetterOnlyDrawing)).Any(type => IsForbidden(type.Namespace ?? "")), Is.True);
    }

    [Test]
    public void GetExposedTypes_BaseTypeFromWinForms_IsDetected() {
        Assert.That(GetExposedTypes(typeof(DerivedFromWinForms)).Any(type => IsForbidden(type.Namespace ?? "")), Is.True);
    }

    [Test]
    public void GetExposedTypes_ImplementedInterfaceWithWinFormsArgument_IsDetected() {
        Assert.That(GetExposedTypes(typeof(ImplementsWinFormsInterface)).Any(type => IsForbidden(type.Namespace ?? "")), Is.True);
    }

    [Test]
    public void GetExposedTypes_GenericBaseWithDrawingArgument_IsDetected() {
        Assert.That(GetExposedTypes(typeof(GenericBaseWithDrawing)).Any(type => IsForbidden(type.Namespace ?? "")), Is.True);
    }

    [Test]
    public void GetExposedTypes_PrivateMemberWithWinFormsType_IsIgnored() {
        Assert.That(GetExposedTypes(typeof(PrivateOnlyDrawing)).Any(type => IsForbidden(type.Namespace ?? "")), Is.False);
    }

    private static bool IsForbidden(string typeNamespace) {
        return typeNamespace.StartsWith("System.Windows.Forms", StringComparison.Ordinal)
            || typeNamespace.StartsWith("System.Drawing", StringComparison.Ordinal);
    }

    private static string[] GetReferenceNames() {
        return Assembly.Load(WpfAssembly)
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? "")
            .ToArray();
    }

    private static IEnumerable<Type> GetExposedTypes(Type type) {
        if (type.BaseType is not null) {
            foreach (Type expanded in Expand(type.BaseType)) {
                yield return expanded;
            }
        }

        foreach (Type implemented in type.GetInterfaces()) {
            foreach (Type expanded in Expand(implemented)) {
                yield return expanded;
            }
        }

        foreach (MemberInfo member in type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)) {
            if (!IsExposed(member)) {
                continue;
            }

            foreach (Type usedType in GetSignatureTypes(member)) {
                yield return usedType;
            }
        }
    }

    private static bool IsExposed(MemberInfo member) {
        return member switch {
            MethodBase method => IsExposedMethod(method),
            FieldInfo field => field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly,
            PropertyInfo property => IsExposedMethod(property.GetMethod) || IsExposedMethod(property.SetMethod),
            EventInfo eventInfo => IsExposedMethod(eventInfo.AddMethod),
            _ => false
        };
    }

    private static bool IsExposedMethod(MethodBase? method) {
        return method is not null && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly);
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

    public sealed class SetterOnlyDrawing {
        public System.Drawing.Point Location {
            set { }
        }
    }

    public sealed class DerivedFromWinForms : System.Windows.Forms.Control {
    }

    public sealed class ImplementsWinFormsInterface : IEquatable<System.Drawing.Color> {
        public bool Equals(System.Drawing.Color other) {
            return false;
        }
    }

    public sealed class GenericBaseWithDrawing : List<System.Drawing.Point> {
    }

    public sealed class PrivateOnlyDrawing {
        private readonly System.Drawing.Point location = new(1, 2);

        public int Value => location.X;
    }
}
