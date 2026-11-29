using Handling.Infrastructure;
using Listener.Infrastructure;
using VSA.Domain;
using VSA.Handlers.Requests;

namespace Listener.Slices.SetListener;

// Saves the listener switch. The socket listener connects or closes, and publishes the new state.
// On: the rate guard counts from zero. A start hold stays until the user runs or skips the events.
sealed class SetListenerHandler(HandlerSwitches switches, ListenerGuard guard) : RoutedHandler<SetListenerRequest, SetListenerResponse> {
    protected override Task<Result<SetListenerResponse>> HandleRequestAsync(SetListenerRequest request, CancellationToken ct) {
        if (request.On) {
            guard.Resume();
        }
        switches.SetListener(request.On);
        return Task.FromResult<Result<SetListenerResponse>>(new SetListenerResponse(switches.Listener));
    }
}
