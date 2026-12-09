using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Options;
using SapaBisnis.Application.Common.Permissions;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Tests.Integration;

/// <summary>
/// Midtrans palsu untuk test: charge QRIS selalu berhasil dan
/// mengembalikan URL QR contoh, tanpa menghubungi Midtrans.
/// Verifikasi signature memakai rumus yang sama dengan client asli
/// (SHA512 order_id + status_code + gross_amount + ServerKey).
/// </summary>
internal sealed class FakeMidtransClient : IMidtransClient
{
    private readonly string _serverKey;

    public FakeMidtransClient(string serverKey)
    {
        _serverKey = serverKey;
    }

    public Task<Result<MidtransChargeResult>> CreateQrisChargeAsync(
        string midtransOrderId, decimal grossAmount, CancellationToken cancellationToken = default)
    {
        var result = new MidtransChargeResult(
            "fake-tx-" + midtransOrderId,
            midtransOrderId,
            "pending",
            "https://example.test/qris/" + midtransOrderId + ".png");
        return Task.FromResult(Result<MidtransChargeResult>.Success(result));
    }

    public bool VerifyNotificationSignature(string orderId, string statusCode, string grossAmount, string signatureKey)
    {
        var plain = orderId + statusCode + grossAmount + _serverKey;
        var hash = SHA512.HashData(Encoding.UTF8.GetBytes(plain));
        var expected = Convert.ToHexString(hash).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureKey.Trim().ToLowerInvariant()));
    }
}

/// <summary>
/// Factory test Tahap 5: Server Key Midtrans test + client Midtrans
/// diganti yang palsu, supaya test tidak menghubungi Midtrans.
/// </summary>
public class MidtransTestFactory : CustomWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Midtrans:ServerKey"] = "test-server-key",
                ["Midtrans:ClientKey"] = "test-client-key",
                ["Midtrans:IsProduction"] = "false"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IMidtransClient>();
            services.AddSingleton<IMidtransClient>(sp =>
                new FakeMidtransClient(
                    sp.GetRequiredService<IOptions<MidtransOptions>>().Value.ServerKey));
        });
    }
}

/// <summary>
/// Test endpoint Pembayaran QRIS Tahap 5 (tanpa database nyata dan
/// tanpa Midtrans asli): buat charge QRIS (201 + URL QR), charge kedua
/// mengembalikan pembayaran pending yang sama, webhook settlement
/// melunasi order + booking + memindah kartu deal ke tahap Lunas,
/// webhook dengan signature salah ditolak 401, webhook untuk order
/// tidak dikenal mengembalikan 200 dengan error, dan order yang sudah
/// lunas tidak bisa dibuatkan pembayaran baru (409).
/// </summary>
public class MidtransPaymentsTests : IClassFixture<MidtransTestFactory>
{
    private readonly MidtransTestFactory _factory;
    private readonly HttpClient _client;
    private static int _nomorUrutan;

    public MidtransPaymentsTests(MidtransTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> BuatTokenAdminAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var tokens = scope.ServiceProvider.GetRequiredService<ITokenService>();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        var user = await users.FindByEmailAsync("admin@demo.id");
        if (user is null)
        {
            user = new AppUser { UserName = "admin@demo.id", Email = "admin@demo.id", FullName = "Administrator" };
            (await users.CreateAsync(user, "Agent123!")).Succeeded.Should().BeTrue();
            await users.AddToRoleAsync(user, "Admin");
        }

        var roles = await users.GetRolesAsync(user);
        var permissions = await PermissionLoader.LoadForRolesAsync(db, roles, CancellationToken.None);
        return tokens.GenerateAccessToken(user, roles, permissions);
    }

    private HttpClient ClientDenganToken(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static string NomorUnik()
        => "628400000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");

