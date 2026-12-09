using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Options;

namespace SapaBisnis.Infrastructure.Midtrans;

/// <summary>
/// Client Midtrans Core API via HttpClient "midtrans". Charge QRIS:
/// POST /v2/charge dengan `payment_type: "qris"`, auth Basic memakai
/// Server Key. Respons berisi `transaction_id`, `transaction_status`,
/// dan `actions` — URL gambar QR diambil dari action bernama
/// `generate-qr-code`.
/// </summary>
public class MidtransClient : IMidtransClient
{
    private readonly HttpClient _http;
    private readonly MidtransOptions _options;
    private readonly ILogger<MidtransClient> _logger;

    public MidtransClient(
        IHttpClientFactory httpFactory,
        IOptions<MidtransOptions> options,
        ILogger<MidtransClient> logger)
    {
        _http = httpFactory.CreateClient("midtrans");
        _options = options.Value;
        _logger = logger;
    }

    public async Task<Result<MidtransChargeResult>> CreateQrisChargeAsync(
        string midtransOrderId, decimal grossAmount, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ServerKey) || _options.ServerKey == "CHANGE_ME")
        {
            return Result<MidtransChargeResult>.Failure(new Error(
                "midtrans_not_configured",
                "Midtrans:ServerKey belum diisi. Isi MIDTRANS_SERVER_KEY di .env (lihat .env.example).",
                500));
        }

        var payload = new
        {
            payment_type = "qris",
            transaction_details = new
            {
                order_id = midtransOrderId,
                gross_amount = (long)grossAmount
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "v2/charge");
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes(_options.ServerKey + ":"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Content = JsonContent.Create(payload);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Gagal menghubungi Midtrans untuk order {OrderId}.", midtransOrderId);
            return Result<MidtransChargeResult>.Failure(new Error(
                "midtrans_unreachable", "Tidak bisa menghubungi Midtrans.", 502));
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Midtrans menolak charge QRIS {OrderId}: {Status} {Body}", midtransOrderId, (int)response.StatusCode, body);
            return Result<MidtransChargeResult>.Failure(new Error(
                "midtrans_charge_failed", $"Midtrans menolak pembayaran ({(int)response.StatusCode}).", 502));
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var transactionId = root.GetProperty("transaction_id").GetString() ?? string.Empty;
            var status = root.GetProperty("transaction_status").GetString() ?? string.Empty;
            string? qrCodeUrl = null;
            if (root.TryGetProperty("actions", out var actions))
            {
                foreach (var action in actions.EnumerateArray())
                {
                    if (action.TryGetProperty("name", out var name)
                        && name.GetString() == "generate-qr-code"
                        && action.TryGetProperty("url", out var url))
                    {
                        qrCodeUrl = url.GetString();
                    }
                }
            }

            return Result<MidtransChargeResult>.Success(new MidtransChargeResult(
                transactionId, midtransOrderId, status, qrCodeUrl));
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Respons Midtrans untuk order {OrderId} bukan JSON yang dikenal: {Body}", midtransOrderId, body);
            return Result<MidtransChargeResult>.Failure(new Error(
                "midtrans_bad_response", "Respons Midtrans tidak bisa dibaca.", 502));
        }
    }

    public bool VerifyNotificationSignature(string orderId, string statusCode, string grossAmount, string signatureKey)
    {
        if (string.IsNullOrWhiteSpace(_options.ServerKey) || _options.ServerKey == "CHANGE_ME")
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(signatureKey))
        {
            return false;
        }

        var plain = orderId + statusCode + grossAmount + _options.ServerKey;
        var hash = SHA512.HashData(Encoding.UTF8.GetBytes(plain));
        var expected = Convert.ToHexString(hash).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureKey.Trim().ToLowerInvariant()));
    }
}
