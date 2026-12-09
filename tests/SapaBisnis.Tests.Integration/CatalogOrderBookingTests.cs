using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Permissions;
using SapaBisnis.Domain.Identity;

namespace SapaBisnis.Tests.Integration;

/// <summary>
/// Test endpoint Katalog, Order &amp; Booking Tahap 4 (tanpa database
/// nyata): CRUD katalog (termasuk tandai habis), order dari chat (total
/// dihitung server, item habis ditolak 409, batalkan), booking slot
/// (slot bentrok ditolak 409, resource lain di waktu sama boleh, batal
/// lalu booking ulang boleh), dan otorisasi. Token dibuat langsung
/// lewat ITokenService supaya test tidak kena rate limit login.
/// </summary>
public class CatalogOrderBookingTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private static int _nomorUrutan;

    public CatalogOrderBookingTests(CustomWebApplicationFactory factory)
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
        => "628300000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");

    private async Task<JsonElement> BuatKontakAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/contacts", new
        {
            phoneNumber = NomorUnik(),
            name = "Pelanggan Order",
            source = "manual",
            optInBroadcast = false,
            labels = Array.Empty<string>()
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private async Task<JsonElement> BuatItemAsync(HttpClient client, string nama, decimal harga, bool tersedia = true)
    {
        var response = await client.PostAsJsonAsync("/api/catalog", new
        {
            name = nama,
            description = (string?)null,
            category = "Tes",
            price = harga,
            isAvailable = tersedia
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    [Fact]
    public async Task Katalog_TanpaToken_ShouldReturn401()
    {
        var response = await _client.GetAsync("/api/catalog");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var orders = await _client.GetAsync("/api/orders");
        orders.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var bookings = await _client.GetAsync("/api/bookings");
        bookings.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Katalog_UbahStatusHabis_LaluDetail_ShouldHabis()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var item = await BuatItemAsync(client, "Item uji habis", 10000m);
        var id = item.GetProperty("id").GetGuid();

        var ubah = await client.PutAsJsonAsync($"/api/catalog/{id}", new
        {
            name = "Item uji habis",
            description = (string?)null,
            category = "Tes",
            price = 10000m,
            isAvailable = false
        });
        ubah.StatusCode.Should().Be(HttpStatusCode.OK);

        var detail = await client.GetAsync($"/api/catalog/{id}");
        detail.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonDocument.Parse(await detail.Content.ReadAsStringAsync())
            .RootElement.GetProperty("isAvailable").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Order_TotalDihitungServer_ShouldBukanDariClient()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var kontak = await BuatKontakAsync(client);
        var itemA = await BuatItemAsync(client, "Kaos uji", 10000m);
        var itemB = await BuatItemAsync(client, "Topi uji", 25000m);

        // Client tidak mengirim total sama sekali — total harus dihitung
        // server: 2 × 10000 + 1 × 25000 = 45000.
        var order = await client.PostAsJsonAsync("/api/orders", new
        {
            contactId = kontak.GetProperty("id").GetGuid(),
            conversationId = (Guid?)null,
            dealId = (Guid?)null,
            notes = (string?)null,
            items = new[]
            {
                new { catalogItemId = itemA.GetProperty("id").GetGuid(), quantity = 2 },
                new { catalogItemId = itemB.GetProperty("id").GetGuid(), quantity = 1 }
            }
        });
        order.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = JsonDocument.Parse(await order.Content.ReadAsStringAsync()).RootElement;
        json.GetProperty("total").GetDecimal().Should().Be(45000m);
        json.GetProperty("status").GetString().Should().Be("Created");
        json.GetProperty("items").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task Order_ItemHabis_ShouldReturn409()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var kontak = await BuatKontakAsync(client);
        var item = await BuatItemAsync(client, "Item habis order", 5000m, tersedia: false);

        var order = await client.PostAsJsonAsync("/api/orders", new
        {
            contactId = kontak.GetProperty("id").GetGuid(),
            conversationId = (Guid?)null,
            dealId = (Guid?)null,
            notes = (string?)null,
            items = new[] { new { catalogItemId = item.GetProperty("id").GetGuid(), quantity = 1 } }
        });
        order.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Order_Batalkan_ShouldJadiCancelled()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var kontak = await BuatKontakAsync(client);
        var item = await BuatItemAsync(client, "Item batal", 20000m);

        var order = await client.PostAsJsonAsync("/api/orders", new
        {
            contactId = kontak.GetProperty("id").GetGuid(),
            conversationId = (Guid?)null,
            dealId = (Guid?)null,
            notes = (string?)null,
            items = new[] { new { catalogItemId = item.GetProperty("id").GetGuid(), quantity = 1 } }
        });
        order.StatusCode.Should().Be(HttpStatusCode.Created);
        var orderId = JsonDocument.Parse(await order.Content.ReadAsStringAsync())
            .RootElement.GetProperty("id").GetGuid();

        var batal = await client.PostAsync($"/api/orders/{orderId}/cancel", null);
        batal.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonDocument.Parse(await batal.Content.ReadAsStringAsync())
            .RootElement.GetProperty("status").GetString().Should().Be("Cancelled");

        var batalLagi = await client.PostAsync($"/api/orders/{orderId}/cancel", null);
        batalLagi.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Booking_SlotBentrok_ShouldReturn409_DanResourceLainBoleh()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var kontak = await BuatKontakAsync(client);
        var kontakId = kontak.GetProperty("id").GetGuid();
        var resource = "Lapangan uji " + Guid.NewGuid().ToString("N")[..6];
        var mulai = DateTimeOffset.UtcNow.AddDays(1).Date.AddHours(10);
        var selesai = mulai.AddHours(1);

        var pertama = await client.PostAsJsonAsync("/api/bookings", new
        {
            contactId = kontakId,
            catalogItemId = (Guid?)null,
            resource,
            startAt = mulai,
            endAt = selesai,
            notes = (string?)null,
            orderId = (Guid?)null
        });
        pertama.StatusCode.Should().Be(HttpStatusCode.Created);

        // Slot yang sama, resource yang sama, waktu tumpang tindih → 409.
        var bentrok = await client.PostAsJsonAsync("/api/bookings", new
        {
            contactId = kontakId,
            catalogItemId = (Guid?)null,
            resource,
            startAt = mulai.AddMinutes(30),
            endAt = selesai.AddMinutes(30),
            notes = (string?)null,
            orderId = (Guid?)null
        });
        bentrok.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Waktu sama, resource lain → boleh.
        var lain = await client.PostAsJsonAsync("/api/bookings", new
        {
            contactId = kontakId,
            catalogItemId = (Guid?)null,
            resource = resource + " B",
            startAt = mulai,
            endAt = selesai,
            notes = (string?)null,
            orderId = (Guid?)null
        });
        lain.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Booking_Batalkan_LaluBookingUlangSlotSama_ShouldBoleh()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var kontak = await BuatKontakAsync(client);
        var kontakId = kontak.GetProperty("id").GetGuid();
        var resource = "Lapangan batal " + Guid.NewGuid().ToString("N")[..6];
        var mulai = DateTimeOffset.UtcNow.AddDays(2).Date.AddHours(14);
        var selesai = mulai.AddHours(1);

        var booking = await client.PostAsJsonAsync("/api/bookings", new
        {
            contactId = kontakId,
            catalogItemId = (Guid?)null,
            resource,
            startAt = mulai,
            endAt = selesai,
            notes = (string?)null,
            orderId = (Guid?)null
        });
        booking.StatusCode.Should().Be(HttpStatusCode.Created);
        var bookingId = JsonDocument.Parse(await booking.Content.ReadAsStringAsync())
            .RootElement.GetProperty("id").GetGuid();

        var batal = await client.PostAsync($"/api/bookings/{bookingId}/cancel", null);
        batal.StatusCode.Should().Be(HttpStatusCode.OK);

        // Slot yang dibatalkan tidak lagi menghalangi booking baru.
        var ulang = await client.PostAsJsonAsync("/api/bookings", new
        {
            contactId = kontakId,
            catalogItemId = (Guid?)null,
            resource,
            startAt = mulai,
            endAt = selesai,
            notes = (string?)null,
            orderId = (Guid?)null
        });
        ulang.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
