using Microsoft.Extensions.Options;

namespace Listener.Infrastructure;

// The two guards of the listener. They stop a flood of events, for example a backlog after a long time off.
// Start guard: the first catch-up after the app starts finds events that wait. The listener holds them.
// Rate guard: more than RateLimit events in RateWindowSeconds. The listener holds the next event.
// A hold turns the listener off for this run. The held events stay pending at the inbox: nothing is lost.
// The user then runs them (one catch-up with no rate guard) or skips them (ack with no handler).
public sealed class ListenerGuard(IOptionsMonitor<ListenerOptions> options, TimeProvider time) {
    readonly Lock gate = new();
    readonly Queue<DateTimeOffset> passed = new();
    bool startChecked;
    bool runNextCatchUp;

    // The current hold, or null.
    public GuardHold? Hold { get; private set; }

    // True if the events of the first catch-up may run. Count: the events that wait; more: there are more pages.
    public bool CheckStart(int count, bool more) {
        lock (gate) {
            if (startChecked) {
                return true;
            }
            if (count == 0 || !options.CurrentValue.HoldPendingOnStart) {
                startChecked = true;
                Hold = null;
                return true;
            }
            Hold = new GuardHold(GuardKind.Start, $"{count}{(more ? "+" : "")} events waited at start");
            return false;
        }
    }

    // Starts a catch-up. True if the user ran the held events: the rate guard does not apply to this catch-up.
    public bool BeginCatchUp() {
        lock (gate) {
            var run = runNextCatchUp;
            runNextCatchUp = false;
            return run;
        }
    }

    // True if one more event may run now. False: the rate guard holds the listener.
    public bool TryPass(bool unlimited = false) {
        lock (gate) {
            var o = options.CurrentValue;
            var now = time.GetUtcNow();
            var window = TimeSpan.FromSeconds(Math.Max(1, o.RateWindowSeconds));
            while (passed.Count > 0 && now - passed.Peek() >= window) {
                passed.Dequeue();
            }
            if (!unlimited && o.RateLimit > 0 && passed.Count >= o.RateLimit) {
                Hold = new GuardHold(GuardKind.Rate, $"More than {o.RateLimit} events in {Seconds(window)}");
                return false;
            }
            passed.Enqueue(now);
            return true;
        }
    }

    // The user runs the held events: the next catch-up runs them all, with no rate guard.
    public void Run() {
        lock (gate) {
            startChecked = true;
            runNextCatchUp = Hold is not null;
            passed.Clear();
            Hold = null;
        }
    }

    // The user skipped the held events: the guards start again from zero.
    public void Clear() {
        lock (gate) {
            startChecked = true;
            passed.Clear();
            Hold = null;
        }
    }

    // The user turned the listener on with the switch. The rate guard counts from zero. A start hold stays:
    // the next catch-up checks the start guard again, so only Run or Skip ends it.
    public void Resume() {
        lock (gate) {
            passed.Clear();
            if (Hold?.Kind == GuardKind.Rate) {
                Hold = null;
            }
        }
    }

    static string Seconds(TimeSpan window) => window.TotalSeconds % 60 == 0 ? $"{window.TotalMinutes:0} min" : $"{window.TotalSeconds:0} s";
}

public enum GuardKind {
    Start,
    Rate,
}

// Why the listener holds the events. Message: the text for the user.
public sealed record GuardHold(GuardKind Kind, string Message);
