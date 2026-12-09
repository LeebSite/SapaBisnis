using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Features.Payments;

namespace SapaBisnis.Api.Controllers;

/// <summary>
/// Pembayaran QRIS (Blueprint Bab 7, Tahap 5): buat charge QRIS untuk
/// satu order, baca riwayat pembayaran per order, dan detail satu
/// pembayaran. Semua endpoint butuh JWT + permission payments.*
/// (role User/Agent mendapat keduanya dari seed). Pembayaran baru
/// disiarkan lewat SignalR (hub /hubs/inbox).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PaymentsController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;

    public PaymentsController(ISender sender, IHubContext<InboxHub> inbox)
    {
        _sender = sender;
        _inbox = inbox;
    }

    /// <summary>
    /// Buat pembayaran QRIS untuk satu order. Mengembalikan URL gambar QR
    /// yang ditampilkan ke pelanggan. Order yang sudah lunas atau
    /// dibatalkan ditolak; bila sudah ada pembayaran pending, pembayaran
    /// itu yang dikembalikan.
    /// </summary>
    [HttpPost("orders/{orderId:guid}/qris")]
    [Authorize(Policy = "payments.manage")]
    public async Task<IActionResult> CreateQris(Guid orderId, CancellationToken ct)
    {
        var result = await _sender.Send(new CreateQrisPaymentCommand(orderId), ct);
        if (!result.IsSuccess)
        {
            return StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
        }

        await _inbox.Clients.All.SendAsync("PaymentCreated", result.Value, ct);
        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>Riwayat pembayaran satu order, terbaru dulu.</summary>
    [HttpGet("orders/{orderId:guid}")]
    [Authorize(Policy = "payments.read")]
    public async Task<IActionResult> ListForOrder(Guid orderId, CancellationToken ct)
    {
        var result = await _sender.Send(new GetPaymentsForOrderQuery(orderId), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }

    /// <summary>Detail satu pembayaran.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "payments.read")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetPaymentQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : StatusCode(result.Error!.StatusCode, new { result.Error.Code, result.Error.Message });
    }
}
