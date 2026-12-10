using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Interfaces;

namespace SapaBisnis.Api.Services;

/// <summary>
/// Siaran realtime ke inbox tim lewat hub SignalR (`/hubs/inbox`).
/// Dipakai job latar (mis. balasan AI) yang tidak punya akses langsung
/// ke controller.
/// </summary>
public class SignalRInboxNotifier : IInboxNotifier
{
    private readonly IHubContext<InboxHub> _hub;

    public SignalRInboxNotifier(IHubContext<InboxHub> hub)
    {
        _hub = hub;
    }

    public Task BroadcastAsync(string eventName, object? payload, CancellationToken cancellationToken = default)
        => _hub.Clients.All.SendAsync(eventName, payload, cancellationToken);
}
