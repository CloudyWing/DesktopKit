using System.Reflection;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Notifications;

[TestFixture]
public sealed class UserNotificationTests {
    [Test]
    public void Constructor_TitleAndMessage_SetsDefaultsKindInfoAndNullData() {
        UserNotification notification = new("標題", "內容");

        using (Assert.EnterMultipleScope()) {
            Assert.That(notification.Title, Is.EqualTo("標題"));
            Assert.That(notification.Message, Is.EqualTo("內容"));
            Assert.That(notification.Kind, Is.EqualTo(StatusKind.Info));
            Assert.That(notification.Data, Is.Null);
        }
    }

    [Test]
    public void Initializer_KindAndData_AreStored() {
        UserNotification notification = new("標題", "內容") { Kind = StatusKind.Warning, Data = "account:7" };

        using (Assert.EnterMultipleScope()) {
            Assert.That(notification.Kind, Is.EqualTo(StatusKind.Warning));
            Assert.That(notification.Data, Is.EqualTo("account:7"));
        }
    }

    [TestCase(null, "內容")]
    [TestCase("", "內容")]
    [TestCase("   ", "內容")]
    [TestCase("標題", null)]
    [TestCase("標題", "")]
    [TestCase("標題", "  ")]
    public void Constructor_BlankTitleOrMessage_ThrowsArgumentException(string? title, string? message) {
        Assert.That(() => new UserNotification(title!, message!), Throws.InstanceOf<ArgumentException>());
    }

    [TestCase("account:7")]
    [TestCase(null)]
    public void UserNotificationClickedEventArgs_Data_RoundTrips(string? data) {
        UserNotificationClickedEventArgs args = new(data);

        Assert.That(args.Data, Is.EqualTo(data));
    }

    [Test]
    public void Interface_NoWindowsTypesInSignatures() {
        Type[] types = [typeof(IUserNotificationService), typeof(UserNotification), typeof(UserNotificationClickedEventArgs)];
        List<Type> used = [];
        foreach (Type type in types) {
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)) {
                used.Add(method.ReturnType);
                used.AddRange(method.GetParameters().Select(parameter => parameter.ParameterType));
            }

            foreach (EventInfo item in type.GetEvents(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)) {
                used.Add(item.EventHandlerType!);
            }
        }

        IEnumerable<string> windowsTypes = used
            .SelectMany(type => type.IsGenericType ? type.GetGenericArguments().Append(type) : [type])
            .Select(type => type.Namespace ?? "")
            .Where(ns => ns.StartsWith("System.Windows", StringComparison.Ordinal)
                || ns.StartsWith("Microsoft.Win32", StringComparison.Ordinal));

        Assert.That(windowsTypes, Is.Empty);
    }
}
