using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Options;
using SapaBisnis.Application.Common.WhatsApp;

namespace SapaBisnis.Infrastructure.WhatsApp;

/// <summary>
/// Implementasi kedua: Evolution API / WAHA (scan QR, tidak resmi).
/// Dipakai untuk demo dan UMKM kecil sebelum verifikasi bisnis Meta selesai.
/// Peringatan risiko pembatasan nomor ada di docs/PANDUAN_WHATSAPP.md.
/// </summary>
public class EvolutionWhatsAppProvider : IWhatsAppProvider
{
    private readonly HttpClient _http;
    private readonly WhatsAppOptions _options;
    private readonly ILogger<EvolutionWhatsAppProvider> _logger;

    public EvolutionWhatsAppProvider(
        IHttpClientFactory httpFactory,
        IOptions<WhatsAppOptions> options,
        ILogger<EvolutionWhatsAppProvider> logger)
    {
        _http = httpFactory.CreateClient("whatsapp-evolution");
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => "evolution";

    public async Task<Result> SendTextMessageAsync(string toPhoneNumber, string body, CancellationToken cancellationToken = default)
    {
        var to = WhatsAppPhone.Normalize(toPhoneNumber);
        if (string.IsNullOrEmpty(to) || string.IsNullOrWhiteSpace(body))
        {
            return Result.Failure(new Error("whatsapp_invalid", "Nomor tujuan dan isi pesan wajib diisi.", 400));
        }

        var payload = new { number = to, text = body };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"message/sendText/{_options.EvolutionInstance}");
        request.Headers.Add("apikey", _options.EvolutionApiKey);
        request.Content = JsonContent.Create(payload);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Gagal menghubungi Evolution API.");
            return Result.Failure(new Error("whatsapp_unreachable", "Tidak bisa menghubungi Evolution API.", 502));
        }

        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogWarning("Evolution API menolak kirim pesan ke {To}: {Status} {Detail}", to, (int)response.StatusCode, detail);
            return Result.Failure(new Error("whatsapp_send_failed", $"Evolution API menolak pesan ({(int)response.StatusCode}).", 502));
        }

        return Result.Success();
    }
}
