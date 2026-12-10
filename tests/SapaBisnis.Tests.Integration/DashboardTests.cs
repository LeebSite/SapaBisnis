using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Permissions;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;
using SapaBisnis.Infrastructure.Persistence;

namespace SapaBisnis.Tests.Integration;

/// <summary>
/// Test dashboard Tahap 7: ringkasan harian dalam batas hari WIB.
/// Database InMemory dipakai bersama test lain ("TestDb"), jadi test ini
/// membandingkan angka sebelum dan sesudah data baru dibuat (delta),
/// bukan angka absolut.
/// </summary>
public class DashboardTests : IClassFixture<InboxReplyWebApplicationFactory>
{
    private readonly InboxReplyWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private static int _nomorUrutan = 9000;

    public DashboardTests(InboxReplyWebApplicationFactory factory)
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

    private async Task<string> BuatTokenAgentAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var tokens = scope.ServiceProvider.GetRequiredService<ITokenService>();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        var email = $"agent-dashboard-{Guid.NewGuid():N}"[..40] + "@demo.id";
        var user = new AppUser { UserName = email, Email = email, FullName = "Agent Dashboard" };
        (await users.CreateAsync(user, "Agent123!")).Succeeded.Should().BeTrue();
        await users.AddToRoleAsync(user, "User");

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

    private async Task<JsonDocument> MuatRingkasanAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/dashboard/summary");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TanpaToken_Should401()
    {
        var response = await _client.GetAsync("/api/dashboard/summary");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Agent_ShouldBolehBacaRingkasan()
    {
        var client = ClientDenganToken(await BuatTokenAgentAsync());
        var response = await client.GetAsync("/api/dashboard/summary");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Ringkasan_ShouldHitungDataBaruHariIni()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        using var sebelum = await MuatRingkasanAsync(client);
        var rootSebelum = sebelum.RootElement;
        var pesanSebelum = rootSebelum.GetProperty("messagesToday").GetInt32();
        var percakapanSebelum = rootSebelum.GetProperty("openConversations").GetInt32();
        var orderSebelum = rootSebelum.GetProperty("ordersToday").GetInt32();
        var pemasukanSebelum = rootSebelum.GetProperty("revenueToday").GetDecimal();
        var bookingSebelum = rootSebelum.GetProperty("bookingsToday").GetInt32();

        var namaUnik = "Dashboard " + Guid.NewGuid().ToString("N")[..8];
        var phone = "628100000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");
        var sekarangWib = DateTimeOffset.UtcNow.AddHours(7);
        var slotHariIni = new DateTimeOffset(sekarangWib.Year, sekarangWib.Month, sekarangWib.Day, 10, 0, 0, TimeSpan.FromHours(7));

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var contact = new Contact { PhoneNumber = phone, Name = namaUnik, OptInBroadcast = true };
            db.Contacts.Add(contact);
            await db.SaveChangesAsync();

            var conversation = new Conversation
            {
                ContactId = contact.Id,
                Status = ConversationStatus.Open,
                LastMessageAt = DateTimeOffset.UtcNow
            };
            db.Conversations.Add(conversation);
            await db.SaveChangesAsync();

            db.Messages.Add(new Message
            {
                ConversationId = conversation.Id,
                Direction = MessageDirection.In,
                Sender = MessageSender.Customer,
                Body = "Halo, ada stok?",
                Type = "text",
                Provider = "cloud",
                ExternalId = "wamid-dashboard-" + Guid.NewGuid().ToString("N")[..8],
                SentAt = DateTimeOffset.UtcNow,
                CreatedAt = DateTimeOffset.UtcNow
            });

            var order = new Order { ContactId = contact.Id, Status = OrderStatus.Created, Total = 150000m };
            db.Orders.Add(order);
            await db.SaveChangesAsync();

            db.Payments.Add(new Payment
            {
                OrderId = order.Id,
                MidtransOrderId = "SB-DASH-" + Guid.NewGuid().ToString("N")[..8],
                Status = PaymentStatuses.Settlement,
                GrossAmount = 150000m
            });

            db.Bookings.Add(new Booking
            {
                ContactId = contact.Id,
                Resource = "Lapangan Dashboard",
                StartAt = slotHariIni,
                EndAt = slotHariIni.AddHours(1),
                Status = BookingStatus.Booked
            });

            await db.SaveChangesAsync();
        }

        using var sesudah = await MuatRingkasanAsync(client);
        var root = sesudah.RootElement;
        root.GetProperty("messagesToday").GetInt32().Should().Be(pesanSebelum + 1);
        root.GetProperty("openConversations").GetInt32().Should().Be(percakapanSebelum + 1);
        root.GetProperty("ordersToday").GetInt32().Should().Be(orderSebelum + 1);
        root.GetProperty("revenueToday").GetDecimal().Should().Be(pemasukanSebelum + 150000m);
        root.GetProperty("bookingsToday").GetInt32().Should().Be(bookingSebelum + 1);

        var percakapanTerbaru = root.GetProperty("recentConversations");
        percakapanTerbaru.EnumerateArray().Should().ContainSingle(c =>
            c.GetProperty("contactName").GetString() == namaUnik);
        var orderTerbaru = root.GetProperty("recentOrders");
        orderTerbaru.EnumerateArray().Should().ContainSingle(o =>
            o.GetProperty("contactName").GetString() == namaUnik
            && o.GetProperty("total").GetDecimal() == 150000m);
    }

    [Fact]
    public async Task BookingBatal_ShouldTidakDihitungHariIni()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        using var sebelum = await MuatRingkasanAsync(client);
        var bookingSebelum = sebelum.RootElement.GetProperty("bookingsToday").GetInt32();

        var sekarangWib = DateTimeOffset.UtcNow.AddHours(7);
        var slotHariIni = new DateTimeOffset(sekarangWib.Year, sekarangWib.Month, sekarangWib.Day, 14, 0, 0, TimeSpan.FromHours(7));

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var contact = new Contact
            {
                PhoneNumber = "628100000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4"),
                Name = "Dashboard Batal " + Guid.NewGuid().ToString("N")[..8]
            };
            db.Contacts.Add(contact);
            await db.SaveChangesAsync();

            db.Bookings.Add(new Booking
            {
                ContactId = contact.Id,
                Resource = "Lapangan Batal",
                StartAt = slotHariIni,
                EndAt = slotHariIni.AddHours(1),
                Status = BookingStatus.Cancelled
            });
            await db.SaveChangesAsync();
        }

        using var sesudah = await MuatRingkasanAsync(client);
        sesudah.RootElement.GetProperty("bookingsToday").GetInt32().Should().Be(bookingSebelum);
    }
}
