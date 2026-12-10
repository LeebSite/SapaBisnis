using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Broadcasts;

namespace SapaBisnis.Api.Controllers;

public record CreateBroadcastRequest(Guid MessageTemplateId, string? TargetLabel);

/// <summary>
/// Broadcast (Blueprint Bab 4 &amp; 7, Tahap 6): daftar broadcast, detail +
/// status kirim per kontak, buat dari template aktif, kirim, dan batalkan
/// draft. Semua endpoint butuh JWT + permission broadcasts.* (membuat,
/// mengirim, dan membatalkan hanya Admin; Agent boleh membaca).
/// Pengiriman berjalan lewat antrean Hangfire — endpoint /send hanya
/// mengantrekan, bukan menunggu seluruh pesan terkirim.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BroadcastsController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;

    public BroadcastsController(ISender sender, IHubContext<InboxHub> inbox)
    {
        _sender = sender;
        _inbox = inbox;
    }

    /// <summary>Daftar broadcast, terbaru dulu. Filter opsional: ?status=Draft|Sending|Completed|Cancelled.</summary>
    [HttpGet]
    [Authorize(Policy = "broadcasts.read")]
    public async Task<IActionResult> List(
        [FromQuery] PaginationParams p,
        [FromQuery] string? status,
        CancellationToken ct)
    {
        var result = await _sender.Send(new ListBroadcastsQuery(p, status), ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error!.StatusCode, result.Error);
    }

    /// <summary>Detail broadcast + status kirim per kontak.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "broadcasts.read")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetBroadcastQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>
    /// Buat broadcast draft dari satu template aktif. Target = kontak
    /// opt-in, boleh disaring per label kontak. Belum mengirim apa-apa.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = "broadcasts.manage")]
    public async Task<IActionResult> Create([FromBody] CreateBroadcastRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new CreateBroadcastCommand(
            request.MessageTemplateId, request.TargetLabel), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("BroadcastCreated", result.Value, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>
    /// Mulai kirim broadcast draft lewat antrean Hangfire. Pesan dikirim
    /// satu per satu dengan jeda sesuai Broadcast:MessagesPerMinute.
    /// </summary>
    [HttpPost("{id:guid}/send")]
    [Authorize(Policy = "broadcasts.manage")]
    public async Task<IActionResult> Send(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new SendBroadcastCommand(id), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("BroadcastUpdated", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>Batalkan broadcast draft.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = "broadcasts.manage")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new CancelBroadcastCommand(id), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("BroadcastUpdated", result.Value, ct);
        return Ok(result.Value);
    }
}
