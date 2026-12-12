using System.Net;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Infrastructure.Persistence;

namespace SapaBisnis.Tests.Integration;

/// <summary>
/// Factory khusus test signature: App Secret dikonfigurasi supaya
/// verifikasi `X-Hub-Signature-256` aktif.
/// </summary>
public class WebhookSignatureWebApplicationFactory : InboxReplyWebApplicationFactory
{
    public const string AppSecret = "test-app-secret-untuk-signature";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WhatsApp:CloudAppSecret"] = AppSecret
            });
        });
    }
}

/// <summary>
/// Test verifikasi signature webhook Cloud Tahap 7: 403 bila signature
/// salah / hilang saat App Secret dikonfigurasi, 200 bila benar, dan
/// 200 (dengan warning) bila App Secret belum dikonfigurasi.
/// </summary>
public class WebhookSignatureTests : IClassFixture<WebhookSignatureWebApplicationFactory>
{
    private readonly WebhookSignatureWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private static int _nomorUrutan = 7000;

    public WebhookSignatureTests(WebhookSignatureWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private (string Payload, string ExternalId) BuatPayload()
    {
        var externalId = "wamid-signature-" + Guid.NewGuid().ToString("N")[..8];
        var phone = "628100000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");
        var payload = $$$"""
            {"object":"whatsapp_business_account","entry":[{"id":"123","changes":[{"field":"messages","value":{
            "messaging_product":"whatsapp",
            "contacts":[{"profile":{"name":"Siti"},"wa_id":"{{{phone}}}"}],
            "messages":[{"from":"{{{phone}}}","id":"{{{externalId}}}","timestamp":"1765200000","type":"text","text":{"body":"Halo"}}]
            }}]}]}
            """;
        return (payload, externalId);
    }

    private static string HitungSignature(string payload, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return "sha256=" + Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    private async Task<HttpResponseMessage> KirimCloudAsync(string payload, string? signature)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/whatsapp/cloud")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        if (signature is not null)
        {
            request.Headers.Add("X-Hub-Signature-256", signature);
        }

        return await _client.SendAsync(request);
    }

    [Fact]
    public async Task TanpaSignature_Should403()
    {
        var (payload, _) = BuatPayload();
        var response = await KirimCloudAsync(payload, null);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SignatureSalah_Should403()
    {
        var (payload, _) = BuatPayload();
        var response = await KirimCloudAsync(payload, "sha256=" + new string('0', 64));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SignatureBenar_Should200DanSimpanPesan()
    {
        var (payload, externalId) = BuatPayload();
        var response = await KirimCloudAsync(payload, HitungSignature(payload, WebhookSignatureWebApplicationFactory.AppSecret));
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var message = await db.Messages.FirstOrDefaultAsync(m => m.ExternalId == externalId);
        message.Should().NotBeNull();
        message!.Body.Should().Be("Halo");
    }

    [Fact]
    public async Task TanpaAppSecret_Should200DenganWarning()
    {
        // Factory umum (CustomWebApplicationFactory) tidak mengisi
        // CloudAppSecret — webhook tetap menerima pesan tanpa signature.
        using var factoryTanpaSecret = new CustomWebApplicationFactory();
        var client = factoryTanpaSecret.CreateClient();
        var (payload, externalId) = BuatPayload();

        var response = await client.PostAsync("/api/webhooks/whatsapp/cloud",
            new StringContent(payload, Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = factoryTanpaSecret.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var message = await db.Messages.FirstOrDefaultAsync(m => m.ExternalId == externalId);
        message.Should().NotBeNull();
    }
}
