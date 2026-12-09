using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Bookings;

namespace SapaBisnis.Api.Controllers;

public record CreateBookingRequest(
    Guid ContactId,
    Guid? CatalogItemId,
    string Resource,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    string? Notes,
    Guid? OrderId);

/// <summary>
/// Booking slot (Blueprint Bab 7, Tahap 4): daftar, detail, buat, dan
/// batalkan. Slot yang bentrok dengan booking aktif lain ditolak 409.
/// Semua endpoint butuh JWT + permission bookings.* (role User/Agent
/// mendapat keduanya dari seed). Perubahan booking disiarkan lewat
/// SignalR (hub /hubs/inbox).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BookingsController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;

    public BookingsController(ISender sender, IHubContext<InboxHub> inbox)
    {
        _sender = sender;
        _inbox = inbox;
    }

    /// <summary>Daftar booking, urut waktu mulai. Filter ?contactId=, ?resource=, ?status=Booked|Paid|Cancelled, dan ?date=yyyy-MM-dd.</summary>
    [HttpGet]
    [Authorize(Policy = "bookings.read")]
    public async Task<IActionResult> List(
        [FromQuery] PaginationParams p,
        [FromQuery] Guid? contactId,
        [FromQuery] string? resource,
        [FromQuery] string? status,
        [FromQuery] DateOnly? date,
        CancellationToken ct)
    {
        var result = await _sender.Send(new ListBookingsQuery(p, contactId, resource, status, date), ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error!.StatusCode, result.Error);
    }

    /// <summary>Detail satu booking.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "bookings.read")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetBookingQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>Buat slot booking. Slot bentrok ditolak 409.</summary>
    [HttpPost]
    [Authorize(Policy = "bookings.manage")]
    public async Task<IActionResult> Create([FromBody] CreateBookingRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new CreateBookingCommand(
            request.ContactId, request.CatalogItemId, request.Resource,
            request.StartAt, request.EndAt, request.Notes, request.OrderId), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("BookingCreated", result.Value, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>Batalkan booking yang masih Booked. Booking yang sudah Paid tidak bisa dibatalkan.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = "bookings.manage")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new CancelBookingCommand(id), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("BookingUpdated", result.Value, ct);
        return Ok(result.Value);
    }
}
