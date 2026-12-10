using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Inbox;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Api.Controllers;

public record ReplyRequest(string Body);
public record AssignRequest(Guid? AgentId);
public record ChangeStatusRequest(string Status);
public record AddLabelRequest(string Label);
public record AddNoteRequest(string Body);
public record ToggleAiRequest(bool AiEnabled);
public record HandoffRequest(string? Reason);

/// <summary>
/// Inbox Tim (Blueprint Bab 4 &amp; 8, Tahap 2): daftar dan detail percakapan,
/// balas pesan, assign agent, ubah status, label, dan catatan internal.
/// Tahap 6 menambah saklar AI per percakapan dan handoff manual ke manusia.
/// Semua endpoint butuh JWT + permission inbox.* (role User/Agent mendapat
/// keempatnya dari seed). Setiap perubahan disiarkan lewat SignalR
/// (hub /hubs/inbox) supaya semua agent yang online melihatnya tanpa refresh.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class InboxController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;

    public InboxController(ISender sender, IHubContext<InboxHub> inbox)
    {
        _sender = sender;
        _inbox = inbox;
    }

    /// <summary>Daftar percakapan, terbaru dulu. Filter opsional: ?status=Open|Pending|Resolved.</summary>
    [HttpGet]
    [Authorize(Policy = "inbox.read")]
    public async Task<IActionResult> List([FromQuery] PaginationParams p, [FromQuery] string? status, CancellationToken ct)
    {
        var result = await _sender.Send(new ListConversationsQuery(p, status), ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error!.StatusCode, result.Error);
    }

    /// <summary>Detail percakapan + riwayat pesan, label, dan catatan internal.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "inbox.read")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetConversationQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>
    /// Balas pesan dari inbox. Pesan dikirim lewat provider WhatsApp aktif,
    /// lalu disimpan sebagai pesan keluar. Bila provider gagal, balasan tidak
    /// disimpan dan error provider (502) dikembalikan.
    /// </summary>
    [HttpPost("{id:guid}/reply")]
    [Authorize(Policy = "inbox.reply")]
    public async Task<IActionResult> Reply(Guid id, [FromBody] ReplyRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new ReplyToConversationCommand(id, request.Body), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("MessageSent", result.Value!.Message, ct);
        if (result.Value.WasReopened)
        {
            var detail = await _sender.Send(new GetConversationQuery(id), ct);
            if (detail.IsSuccess)
            {
                await _inbox.Clients.All.SendAsync("ConversationStatusChanged", detail.Value, ct);
            }
        }

        return Ok(result.Value.Message);
    }

    /// <summary>Assign percakapan ke agent. AgentId null = lepas assign.</summary>
    [HttpPost("{id:guid}/assign")]
    [Authorize(Policy = "inbox.assign")]
    public async Task<IActionResult> Assign(Guid id, [FromBody] AssignRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new AssignConversationCommand(id, request.AgentId), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("ConversationAssigned", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>Ubah status percakapan: "Open", "Pending", atau "Resolved".</summary>
    [HttpPost("{id:guid}/status")]
    [Authorize(Policy = "inbox.manage")]
    public async Task<IActionResult> ChangeStatus(Guid id, [FromBody] ChangeStatusRequest request, CancellationToken ct)
    {
        if (!Enum.TryParse<ConversationStatus>(request.Status, ignoreCase: true, out var status))
        {
            return BadRequest(new { code = "validation", message = "Status tidak dikenal. Isi Open, Pending, atau Resolved." });
        }

        var result = await _sender.Send(new ChangeConversationStatusCommand(id, status), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("ConversationStatusChanged", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>Tambah label ke percakapan, mis. "vip" atau "komplain".</summary>
    [HttpPost("{id:guid}/labels")]
    [Authorize(Policy = "inbox.manage")]
    public async Task<IActionResult> AddLabel(Guid id, [FromBody] AddLabelRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new AddConversationLabelCommand(id, request.Label), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("ConversationLabelAdded",
            new { conversationId = id, label = result.Value }, ct);
        return Ok(result.Value);
    }

    /// <summary>Tambah catatan internal — hanya terlihat di inbox tim, tidak dikirim ke pelanggan.</summary>
    [HttpPost("{id:guid}/notes")]
    [Authorize(Policy = "inbox.manage")]
    public async Task<IActionResult> AddNote(Guid id, [FromBody] AddNoteRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new AddConversationNoteCommand(id, request.Body), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("ConversationNoteAdded",
            new { conversationId = id, note = result.Value }, ct);
        return Ok(result.Value);
    }

    /// <summary>
    /// Nyalakan / matikan AI agent untuk percakapan ini (Tahap 6).
    /// Mematikan AI berarti agent manusia yang menangani; menyalakan lagi
    /// mengembalikan balasan otomatis untuk pesan masuk berikutnya.
    /// </summary>
    [HttpPost("{id:guid}/ai")]
    [Authorize(Policy = "ai.manage")]
    public async Task<IActionResult> ToggleAi(Guid id, [FromBody] ToggleAiRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new ToggleAiConversationCommand(id, request.AiEnabled), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("ConversationAiChanged", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>
    /// Serahkan percakapan ke manusia secara manual (Tahap 6): AI dimatikan,
    /// status jadi Pending, dan catatan internal ditambahkan.
    /// </summary>
    [HttpPost("{id:guid}/handoff")]
    [Authorize(Policy = "ai.manage")]
    public async Task<IActionResult> Handoff(Guid id, [FromBody] HandoffRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new HandoffConversationCommand(id, request.Reason), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("ConversationAiChanged", result.Value, ct);
        await _inbox.Clients.All.SendAsync("AiHandoff",
            new { conversationId = id, reason = request.Reason }, ct);
        return Ok(result.Value);
    }
}
