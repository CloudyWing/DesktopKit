using System.Reflection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Architecture;

[TestFixture]
public sealed class WpfPublicApiBoundaryTests {
    private const string WpfAssembly = "CloudyWing.DesktopKit.Wpf";

    [Test]
    public void WpfAssembly_PublicTypes_DoNotExposeWebView2Types() {
        Assembly assembly = Assembly.Load(WpfAssembly);

        foreach (Type type in assembly.GetExportedTypes()) {
            foreach (Type usedType in GetExposedTypes(type)) {
                Assert.That(IsWebView2(usedType), Is.False, $"{type.FullName} 暴露 {usedType.FullName}");
            }
        }
    }

    [Test]
    public void WpfAssembly_PermissionOptions_UseOnlyWebViewPermissionsType() {
        PropertyInfo? property = typeof(WebViewHostOptions).GetProperty(nameof(WebViewHostOptions.AllowedPermissions));

        Assert.That(property?.PropertyType, Is.EqualTo(typeof(WebViewPermissions)));
    }

    [Test]
    public void WpfAssembly_WindowPlacementSettings_IsNotPublic() {
        Assembly assembly = Assembly.Load(WpfAssembly);

        Assert.That(assembly.GetExportedTypes().Select(type => type.Name), Does.Not.Contain(nameof(WindowPlacementSettings)));
    }

    [Test]
    public void TrayIconService_TryShowBalloonOverloads_HaveNoOptionalParameters() {
        MethodInfo[] overloads = [.. typeof(TrayIconService).GetMethods().Where(method => method.Name == nameof(TrayIconService.TryShowBalloon))];

        using (Assert.EnterMultipleScope()) {
            Assert.That(overloads, Has.Length.EqualTo(3));
            Assert.That(overloads.SelectMany(method => method.GetParameters()).Any(parameter => parameter.IsOptional), Is.False);
        }
    }

    [Test]
    public void StartMinimized_PresentHasSingleOverloadWithOnlyOptionsObjectAsTrailingParameter() {
        MethodInfo[] overloads = [.. typeof(StartMinimized).GetMethods().Where(method => method.Name == nameof(StartMinimized.Present))];
        ParameterInfo[] parameters = [.. overloads.SelectMany(method => method.GetParameters())];

        using (Assert.EnterMultipleScope()) {
            Assert.That(overloads, Has.Length.EqualTo(1));
            Assert.That(parameters.Select(parameter => parameter.Name), Is.EqualTo(new[] { "window", "startMinimized", "options" }));
            Assert.That(parameters.Select(parameter => parameter.ParameterType), Has.None.EqualTo(typeof(TrayIconService)));
            Assert.That(parameters.Select(parameter => parameter.ParameterType), Has.None.EqualTo(typeof(Microsoft.Extensions.Logging.ILogger)));
        }
    }

    [Test]
    public void GetExposedTypes_PublicMemberWithWebView2Type_IsDetected() {
        Assert.That(GetExposedTypes(typeof(ExposesWebView2)).Any(IsWebView2), Is.True);
    }

    [Test]
    public void GetExposedTypes_ProtectedMemberWithWebView2Type_IsDetected() {
        Assert.That(GetExposedTypes(typeof(ProtectedExposesWebView2)).Any(IsWebView2), Is.True);
    }

    [Test]
    public void GetExposedTypes_PrivateMemberWithWebView2Type_IsIgnored() {
        Assert.That(GetExposedTypes(typeof(PrivateOnlyWebView2)).Any(IsWebView2), Is.False);
    }

    private static bool IsWebView2(Type type) {
        return (type.Namespace ?? "").StartsWith("Microsoft.Web.WebView2", StringComparison.Ordinal);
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

        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (MemberInfo member in type.GetMembers(flags)) {
            if (!IsExposed(member)) {
                continue;
            }

            foreach (Type usedType in GetSignatureTypes(member).SelectMany(Expand)) {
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
        return member switch {
            MethodInfo method => method.GetParameters().Select(parameter => parameter.ParameterType).Append(method.ReturnType),
            ConstructorInfo constructor => constructor.GetParameters().Select(parameter => parameter.ParameterType),
            FieldInfo field => [field.FieldType],
            PropertyInfo property => [property.PropertyType],
            EventInfo eventInfo => eventInfo.EventHandlerType is null ? [] : [eventInfo.EventHandlerType],
            _ => []
        };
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

    public sealed class ExposesWebView2 {
        public Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind Kind { get; set; }
    }

    public class ProtectedExposesWebView2 {
        protected Microsoft.Web.WebView2.Core.CoreWebView2PermissionState State { get; set; }
    }

    public sealed class PrivateOnlyWebView2 {
        private readonly Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind kind = Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind.Camera;

        public int Value => (int)kind;
    }
}
