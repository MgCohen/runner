using VSA.Contracts.Events;

namespace Listener.Slices.Listen;

// The listener state changed. State: Paused, Connecting, Connected or Error. Reason: the short error reason, or why a
// guard holds the events. Held: a guard holds the events (ListenerGuard), and the user must run or skip them.
public sealed record ListenerStateChanged(string State, string? Reason) : IntegrationEvent {
    public bool Held { get; init; }
}
