using Microsoft.AspNetCore.SignalR;

namespace SapaBisnis.Api.Hubs;

/// <summary>
/// Hub inbox realtime (Blueprint Bab 8, Tahap 1): pesan masuk yang disimpan
/// webhook langsung disiarkan ke semua agent yang online, tanpa refresh.
/// Balas pesan, assign, dan status percakapan dikerjakan di Tahap 2 —
/// hub ini baru menyiarkan "MessageReceived" dan menyediakan grup per percakapan.
/// </summary>
public class InboxHub : Hub
{
    public async Task JoinConversation(Guid conversationId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"conversation-{conversationId}");
    }

    public async Task LeaveConversation(Guid conversationId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"conversation-{conversationId}");
    }
}
