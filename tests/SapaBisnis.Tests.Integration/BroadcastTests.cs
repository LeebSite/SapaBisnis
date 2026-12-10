using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Permissions;
using SapaBisnis.Domain.Identity;
using SapaBisnis.Infrastructure.Persistence;

namespace SapaBisnis.Tests.Integration;

/// <summary>
/// Test broadcast Tahap 6 dengan provider palsu: target hanya kontak
/// opt-in (boleh disaring label), isi pesan di-render per kontak,
/// pengiriman lewat job inline langsung mengubah status per penerima,
/// dan Agent tidak boleh membuat broadcast (hanya Admin).
/// </summary>
public class BroadcastTests : IClassFixture<InboxReplyWebApplicationFactory>
{
    private readonly InboxReplyWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private static int _nomorUrutan;

    public BroadcastTests(InboxReplyWebApplicationFactory factory)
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

        var email = $"agent-broadcast-{Guid.NewGuid():N}"[..40] + "@demo.id";
        var user = new AppUser { UserName = email, Email = email, FullName = "Agent Broadcast" };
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

    private static string NomorUnik()
        => "628400000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");

    private async Task<JsonElement> BuatTemplateAsync(HttpClient client, string nama)
    {
        var response = await client.PostAsJsonAsync("/api/templates", new
        {
            name = nama,
            category = "marketing",
            body = "Halo {{nama}}, ada promo akhir pekan!",
            language = "id",
            metaTemplateName = (string?)null,
            isActive = true
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private async Task BuatKontakAsync(HttpClient client, string phone, string nama, bool optIn, string[] labels)
    {
        var response = await client.PostAsJsonAsync("/api/contacts", new
        {
            phoneNumber = phone,
            name = nama,
            source = "manual",
            optInBroadcast = optIn,
            labels
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task BuatBroadcast_HanyaKontakOptInDenganLabel_ShouldJadiPenerima()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var label = "uji-" + Guid.NewGuid().ToString("N")[..8];
        var phoneOptIn = NomorUnik();
        var phoneTidakOptIn = NomorUnik();
        var template = await BuatTemplateAsync(client, "Promo uji " + label);

        await BuatKontakAsync(client, phoneOptIn, "Budi OptIn", true, [label]);
        await BuatKontakAsync(client, phoneTidakOptIn, "Sari TidakOptIn", false, [label]);

        var response = await client.PostAsJsonAsync("/api/broadcasts", new
        {
            messageTemplateId = template.GetProperty("id").GetGuid(),
            targetLabel = label
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var dibuat = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        dibuat.GetProperty("totalRecipients").GetInt32().Should().Be(1);
        dibuat.GetProperty("status").GetString().Should().Be("Draft");

        var detail = await client.GetAsync($"/api/broadcasts/{dibuat.GetProperty("id").GetGuid()}");
        detail.StatusCode.Should().Be(HttpStatusCode.OK);
        var penerima = JsonDocument.Parse(await detail.Content.ReadAsStringAsync())
            .RootElement.GetProperty("recipients");
        penerima.GetArrayLength().Should().Be(1);
        penerima[0].GetProperty("phoneNumber").GetString().Should().Be(phoneOptIn);
        penerima[0].GetProperty("renderedBody").GetString().Should().Be("Halo Budi OptIn, ada promo akhir pekan!");
        penerima[0].GetProperty("status").GetString().Should().Be("Queued");
    }

    [Fact]
    public async Task KirimBroadcast_ShouldTerkirimKeSemuaPenerimaDenganNamaMasingMasing()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var label = "kirim-" + Guid.NewGuid().ToString("N")[..8];
        var phone1 = NomorUnik();
        var phone2 = NomorUnik();
        var template = await BuatTemplateAsync(client, "Promo kirim " + label);

        await BuatKontakAsync(client, phone1, "Andi", true, [label]);
        await BuatKontakAsync(client, phone2, "Bella", true, [label]);
        _factory.Fake.Terkirim.Clear();

        var dibuat = await client.PostAsJsonAsync("/api/broadcasts", new
        {
            messageTemplateId = template.GetProperty("id").GetGuid(),
            targetLabel = label
        });
        dibuat.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = JsonDocument.Parse(await dibuat.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        // Job inline jalan langsung di dalam request /send.
        var kirim = await client.PostAsync($"/api/broadcasts/{id}/send", null);
        kirim.StatusCode.Should().Be(HttpStatusCode.OK);

        _factory.Fake.Terkirim.Should().Contain(t => t.To == phone1 && t.Body == "Halo Andi, ada promo akhir pekan!");
        _factory.Fake.Terkirim.Should().Contain(t => t.To == phone2 && t.Body == "Halo Bella, ada promo akhir pekan!");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var broadcast = await db.Broadcasts.FirstAsync(b => b.Id == id);
        broadcast.Status.Should().Be(SapaBisnis.Domain.Entities.BroadcastStatus.Completed);
        broadcast.SentCount.Should().Be(2);
        broadcast.FailedCount.Should().Be(0);
        (await db.BroadcastRecipients.CountAsync(r => r.BroadcastId == id && r.Status == SapaBisnis.Domain.Entities.BroadcastRecipientStatus.Sent))
            .Should().Be(2);
    }

    [Fact]
    public async Task BuatBroadcast_TanpaKontakOptIn_Should400()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var template = await BuatTemplateAsync(client, "Promo kosong " + Guid.NewGuid().ToString("N")[..8]);

        var response = await client.PostAsJsonAsync("/api/broadcasts", new
        {
            messageTemplateId = template.GetProperty("id").GetGuid(),
            targetLabel = "label-tidak-ada-" + Guid.NewGuid().ToString("N")[..8]
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BuatBroadcast_SebagaiAgent_Should403()
    {
        var admin = ClientDenganToken(await BuatTokenAdminAsync());
        var agent = ClientDenganToken(await BuatTokenAgentAsync());
        var template = await BuatTemplateAsync(admin, "Promo agen " + Guid.NewGuid().ToString("N")[..8]);

        var response = await agent.PostAsJsonAsync("/api/broadcasts", new
        {
            messageTemplateId = template.GetProperty("id").GetGuid(),
            targetLabel = (string?)null
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task KirimBroadcast_DuaKali_Should409()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var label = "duakali-" + Guid.NewGuid().ToString("N")[..8];
        var template = await BuatTemplateAsync(client, "Promo duakali " + label);
        await BuatKontakAsync(client, NomorUnik(), "Citra", true, [label]);

        var dibuat = await client.PostAsJsonAsync("/api/broadcasts", new
        {
            messageTemplateId = template.GetProperty("id").GetGuid(),
            targetLabel = label
        });
        var id = JsonDocument.Parse(await dibuat.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        (await client.PostAsync($"/api/broadcasts/{id}/send", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsync($"/api/broadcasts/{id}/send", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
}
