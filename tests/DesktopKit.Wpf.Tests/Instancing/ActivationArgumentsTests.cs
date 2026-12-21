using System.Text;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class ActivationArgumentsTests {
    [Test]
    public void Limit_Null_ReturnsEmptyNotTruncated() {
        ActivationRequest result = ActivationArguments.Limit(null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Arguments, Is.Empty);
            Assert.That(result.IsTruncated, Is.False);
        }
    }

    [Test]
    public void Limit_WithinLimits_ReturnsAllArgumentsInOrderNotTruncated() {
        ActivationRequest result = ActivationArguments.Limit(["a", "b", "c"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Arguments, Is.EqualTo(new[] { "a", "b", "c" }));
            Assert.That(result.IsTruncated, Is.False);
        }
    }

    [Test]
    public void Limit_ExactlyMaxCount_NotTruncated() {
        string[] arguments = [.. Enumerable.Range(0, 32).Select(i => "a" + i)];

        ActivationRequest result = ActivationArguments.Limit(arguments);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Arguments, Has.Count.EqualTo(32));
            Assert.That(result.IsTruncated, Is.False);
        }
    }

    [Test]
    public void Limit_MaxCountPlusOne_DropsLastAndTruncated() {
        string[] arguments = [.. Enumerable.Range(0, 33).Select(i => "a" + i)];

        ActivationRequest result = ActivationArguments.Limit(arguments);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Arguments, Is.EqualTo(arguments.Take(32)));
            Assert.That(result.IsTruncated, Is.True);
        }
    }

    [Test]
    public void Limit_TotalBytesExactlyMax_NotTruncated() {
        string[] arguments = [new('a', 4096), new('b', 4096)];

        ActivationRequest result = ActivationArguments.Limit(arguments);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Arguments, Has.Count.EqualTo(2));
            Assert.That(result.IsTruncated, Is.False);
        }
    }

    [Test]
    public void Limit_TotalBytesOverMax_DropsCrossingArgumentAndLaterOnesAndTruncated() {
        string[] arguments = [new('a', 4096), new('b', 4096), "c", "d"];

        ActivationRequest result = ActivationArguments.Limit(arguments);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Arguments, Is.EqualTo(arguments.Take(2)));
            Assert.That(result.IsTruncated, Is.True);
        }
    }

    [Test]
    public void Limit_SingleArgumentLargerThanMax_ReturnsEmptyAndTruncated() {
        ActivationRequest result = ActivationArguments.Limit([new string('a', 8193), "small"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Arguments, Is.Empty);
            Assert.That(result.IsTruncated, Is.True);
        }
    }

    [Test]
    public void Limit_MultiByteCharacters_CountsUtf8Bytes() {
        string multiByte = new('中', 2731);

        ActivationRequest result = ActivationArguments.Limit([multiByte]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(Encoding.UTF8.GetByteCount(multiByte), Is.EqualTo(8193));
            Assert.That(result.Arguments, Is.Empty);
            Assert.That(result.IsTruncated, Is.True);
        }
    }

    [Test]
    public void Limit_KeptArguments_AreIdenticalToOriginalsAndNeverCutInside() {
        string first = new string('x', 5000);
        string second = new string('y', 5000);

        ActivationRequest result = ActivationArguments.Limit([first, second]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Arguments, Has.Count.EqualTo(1));
            Assert.That(result.Arguments[0], Is.EqualTo(first));
            Assert.That(result.IsTruncated, Is.True);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Limit_Result_ArgumentsCannotBeModifiedByCastingToList(bool exceedsLimit) {
        string[] arguments = [.. Enumerable.Range(0, exceedsLimit ? 40 : 3).Select(i => "a" + i)];

        ActivationRequest result = ActivationArguments.Limit(arguments);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Arguments, Is.Not.InstanceOf<List<string>>());
            Assert.That(((IList<string>)result.Arguments).IsReadOnly, Is.True);
            Assert.That(() => ((IList<string>)result.Arguments).Add("x"), Throws.InstanceOf<NotSupportedException>());
        }
    }

    [Test]
    public void Limit_NullElement_ThrowsArgumentException() {
        string?[] arguments = ["a", null];

        Assert.Throws<ArgumentException>(() => ActivationArguments.Limit(arguments!));
    }
}