    private static string TandaTangan(string orderId, string statusCode, string grossAmount)
    {
        var plain = orderId + statusCode + grossAmount + "test-server-key";
        var hash = SHA512.HashData(Encoding.UTF8.GetBytes(plain));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private async Task<JsonElement> BuatOrderAsync(HttpClient client, Guid? dealId = null)
    {
        var kontak = await client.PostAsJsonAsync("/api/contacts", new
        {
            phoneNumber = NomorUnik(),
            name = "Pelanggan QRIS",
            source = "manual",
            optInBroadcast = false,
            labels = Array.Empty<string>()
        });
        kontak.StatusCode.Should().Be(HttpStatusCode.Created);
        var kontakId = JsonDocument.Parse(await kontak.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        var item = await client.PostAsJsonAsync("/api/catalog", new
        {
            name = "Paket QRIS " + Guid.NewGuid().ToString("N")[..8],
            description = (string?)null,
            category = "Jasa",
            price = 10000m,
            isAvailable = true
        });
        item.StatusCode.Should().Be(HttpStatusCode.Created);
        var itemId = JsonDocument.Parse(await item.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        var order = await client.PostAsJsonAsync("/api/orders", new
        {
            contactId = kontakId,
            conversationId = (Guid?)null,
            dealId,
            notes = (string?)null,
            items = new[] { new { catalogItemId = itemId, quantity = 2 } }
        });
        order.StatusCode.Should().Be(HttpStatusCode.Created);
        return JsonDocument.Parse(await order.Content.ReadAsStringAsync()).RootElement;
    }

    [Fact]
    public async Task BuatQris_TanpaToken_Should401()
    {
        var response = await _client.PostAsync($"/api/payments/orders/{Guid.NewGuid()}/qris", null);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task BuatQris_OrderBaru_Should201DenganQr()
    {
        var token = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);
        var order = await BuatOrderAsync(client);
        var orderId = order.GetProperty("id").GetGuid();

        var response = await client.PostAsync($"/api/payments/orders/{orderId}/qris", null);
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("status").GetString().Should().Be("pending");
        body.GetProperty("grossAmount").GetDecimal().Should().Be(20000m);
        body.GetProperty("midtransOrderId").GetString().Should().StartWith("SB-");
        body.GetProperty("qrCodeUrl").GetString().Should().Contain("qris");
    }

    [Fact]
    public async Task BuatQris_DuaKali_ShouldKembalikanPembayaranYangSama()
    {
        var token = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);
        var order = await BuatOrderAsync(client);
        var orderId = order.GetProperty("id").GetGuid();

        var pertama = await client.PostAsync($"/api/payments/orders/{orderId}/qris", null);
        pertama.StatusCode.Should().Be(HttpStatusCode.Created);
        var idPertama = JsonDocument.Parse(await pertama.Content.ReadAsStringAsync())
            .RootElement.GetProperty("midtransOrderId").GetString();

        var kedua = await client.PostAsync($"/api/payments/orders/{orderId}/qris", null);
        kedua.StatusCode.Should().Be(HttpStatusCode.Created);
        var idKedua = JsonDocument.Parse(await kedua.Content.ReadAsStringAsync())
            .RootElement.GetProperty("midtransOrderId").GetString();

        idKedua.Should().Be(idPertama);
    }

    [Fact]
    public async Task Webhook_Settlement_ShouldLunasiOrderDanPindahDealKeLunas()
    {
        var token = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        // Kartu deal di tahap Lead, lalu order dibuat dari kartu itu.
        var board = await client.GetAsync("/api/pipeline/board");
        board.StatusCode.Should().Be(HttpStatusCode.OK);
        var kolom = JsonDocument.Parse(await board.Content.ReadAsStringAsync())
            .RootElement.GetProperty("columns");
        var tahapLead = kolom.EnumerateArray()
            .First(c => c.GetProperty("stage").GetProperty("name").GetString() == "Lead");
        var tahapLeadId = tahapLead.GetProperty("stage").GetProperty("id").GetGuid();

        var kontak = await client.PostAsJsonAsync("/api/contacts", new
        {
            phoneNumber = NomorUnik(),
            name = "Pelanggan Lunas",
            source = "manual",
            optInBroadcast = false,
            labels = Array.Empty<string>()
        });
        kontak.StatusCode.Should().Be(HttpStatusCode.Created);
        var kontakId = JsonDocument.Parse(await kontak.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        var deal = await client.PostAsJsonAsync("/api/pipeline/deals", new
        {
            contactId = kontakId,
            pipelineStageId = tahapLeadId,
            title = "Deal QRIS",
            value = 20000m,
            notes = (string?)null
        });
        deal.StatusCode.Should().Be(HttpStatusCode.Created);
        var dealId = JsonDocument.Parse(await deal.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        var order = await BuatOrderAsync(client, dealId);
        var orderId = order.GetProperty("id").GetGuid();

        var bayar = await client.PostAsync($"/api/payments/orders/{orderId}/qris", null);
        bayar.StatusCode.Should().Be(HttpStatusCode.Created);
        var midtransOrderId = JsonDocument.Parse(await bayar.Content.ReadAsStringAsync())
            .RootElement.GetProperty("midtransOrderId").GetString()!;

        // Notifikasi settlement dari Midtrans (signature dihitung
        // dengan Server Key test, sama seperti yang dipakai handler).
        var webhook = await _client.PostAsJsonAsync("/api/webhooks/midtrans", new
        {
            order_id = midtransOrderId,
            transaction_id = "midtrans-tx-99",
            transaction_status = "settlement",
            status_code = "200",
            gross_amount = "20000.00",
            signature_key = TandaTangan(midtransOrderId, "200", "20000.00")
        });
        webhook.StatusCode.Should().Be(HttpStatusCode.OK);

        // Webhook yang sama datang dua kali (retry Midtrans) tetap aman.
        var webhookUlang = await _client.PostAsJsonAsync("/api/webhooks/midtrans", new
        {
            order_id = midtransOrderId,
            transaction_id = "midtrans-tx-99",
            transaction_status = "settlement",
            status_code = "200",
            gross_amount = "20000.00",
            signature_key = TandaTangan(midtransOrderId, "200", "20000.00")
        });
        webhookUlang.StatusCode.Should().Be(HttpStatusCode.OK);

        var orderSetelah = await client.GetAsync($"/api/orders/{orderId}");
        orderSetelah.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonDocument.Parse(await orderSetelah.Content.ReadAsStringAsync())
            .RootElement.GetProperty("status").GetString().Should().Be("Paid");

        var pembayaran = await client.GetAsync($"/api/payments/orders/{orderId}");
        pembayaran.StatusCode.Should().Be(HttpStatusCode.OK);
        var daftar = JsonDocument.Parse(await pembayaran.Content.ReadAsStringAsync()).RootElement;
        daftar.GetArrayLength().Should().Be(1);
        daftar[0].GetProperty("status").GetString().Should().Be("settlement");

        var boardSetelah = await client.GetAsync("/api/pipeline/board");
        var kolomSetelah = JsonDocument.Parse(await boardSetelah.Content.ReadAsStringAsync())
            .RootElement.GetProperty("columns");
        var kolomLunas = kolomSetelah.EnumerateArray()
            .First(c => c.GetProperty("stage").GetProperty("name").GetString() == "Lunas");
        kolomLunas.GetProperty("deals").EnumerateArray()
            .Select(d => d.GetProperty("id").GetGuid())
            .Should().Contain(dealId);

        // Order yang sudah lunas tidak bisa dibuatkan pembayaran baru.
        var bayarLagi = await client.PostAsync($"/api/payments/orders/{orderId}/qris", null);
        bayarLagi.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Webhook_SignatureSalah_Should401DanOrderTetapCreated()
    {
        var token = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);
        var order = await BuatOrderAsync(client);
        var orderId = order.GetProperty("id").GetGuid();

        var bayar = await client.PostAsync($"/api/payments/orders/{orderId}/qris", null);
        bayar.StatusCode.Should().Be(HttpStatusCode.Created);
        var midtransOrderId = JsonDocument.Parse(await bayar.Content.ReadAsStringAsync())
            .RootElement.GetProperty("midtransOrderId").GetString()!;

        var webhook = await _client.PostAsJsonAsync("/api/webhooks/midtrans", new
        {
            order_id = midtransOrderId,
            transaction_id = "midtrans-tx-99",
            transaction_status = "settlement",
            status_code = "200",
            gross_amount = "20000.00",
            signature_key = "signature-salah"
        });
        webhook.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var orderSetelah = await client.GetAsync($"/api/orders/{orderId}");
        JsonDocument.Parse(await orderSetelah.Content.ReadAsStringAsync())
            .RootElement.GetProperty("status").GetString().Should().Be("Created");
    }

    [Fact]
    public async Task Webhook_OrderTidakDikenal_Should200DenganError()
    {
        var orderId = "SB-tidakdikenal-20260101000000";
        var webhook = await _client.PostAsJsonAsync("/api/webhooks/midtrans", new
        {
            order_id = orderId,
            transaction_id = "midtrans-tx-99",
            transaction_status = "settlement",
            status_code = "200",
            gross_amount = "10000.00",
            signature_key = TandaTangan(orderId, "200", "10000.00")
        });
        webhook.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await webhook.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("error").GetString().Should().NotBeNullOrEmpty();
    }
}
