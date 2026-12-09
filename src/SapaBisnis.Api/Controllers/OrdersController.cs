using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Features.Orders;

namespace SapaBisnis.Api.Controllers;

public record CreateOrderItemRequest(Guid CatalogItemId, int Quantity);
public record CreateOrderRequest(
    Guid ContactId,
    Guid? ConversationId,
    Guid? DealId,
    string? Notes,
    IReadOnlyList<CreateOrderItemRequest> Items);

/// <summary>
/// Order (Blueprint Bab 7, Tahap 4): daftar, detail, buat dari chat,
/// dan batalkan. Total dihitung server dari harga katalog — client
/// tidak bisa memalsukan total. Semua endpoint butuh JWT + permission
/// orders.* (role User/Agent mendapat keduanya dari seed). Perubahan
/// order disiarkan lewat SignalR (hub /hubs/inbox).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;

    public OrdersController(ISender sender, IHubContext<InboxHub> inbox)
    {
        _sender = sender;
        _inbox = inbox;
    }

    /// <summary>Daftar order, terbaru dulu. Filter ?contactId= dan ?status=Created|Paid|Cancelled.</summary>
    [HttpGet]
    [Authorize(Policy = "orders.read")]
    public async Task<IActionResult> List(
        [FromQuery] PaginationParams p,
        [FromQuery] Guid? contactId,
        [FromQuery] string? status,
        CancellationToken ct)
    {
        var result = await _sender.Send(new ListOrdersQuery(p, contactId, status), ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error!.StatusCode, result.Error);
    }

    /// <summary>Detail order beserta item-itemnya.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "orders.read")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetOrderQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>Buat order dari chat. Item habis ditolak 409.</summary>
    [HttpPost]
    [Authorize(Policy = "orders.manage")]
    public async Task<IActionResult> Create([FromBody] CreateOrderRequest request, CancellationToken ct)
    {
        var result = await _sender.Send(new CreateOrderCommand(
            request.ContactId, request.ConversationId, request.DealId,
            request.Notes,
            request.Items.Select(i => new OrderItemRequest(i.CatalogItemId, i.Quantity)).ToList()), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("OrderCreated", result.Value, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>Batalkan order yang masih Created. Order yang sudah Paid tidak bisa dibatalkan.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = "orders.manage")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new CancelOrderCommand(id), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("OrderUpdated", result.Value, ct);
        return Ok(result.Value);
    }
}
