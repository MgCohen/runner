using System.Text.Json;
using Handling.Infrastructure;
using Listener.Infrastructure;
using VSA.Domain;
using VSA.Handlers.Requests;

namespace Listener.Slices.ResolveHold;

// Run: the next catch-up runs each held event, with no rate guard. Skip: acks each pending event with no handler.
// Then the listener turns on.
sealed class ResolveHoldHandler(ListenerGuard guard, InboxClient client, HandlerSwitches switches) : RoutedHandler<ResolveHoldRequest, ResolveHoldResponse> {
    const int ConsumeBatch = 500;

    protected override async Task<Result<ResolveHoldResponse>> HandleRequestAsync(ResolveHoldRequest request, CancellationToken ct) {
        var skipped = 0;
        if (request.Run) {
            guard.Run();
        } else {
            skipped = await SkipPendingAsync(ct);
            guard.Clear();
        }
        switches.SetListener(true);
        return new ResolveHoldResponse(switches.Listener, skipped);
    }

    async Task<int> SkipPendingAsync(CancellationToken ct) {
        var ids = new List<long>();
        long after = 0;
        while (true) {
            var page = await client.GetPendingAsync(after, ct);
            ids.AddRange(page.Select(e => e.GetProperty("id").GetInt64()));
            if (page.Count < InboxClient.PageSize) {
                break;
            }
            after = page[^1].GetProperty("id").GetInt64();
        }
        foreach (var chunk in ids.Chunk(ConsumeBatch)) {
            await client.ConsumeAsync(chunk, ct);
        }
        return ids.Count;
    }
}
