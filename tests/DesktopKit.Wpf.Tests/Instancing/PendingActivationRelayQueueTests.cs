using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class PendingActivationRelayQueueTests {
    [Test]
    public void Request_ArgumentRequestsBeforeAttach_ReplaysEachInOrder() {
        PendingActivationRelay relay = new();
        List<string> received = [];
        relay.Request(WithArguments("a"));
        relay.Request(WithArguments("b"));

        relay.AttachRequestHandler(request => received.Add(request.Arguments[0]));

        Assert.That(received, Is.EqualTo(new[] { "a", "b" }));
    }

    [Test]
    public void Request_EmptyRequestsBeforeAttach_MergesConsecutiveOnes() {
        PendingActivationRelay mergedRelay = new();
        PendingActivationRelay separatedRelay = new();
        int mergedCount = 0;
        List<int> separated = [];
        mergedRelay.Request(ActivationRequest.None);
        mergedRelay.Request(ActivationRequest.None);
        separatedRelay.Request(ActivationRequest.None);
        separatedRelay.Request(WithArguments("a"));
        separatedRelay.Request(ActivationRequest.None);

        mergedRelay.AttachRequestHandler(_ => mergedCount++);
        separatedRelay.AttachRequestHandler(request => separated.Add(request.Arguments.Count));

        using (Assert.EnterMultipleScope()) {
            Assert.That(mergedCount, Is.EqualTo(1));
            Assert.That(separated, Is.EqualTo(new[] { 0, 1, 0 }));
        }
    }

    [Test]
    public void Request_AfterAttach_DeliversImmediatelyWithArguments() {
        PendingActivationRelay relay = new();
        List<ActivationRequest> received = [];
        relay.AttachRequestHandler(received.Add);

        RelayDisposition disposition = relay.Request(WithArguments("a", "b"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(disposition, Is.EqualTo(RelayDisposition.Delivered));
            Assert.That(received, Has.Count.EqualTo(1));
            Assert.That(received[0].Arguments, Is.EqualTo(new[] { "a", "b" }));
        }
    }

    [Test]
    public void Attach_RequestArrivesDuringReplay_IsDeliveredAfterQueuedOnes() {
        PendingActivationRelay relay = new();
        List<string> received = [];
        relay.Request(WithArguments("a"));
        relay.Request(WithArguments("b"));

        relay.AttachRequestHandler(request => {
            received.Add(request.Arguments[0]);
            if (request.Arguments[0] == "a") {
                relay.Request(WithArguments("c"));
            }
        });

        Assert.That(received, Is.EqualTo(new[] { "a", "b", "c" }));
    }

    [Test]
    public void Detach_AfterAttach_QueuesLaterRequestsUntilNextAttach() {
        PendingActivationRelay relay = new();
        int firstCalls = 0;
        List<string> second = [];
        relay.AttachRequestHandler(_ => firstCalls++);
        relay.Detach();

        RelayDisposition disposition = relay.Request(WithArguments("a"));
        relay.AttachRequestHandler(request => second.Add(request.Arguments[0]));

        using (Assert.EnterMultipleScope()) {
            Assert.That(disposition, Is.EqualTo(RelayDisposition.Queued));
            Assert.That(firstCalls, Is.EqualTo(0));
            Assert.That(second, Is.EqualTo(new[] { "a" }));
        }
    }

    [Test]
    public void Request_MoreThanMaxPendingBeforeAttach_DropsOldestAndReturnsDisposition() {
        PendingActivationRelay relay = new();
        List<RelayDisposition> dispositions = [];
        for (int i = 1; i <= 17; i++) {
            dispositions.Add(relay.Request(WithArguments("r" + i)));
        }

        List<string> received = [];
        relay.AttachRequestHandler(request => received.Add(request.Arguments[0]));

        using (Assert.EnterMultipleScope()) {
            Assert.That(dispositions[15], Is.EqualTo(RelayDisposition.Queued));
            Assert.That(dispositions[16], Is.EqualTo(RelayDisposition.QueuedAndDroppedOldest));
            Assert.That(received, Is.EqualTo(Enumerable.Range(2, 16).Select(i => "r" + i)));
        }
    }

    [Test]
    public void Attach_LegacyAction_ReplaysMergedRequestOnce() {
        PendingActivationRelay relay = new();
        int calls = 0;
        relay.Request();
        relay.Request();

        relay.Attach(() => calls++);

        Assert.That(calls, Is.EqualTo(1));
    }

    private static ActivationRequest WithArguments(params string[] arguments) {
        return new ActivationRequest(arguments, false);
    }
}
