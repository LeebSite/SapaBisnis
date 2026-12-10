using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using SapaBisnis.Api.Hubs;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Options;
using SapaBisnis.Application.Features.WhatsApp;

namespace SapaBisnis.Api.Controllers;

/// <summary>
/// Webhook penerima pesan WhatsApp masuk — tanpa autentikasi JWT,
/// karena Meta / Evolution memanggilnya tanpa token pengguna.
/// Keamanan Tahap 1: verifikasi token (GET) + hanya endpoint ini yang anonim.
/// Tahap 7: verifikasi signature `X-Hub-Signature-256` (HMAC-SHA256 atas
/// body mentah dengan Cloud App Secret) pada webhook Cloud — 403 bila
/// signature salah dan App Secret sudah dikonfigurasi.
/// Tahap 6: pesan masuk yang percakapannya masih mode AI langsung
/// diantrekan ke job balasan AI (Hangfire) setelah disimpan.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/webhooks/whatsapp")]
public class WhatsAppWebhookController : ControllerBase
{
    private readonly ISender _sender;
    private readonly IHubContext<InboxHub> _inbox;
    private readonly IBackgroundJobService _jobs;
    private readonly WhatsAppOptions _options;
    private readonly ILogger<WhatsAppWebhookController> _logger;

    public WhatsAppWebhookController(
        ISender sender,
        IHubContext<InboxHub> inbox,
        IBackgroundJobService jobs,
        IOptions<WhatsAppOptions> options,
        ILogger<WhatsAppWebhookController> logger)
    {
        _sender = sender;
        _inbox = inbox;
        _jobs = jobs;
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
    /// dan dedupe di handler mencegah pesan ganda. Bila App Secret sudah
    /// dikonfigurasi, signature webhook diverifikasi dulu (403 bila salah).
    /// </summary>
    [HttpPost("cloud")]
    public async Task<IActionResult> CloudWebhook(CancellationToken ct)
    {
        // Baca body mentah dulu — signature dihitung dari byte body apa adanya,
        // bukan dari JSON yang sudah di-parse ulang.
        byte[] rawBody;
        using (var ms = new MemoryStream())
        {
            await Request.Body.CopyToAsync(ms, ct);
            rawBody = ms.ToArray();
        }

        if (!VerifyCloudSignature(rawBody))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Signature webhook tidak valid." });
        }

        JsonDocument payload;
        try
        {
            payload = JsonDocument.Parse(rawBody);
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
                        // AI lebih dulu (Tahap 6): balasan otomatis diantrekan
                        // sebagai job latar supaya webhook tetap cepat.
                        // Hanya untuk pesan BARU — webhook yang dikirim ulang
                        // Meta (dedupe) tidak boleh memicu balasan kedua.
                        if (result.Value.AiEnabled && result.Value.IsNew)
                        {
                            await _jobs.EnqueueAiReplyAsync(result.Value.ConversationId, result.Value.MessageId, ct);
                        }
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
        // AI lebih dulu (Tahap 6): balasan otomatis diantrekan sebagai job latar.
        // Hanya untuk pesan BARU — duplikat webhook tidak boleh memicu balasan kedua.
        if (result.Value.AiEnabled && result.Value.IsNew)
        {
            await _jobs.EnqueueAiReplyAsync(result.Value.ConversationId, result.Value.MessageId, ct);
        }

        return Ok(new { received = 1 });
    }

    /// <summary>
    /// Verifikasi `X-Hub-Signature-256`: `sha256=` + hex HMAC-SHA256
    /// (App Secret, body mentah). Bila App Secret belum dikonfigurasi,
    /// verifikasi dimatikan dan dicatat warning — webhook tetap menerima
    /// pesan supaya development tidak macet, tapi ini TIDAK aman untuk
    /// produksi (siapa pun bisa memalsukan pesan masuk).
    /// </summary>
    private bool VerifyCloudSignature(byte[] rawBody)
    {
        var appSecret = _options.CloudAppSecret;
        if (string.IsNullOrWhiteSpace(appSecret))
        {
            _logger.LogWarning("CloudAppSecret belum dikonfigurasi — signature webhook Cloud tidak diverifikasi.");
            return true;
        }

        var header = Request.Headers["X-Hub-Signature-256"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(header) || !header.StartsWith("sha256=", StringComparison.Ordinal))
        {
            _logger.LogWarning("Webhook Cloud tanpa header X-Hub-Signature-256 yang valid.");
            return false;
        }

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(appSecret));
        var expected = "sha256=" + Convert.ToHexString(hmac.ComputeHash(rawBody)).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(header));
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
