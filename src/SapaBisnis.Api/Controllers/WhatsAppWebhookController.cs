using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Options;
using SapaBisnis.Application.Features.WhatsApp;

namespace SapaBisnis.Api.Controllers;

/// <summary>
/// Webhook penerima pesan WhatsApp masuk — tanpa autentikasi JWT,
/// karena Meta / Evolution memanggilnya tanpa token pengguna.
/// Keamanan Tahap 1: verifikasi token (GET) + hanya endpoint ini yang anonim.
/// Verifikasi signature (X-Hub-Signature-256) masuk hardening Tahap 7.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/webhooks/whatsapp")]
public class WhatsAppWebhookController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;
    private readonly WhatsAppOptions _options;
    private readonly ILogger<WhatsAppWebhookController> _logger;

    public WhatsAppWebhookController(
        ISender sender,
        IHubContext<InboxHub> inbox,
        IOptions<WhatsAppOptions> options,
        ILogger<WhatsAppWebhookController> logger)
    {
        _sender = sender;
        _inbox = inbox;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Verifikasi webhook Meta: GET dengan hub.mode=subscribe,
    /// hub.verify_token, dan hub.challenge. Token harus sama dengan
    /// WhatsApp:VerifyToken di konfigurasi.
    /// </summary>
    [HttpGet]
    public IActionResult Verify(
        [FromQuery(Name = "hub.mode")] string? mode,
        [FromQuery(Name = "hub.verify_token")] string? verifyToken,
        [FromQuery(Name = "hub.challenge")] string? challenge)
    {
        if (mode == "subscribe"
            && !string.IsNullOrEmpty(_options.VerifyToken)
            && verifyToken == _options.VerifyToken
            && !string.IsNullOrEmpty(challenge))
        {
            return Content(challenge, "text/plain");
        }

        return StatusCode(StatusCodes.Status403Forbidden, new { error = "Token verifikasi webhook tidak cocok." });
    }

    /// <summary>
    /// Pesan masuk dari Meta Cloud API. Selalu mengembalikan 200 bila payload
    /// bisa dibaca — Meta mengirim ulang webhook bila responsnya bukan 2xx,
    /// dan dedupe di handler mencegah pesan ganda.
    /// </summary>
    [HttpPost("cloud")]
    public async Task<IActionResult> CloudWebhook(CancellationToken ct)
    {
        JsonDocument payload;
        try
        {
            payload = await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct);
        }
        catch (JsonException)
        {
            return BadRequest(new { error = "Payload JSON tidak valid." });
        }

        using var _ = payload;
        var received = 0;

        foreach (var entry in payload.RootElement.GetPropertyOrDefault("entry").AsArray())
        {
            foreach (var change in entry.GetPropertyOrDefault("changes").AsArray())
            {
                var value = change.GetPropertyOrDefault("value");
                var senderName = value.GetPropertyOrDefault("contacts").AsArray().FirstOrDefault()
                    .GetPropertyOrDefault("profile").GetPropertyOrDefault("name").GetStringOrNull();

                foreach (var message in value.GetPropertyOrDefault("messages").AsArray())
                {
                    var type = message.GetPropertyOrDefault("type").GetStringOrNull() ?? "text";
                    var body = type == "text"
                        ? message.GetPropertyOrDefault("text").GetPropertyOrDefault("body").GetStringOrNull()
                        : $"[Pesan {type}]";
                    var from = message.GetPropertyOrDefault("from").GetStringOrNull();
                    var externalId = message.GetPropertyOrDefault("id").GetStringOrNull();
                    var timestamp = message.GetPropertyOrDefault("timestamp").GetStringOrNull();

                    if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(body))
                    {
                        continue;
                    }

                    var result = await _sender.Send(new ProcessIncomingWhatsAppMessageCommand(
                        Provider: "cloud",
                        ExternalMessageId: externalId,
                        FromPhoneNumber: from,
                        SenderName: senderName,
                        Body: body,
                        MessageType: type,
                        SentAt: ParseUnixSeconds(timestamp)), ct);

                    if (result.IsSuccess && result.Value is not null)
                    {
                        received++;
                        await _inbox.Clients.All.SendAsync("MessageReceived", result.Value, ct);
                    }
                    else
                    {
                        _logger.LogWarning("Pesan Cloud {ExternalId} gagal disimpan: {Error}", externalId, result.Error?.Message);
                    }
                }
            }
        }

        return Ok(new { received });
    }

    /// <summary>
    /// Pesan masuk dari Evolution API (event messages.upsert).
    /// Pesan dari nomor sendiri (fromMe) diabaikan — itu pesan keluar,
    /// penyimpanannya dikerjakan di Tahap 2 saat ada balasan agent.
    /// </summary>
    [HttpPost("evolution")]
    public async Task<IActionResult> EvolutionWebhook(CancellationToken ct)
    {
        JsonDocument payload;
        try
        {
            payload = await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct);
        }
        catch (JsonException)
        {
            return BadRequest(new { error = "Payload JSON tidak valid." });
        }

        using var _ = payload;
        var root = payload.RootElement;

        if (root.GetPropertyOrDefault("event").GetStringOrNull() != "messages.upsert")
        {
            return Ok(new { received = 0, ignored = true });
        }

        var data = root.GetPropertyOrDefault("data");
        var key = data.GetPropertyOrDefault("key");
        if (key.GetPropertyOrDefault("fromMe").GetBoolOrNull() == true)
        {
            return Ok(new { received = 0, ignored = true });
        }

        var from = key.GetPropertyOrDefault("remoteJid").GetStringOrNull();
        var externalId = key.GetPropertyOrDefault("id").GetStringOrNull();
        var messageNode = data.GetPropertyOrDefault("message");
        var body = messageNode.GetPropertyOrDefault("conversation").GetStringOrNull()
            ?? messageNode.GetPropertyOrDefault("extendedTextMessage").GetPropertyOrDefault("text").GetStringOrNull()
            ?? messageNode.GetPropertyOrDefault("imageMessage").GetPropertyOrDefault("caption").GetStringOrNull()
            ?? messageNode.GetPropertyOrDefault("videoMessage").GetPropertyOrDefault("caption").GetStringOrNull();

        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(body))
        {
            return Ok(new { received = 0, ignored = true });
        }

        var senderName = data.GetPropertyOrDefault("pushName").GetStringOrNull();
        var timestamp = data.GetPropertyOrDefault("messageTimestamp").GetStringOrNull();

        var result = await _sender.Send(new ProcessIncomingWhatsAppMessageCommand(
            Provider: "evolution",
            ExternalMessageId: externalId,
            FromPhoneNumber: from,
            SenderName: senderName,
            Body: body,
            MessageType: "text",
            SentAt: ParseUnixSeconds(timestamp)), ct);

        if (!result.IsSuccess || result.Value is null)
        {
            _logger.LogWarning("Pesan Evolution {ExternalId} gagal disimpan: {Error}", externalId, result.Error?.Message);
            return Ok(new { received = 0 });
        }

        await _inbox.Clients.All.SendAsync("MessageReceived", result.Value, ct);
        return Ok(new { received = 1 });
    }

    private static DateTimeOffset ParseUnixSeconds(string? unixSeconds)
    {
        if (long.TryParse(unixSeconds, out var seconds) && seconds > 0)
        {
            return DateTimeOffset.FromUnixTimeSeconds(seconds);
        }

        return DateTimeOffset.UtcNow;
    }
}

/// <summary>Helper baca JSON webhook yang toleran terhadap field yang hilang.</summary>
internal static class JsonElementExtensions
{
    public static JsonElement GetPropertyOrDefault(this JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out var value))
        {
            return value;
        }

        return default;
    }

    /// <summary>Enumerasi array JSON; mengembalikan kosong bila bukan array.</summary>
    public static IEnumerable<JsonElement> AsArray(this JsonElement element)
    {
        return element.ValueKind == JsonValueKind.Array
            ? element.EnumerateArray()
            : [];
    }

    public static string? GetStringOrNull(this JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            return element.GetString();
        }

        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.GetRawText();
        }

        return null;
    }

    public static bool? GetBoolOrNull(this JsonElement element)
    {
        return element.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? element.GetBoolean()
            : null;
    }
}
