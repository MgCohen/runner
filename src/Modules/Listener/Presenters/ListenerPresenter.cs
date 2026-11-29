using Listener.Slices.GetListenerState;
using Listener.Slices.Listen;
using Listener.Slices.ResolveHold;
using Listener.Slices.SendMockEvent;
using Listener.Slices.SetListener;
using Listener.Slices.SetMockNetwork;
using VSA.Presenters;

namespace Listener.Presenters;

// The listener switch and state, for the header of each page and the tray icon (C1, C6).
public sealed class ListenerPresenter(IBus bus) : Presenter(bus), IPresenterEvent<ListenerStateChanged> {
    public OpState Load { get; } = new();

    public bool On { get; private set; }

    // Paused, Connecting, Connected or Error.
    public string State { get; private set; } = "Paused";

    public string? Reason { get; private set; }

    // A guard holds the events (ListenerGuard). Reason gives why. The user runs or skips them.
    public bool Held { get; private set; }

    public string Consumer { get; private set; } = "";

    public bool Mock { get; private set; }

    public bool Loaded { get; private set; }

    public string Subtitle => State switch {
        "Connected" => $"Connected · {Consumer}",
        "Connecting" => "Connecting…",
        "Error" => $"Error: {Reason}",
        _ => Held ? $"Held: {Reason}" : Mock ? "Paused" : "Offline",
    };

    public Task LoadAsync() => Run(Load, async () => Apply(await Bus.Send(new GetListenerStateRequest())));

    public Task ToggleAsync() => SetAsync(!On);

    // Saves the listener switch: on or off.
    public Task SetAsync(bool on) => Run(Load, async () => {
        On = (await Bus.Send(new SetListenerRequest(on))).On;
    });

    // Runs each held event, with no rate guard, and turns the listener on.
    public Task RunHeldAsync() => Run(Load, async () => Resolve(await Bus.Send(new ResolveHoldRequest(true))));

    // Acks each waiting event with no handler, and turns the listener on.
    public Task SkipHeldAsync() => Run(Load, async () => Resolve(await Bus.Send(new ResolveHoldRequest(false))));

    public Task SendMockAsync(string kind) => Run(Load, () => Bus.Send(new SendMockEventRequest(kind)));

    // Mock mode: sends a custom event to the mock inbox, AgeDays ago, and returns its ID.
    public async Task<long> SendMockEventAsync(string kind, string? source = null, string? type = null, string? action = null, double ageDays = 0) =>
        (await Bus.Send(new SendMockEventRequest(kind, source, type, action, null, null, ageDays))).Id;

    // Mock mode: sends a stored event again, as a duplicate delivery.
    public Task SendAgainAsync(long id) => Bus.Send(new SendMockEventRequest("again", Again: id));

    public Task SetMockNetworkAsync(bool up) => Run(Load, () => Bus.Send(new SetMockNetworkRequest(up)));

    // The event gives the state: Paused means the switch is off.
    public Task OnEventAsync(ListenerStateChanged integrationEvent, CancellationToken ct) {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        State = integrationEvent.State;
        Reason = integrationEvent.Reason;
        Held = integrationEvent.Held;
        On = State != "Paused";
        return Task.CompletedTask;
    }

    void Resolve(ResolveHoldResponse response) {
        On = response.On;
        Held = false;
    }

    void Apply(GetListenerStateResponse state) {
        On = state.On;
        State = state.State;
        Reason = state.Reason;
        Held = state.Held;
        Consumer = state.Consumer;
        Mock = state.Mock;
        Loaded = true;
    }
}
