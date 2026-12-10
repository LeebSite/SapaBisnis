using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace SapaBisnis.Api.Hubs;

/// <summary>
/// Hub inbox realtime (Blueprint Bab 8, Tahap 1-2): pesan masuk yang disimpan
/// webhook langsung disiarkan ke semua agent yang online, tanpa refresh.
/// Tahap 2 menambah siaran perubahan inbox:
/// "MessageSent" (balasan agent terkirim), "ConversationAssigned",
/// "ConversationStatusChanged", "ConversationLabelAdded", dan
/// "ConversationNoteAdded". Tahap 3 menambah siaran kontak &amp; pipeline:
/// "ContactChanged", "DealCreated", "DealUpdated", "DealMoved", dan
/// "PipelineStageChanged". Tahap 4 menambah siaran katalog, order &amp;
/// booking: "CatalogItemChanged", "OrderCreated", "OrderUpdated",
/// "BookingCreated", dan "BookingUpdated". Tahap 5 menambah siaran pembayaran:
/// "PaymentCreated" dan "PaymentUpdated" (webhook Midtrans yang membuat order
/// lunas juga menyiarkan "OrderUpdated"). Tahap 6 menambah siaran template,
/// FAQ, dan broadcast: "MessageTemplateChanged", "FaqDocumentChanged",
/// "BroadcastCreated", dan "BroadcastUpdated" — serta siaran AI:
/// "ConversationAiChanged" (saklar AI / handoff manual) dan "AiHandoff"
/// (AI menyerahkan percakapan ke manusia). Hub ini hanya untuk tim yang sudah login —
/// catatan internal tidak boleh sampai ke client anonim.
/// Klien bisa bergabung ke grup per percakapan ("conversation-{id}")
/// lewat JoinConversation/LeaveConversation.
/// </summary>
[Authorize]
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
