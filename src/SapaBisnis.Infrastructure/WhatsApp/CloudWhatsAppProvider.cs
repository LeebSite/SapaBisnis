using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Options;
using SapaBisnis.Application.Common.WhatsApp;

namespace SapaBisnis.Infrastructure.WhatsApp;

/// <summary>
/// Implementasi utama (resmi): Meta WhatsApp Cloud API via Graph API.
/// Dokumentasi: POST /{phone-number-id}/messages dengan Bearer token.
/// </summary>
public class CloudWhatsAppProvider : IWhatsAppProvider
{
    private readonly HttpClient _http;
    private readonly WhatsAppOptions _options;
    private readonly ILogger<CloudWhatsAppProvider> _logger;

    public CloudWhatsAppProvider(
        IHttpClientFactory httpFactory,
        IOptions<WhatsAppOptions> options,
        ILogger<CloudWhatsAppProvider> logger)
    {
        _http = httpFactory.CreateClient("whatsapp-cloud");
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => "cloud";

    public async Task<Result> SendTextMessageAsync(string toPhoneNumber, string body, CancellationToken cancellationToken = default)
    {
        var to = WhatsAppPhone.Normalize(toPhoneNumber);
        if (string.IsNullOrEmpty(to) || string.IsNullOrWhiteSpace(body))
        {
            return Result.Failure(new Error("whatsapp_invalid", "Nomor tujuan dan isi pesan wajib diisi.", 400));
        }

        var payload = new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to,
            type = "text",
            text = new { body }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.CloudPhoneNumberId}/messages");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.CloudToken);
        request.Content = JsonContent.Create(payload);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Gagal menghubungi Meta Cloud API.");
            return Result.Failure(new Error("whatsapp_unreachable", "Tidak bisa menghubungi Meta Cloud API.", 502));
        }

        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogWarning("Meta Cloud API menolak kirim pesan ke {To}: {Status} {Detail}", to, (int)response.StatusCode, detail);
            return Result.Failure(new Error("whatsapp_send_failed", $"Meta Cloud API menolak pesan ({(int)response.StatusCode}).", 502));
        }

        return Result.Success();
    }
}
