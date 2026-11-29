using VSA.Contracts.Requests;

namespace Listener.Slices.ResolveHold;

// The answer of the user to a guard hold. Run: the handlers run each held event. Else: skip them, with an ack and no handler.
public sealed record ResolveHoldRequest(bool Run) : IRequest<ResolveHoldResponse> {
    public static HttpMethod Method => HttpMethod.Post;
    public static string Route => "/api/listener/hold";
}

// Skipped: the events that were acked with no handler.
public sealed record ResolveHoldResponse(bool On, int Skipped) : IResponse;
