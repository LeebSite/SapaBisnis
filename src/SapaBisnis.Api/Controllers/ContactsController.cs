using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Contacts;

namespace SapaBisnis.Api.Controllers;

public record CreateContactRequest(
    string PhoneNumber,
    string? Name,
    string? Source,
    bool OptInBroadcast,
    IReadOnlyList<string>? Labels);

public record UpdateContactRequest(
    string PhoneNumber,
    string? Name,
    string? Source,
    bool OptInBroadcast,
    IReadOnlyList<string>? Labels);

/// <summary>
/// Kontak (Blueprint Bab 7, Tahap 3): daftar (cari nama/nomor, filter
/// label &amp; opt-in), detail + riwayat chat per kontak, buat, ubah, dan
/// hapus (soft delete). Semua endpoint butuh JWT + permission
/// contacts.* (role User/Agent mendapat keduanya dari seed).
/// Perubahan kontak disiarkan lewat SignalR (hub /hubs/inbox) supaya
/// halaman kontak di semua agent yang online ikut berubah.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ContactsController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;

    public ContactsController(ISender sender, IHubContext<InboxHub> inbox)
    {
        _sender = sender;
        _inbox = inbox;
    }

    /// <summary>Daftar kontak, terbaru dulu. Cari lewat ?search= (nama/nomor), filter ?label= dan ?optInBroadcast=true|false.</summary>
    [HttpGet]
    [Authorize(Policy = "contacts.read")]
    public async Task<IActionResult> List(
        [FromQuery] PaginationParams p,
        [FromQuery] string? label,
        [FromQuery] bool? optInBroadcast,
        CancellationToken ct)
    {
        var result = await _sender.Send(new ListContactsQuery(p, label, optInBroadcast), ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error!.StatusCode, result.Error);
    }

    /// <summary>Detail kontak + riwayat chat per kontak + kartu deal-nya.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "contacts.read")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetContactQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>Buat kontak manual. Nomor duplikat ditolak 409.</summary>
    [HttpPost]
    [Authorize(Policy = "contacts.manage")]
    public async Task<IActionResult> Create([FromBody] CreateContactRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new CreateContactCommand(
            request.PhoneNumber, request.Name, request.Source,
            request.OptInBroadcast, request.Labels), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("ContactChanged", result.Value, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>Ubah kontak. Labels null = label tidak diubah.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "contacts.manage")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateContactRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new UpdateContactCommand(
            id, request.PhoneNumber, request.Name, request.Source,
            request.OptInBroadcast, request.Labels), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("ContactChanged", result.Value, ct);
        return Ok(result.Value);
    }

    /// <summary>Hapus kontak (soft delete, beserta deal dan percakapannya).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "contacts.manage")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new DeleteContactCommand(id), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("ContactChanged", new { contactId = id, deleted = true }, ct);
        return NoContent();
    }
}
