using Handling.Domain;
using Listener.Slices.GetListenerState;
using Listener.Slices.ResolveHold;
using Listener.Slices.SetListener;

namespace App.Tests;

// The listener guards (ListenerGuard): the start guard holds the events that wait at start, and the rate guard holds
// the events above the limit. A held event stays pending at the inbox until the user runs or skips it.
public sealed class GuardTests {
    static async Task<GetListenerStateResponse> State(TestApp app) => await app.Bus.Send(new GetListenerStateRequest());

    static async Task UntilHeld(TestApp app, string reason) {
        GetListenerStateResponse? last = null;
        await TestApp.Until(() => {
            last = State(app).GetAwaiter().GetResult();
            return last is { Held: true, State: "Paused" } && last.Reason == reason;
        }, $"held: {reason}, last {last?.State} {last?.Reason} held={last?.Held}");
    }

    static async Task UntilConnected(TestApp app) =>
        await TestApp.Until(() => State(app).GetAwaiter().GetResult().State == "Connected", "connected");

    // Starts paused with the guards on, sends the events, then turns the listener on: the first catch-up after the start.
    static async Task<(TestApp App, long[] Ids)> StartWithWaitingEvents(int count) {
        var app = await TestApp.StartAsync(paused: true, guards: true);
        var ids = Enumerable.Range(0, count).Select(_ => app.Send("echo")).ToArray();
        await app.Bus.Send(new SetListenerRequest(true));
        return (app, ids);
    }

    [Test]
    public async Task The_start_guard_holds_waiting_events_and_nothing_runs() {
        var (app, ids) = await StartWithWaitingEvents(3);
        await using var _ = app;

        await UntilHeld(app, "3 events waited at start");
        await Task.Delay(300);

        Assert.That(ids.Select(app.Store.StatusOf), Has.All.Null, "A held event is not stored.");
        Assert.That(app.Inbox.Consumed, Is.Empty, "A held event stays pending at the inbox.");
        Assert.That((await State(app)).On, Is.False);
    }

    [Test]
    public async Task Run_runs_each_held_event_with_no_rate_limit() {
        var (app, ids) = await StartWithWaitingEvents(15);
        await using var _ = app;
        await UntilHeld(app, "15 events waited at start");

        var response = await app.Bus.Send(new ResolveHoldRequest(true));

        Assert.That(response.On, Is.True);
        foreach (var id in ids) {
            await app.UntilAcked(id);
            Assert.That(app.Store.StatusOf(id), Is.EqualTo(EventStatus.Done));
        }
        Assert.That((await State(app)).Held, Is.False, "15 events are more than the limit of 10, but Run has no limit.");
    }

    [Test]
    public async Task Skip_acks_each_held_event_and_no_handler_runs() {
        var (app, ids) = await StartWithWaitingEvents(3);
        await using var _ = app;
        await UntilHeld(app, "3 events waited at start");

        var response = await app.Bus.Send(new ResolveHoldRequest(false));
        await UntilConnected(app);
        await Task.Delay(300);

        Assert.That(response.Skipped, Is.EqualTo(3));
        Assert.That(app.Inbox.Consumed, Is.SupersetOf(ids));
        Assert.That(ids.Select(app.Store.StatusOf), Has.All.Null, "A skipped event is not stored and no handler runs.");
        Assert.That(app.Mocks.Order, Is.Empty);
    }

    [Test]
    public async Task The_switch_does_not_end_a_start_hold() {
        var (app, _) = await StartWithWaitingEvents(2);
        await using var __ = app;
        await UntilHeld(app, "2 events waited at start");

        await app.Bus.Send(new SetListenerRequest(true));

        await UntilHeld(app, "2 events waited at start");
        Assert.That(app.Mocks.Order, Is.Empty);
    }

    [Test]
    public async Task With_no_waiting_event_at_start_there_is_no_hold() {
        await using var app = await TestApp.StartAsync(guards: true);
        await UntilConnected(app);

        var id = app.Send("echo");

        await app.UntilAcked(id);
        Assert.That((await State(app)).Held, Is.False);
    }

    [Test]
    public async Task The_rate_guard_holds_the_events_above_the_limit() {
        await using var app = await TestApp.StartAsync(guards: true, rateLimit: 3);
        await UntilConnected(app);

        var ids = Enumerable.Range(0, 5).Select(_ => app.Send("echo")).ToArray();

        await UntilHeld(app, "More than 3 events in 1 min");
        // The first 3 events passed and are stored. While the listener is off, the handler lanes and the acks wait.
        foreach (var id in ids[..3]) {
            await TestApp.Until(() => app.Store.Get(id) is not null, $"event {id} stored");
        }
        await Task.Delay(300);
        Assert.That(ids[3..].Select(app.Store.StatusOf), Has.All.Null, "The events above the limit wait at the inbox.");

        await app.Bus.Send(new ResolveHoldRequest(true));

        foreach (var id in ids) {
            await app.UntilAcked(id);
        }
    }

    [Test]
    public async Task The_rate_guard_counts_only_the_events_in_the_window() {
        await using var app = await TestApp.StartAsync(guards: true, rateLimit: 3, rateWindowSeconds: 1);
        await UntilConnected(app);

        long[] first = [app.Send("echo"), app.Send("echo"), app.Send("echo")];
        foreach (var id in first) {
            await app.UntilAcked(id);
        }
        await Task.Delay(1200);
        long[] second = [app.Send("echo"), app.Send("echo"), app.Send("echo")];

        foreach (var id in second) {
            await app.UntilAcked(id);
        }
        Assert.That((await State(app)).Held, Is.False);
    }
}
