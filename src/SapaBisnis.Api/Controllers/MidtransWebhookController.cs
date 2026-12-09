using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Features.Orders;
using SapaBisnis.Application.Features.Payments;
using SapaBisnis.Domain.Entities;

namespace SapaBisnis.Api.Controllers;

/// <summary>
/// Webhook notifikasi Midtrans — tanpa autentikasi JWT, karena Midtrans
/// memanggilnya tanpa token pengguna. Keamanannya adalah verifikasi
/// `signature_key` (SHA512) di handler: notifikasi dengan signature
/// tidak valid ditolak 401 dan tidak mengubah apa pun.
/// Selalu mengembalikan 200 bila payload bisa dibaca dan signature
/// valid — Midtrans mengirim ulang webhook bila responsnya bukan 2xx,
/// dan handler bersifat idempotent sehingga notifikasi ganda aman.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/webhooks/midtrans")]
public class MidtransWebhookController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;
    private readonly ILogger<MidtransWebhookController> _logger;

    public MidtransWebhookController(
        ISender sender,
        IHubContext<InboxHub> inbox,
        ILogger<MidtransWebhookController> logger)
    {
        _sender = sender;
        _inbox = inbox;
        _logger = logger;
    }

    /// <summary>
    /// Terima notifikasi pembayaran dari Midtrans (POST JSON).
    /// Field yang dipakai: order_id, transaction_id,
    /// transaction_status, status_code, gross_amount, signature_key.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Receive(CancellationToken ct)
    {
        JsonDocument doc;
        try
        {
            doc = await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct);
        }
        catch (JsonException)
        {
            return BadRequest(new { error = "Body webhook bukan JSON yang valid." });
        }

        using (doc)
        {
            var root = doc.RootElement;
            string? Get(string name) =>
                root.TryGetProperty(name, out var v) ? v.GetString() : null;

            var orderId = Get("order_id");
            var transactionStatus = Get("transaction_status");
            var statusCode = Get("status_code");
            var grossAmount = Get("gross_amount");

            if (string.IsNullOrWhiteSpace(orderId)
                || string.IsNullOrWhiteSpace(transactionStatus)
                || string.IsNullOrWhiteSpace(statusCode)
                || string.IsNullOrWhiteSpace(grossAmount))
            {
                return BadRequest(new { error = "Field order_id, transaction_status, status_code, dan gross_amount wajib ada." });
            }

            var result = await _sender.Send(new ProcessMidtransNotificationCommand(
                orderId,
                Get("transaction_id"),
                transactionStatus,
                statusCode,
                grossAmount,
                Get("signature_key") ?? string.Empty), ct);

            if (!result.IsSuccess)
            {
                // Signature tidak valid = masalah konfigurasi (Server Key
                // salah) — kembalikan 401 supaya ketahuan, bukan 200.
                if (result.Error!.StatusCode == StatusCodes.Status401Unauthorized)
                {
                    _logger.LogWarning("Webhook Midtrans ditolak: signature tidak valid untuk order {OrderId}.", orderId);
                    return StatusCode(StatusCodes.Status401Unauthorized, new { result.Error.Code, result.Error.Message });
                }

                // Order tidak dikenal: tidak ada yang bisa diperbaiki
                // dengan retry, jadi kembalikan 200 supaya Midtrans
                // berhenti mengirim ulang — dan catat di log.
                _logger.LogWarning("Webhook Midtrans untuk order {OrderId} tidak dikenal: {Message}.", orderId, result.Error.Message);
                return Ok(new { received = true, error = result.Error.Message });
            }

            await _inbox.Clients.All.SendAsync("PaymentUpdated", result.Value, ct);

            if (transactionStatus is PaymentStatuses.Settlement or PaymentStatuses.Capture)
            {
                var order = await _sender.Send(new GetOrderQuery(result.Value!.OrderId), ct);
                if (order.IsSuccess)
                {
                    await _inbox.Clients.All.SendAsync("OrderUpdated", order.Value, ct);
                }
            }

            return Ok(new { received = true, status = result.Value!.Status });
        }
    }
}
