using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Permissions;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;
using SapaBisnis.Infrastructure.Persistence;

namespace SapaBisnis.Tests.Integration;

/// <summary>
/// Test endpoint Inbox Tim Tahap 2 (tanpa pengiriman WhatsApp sungguhan):
/// daftar + filter, detail menandai pesan sudah dibaca, assign/lepas,
/// status, label (termasuk duplikat), catatan internal, dan otorisasi.
/// Token dibuat langsung lewat ITokenService supaya test tidak kena
/// rate limit login (5/menit). Percakapan dibuat lewat webhook Cloud
/// seperti Tahap 1, dengan nomor unik per test karena database InMemory
/// "TestDb" dipakai bersama semua test.
/// </summary>
public class InboxTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private static int _nomorUrutan;

    public InboxTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<(string Token, Guid UserId)> BuatTokenAsync(string email, string fullName, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var tokens = scope.ServiceProvider.GetRequiredService<ITokenService>();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser { UserName = email, Email = email, FullName = fullName };
            (await users.CreateAsync(user, "Agent123!")).Succeeded.Should().BeTrue();
            await users.AddToRoleAsync(user, role);
        }

        var roles = await users.GetRolesAsync(user);
        var permissions = await PermissionLoader.LoadForRolesAsync(db, roles, CancellationToken.None);
        return (tokens.GenerateAccessToken(user, roles, permissions), user.Id);
    }

    private Task<(string Token, Guid UserId)> BuatTokenAdminAsync()
        => BuatTokenAsync("admin@demo.id", "Administrator", "Admin");

    private Task<(string Token, Guid UserId)> BuatTokenAgentAsync(string nama)
        => BuatTokenAsync($"agent-{nama}-{Guid.NewGuid():N}"[..40] + "@demo.id", nama, "User");

    private HttpClient ClientDenganToken(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Buat percakapan lewat webhook Cloud; kembalikan Id percakapan.</summary>
    private async Task<Guid> BuatPercakapanAsync(string phone, string externalId, string body = "Halo, ada stok?")
    {
        var payload = $$$"""
            {"object":"whatsapp_business_account","entry":[{"id":"123","changes":[{"field":"messages","value":{
            "messages":[{"from":"{{{phone}}}","id":"{{{externalId}}}","timestamp":"1765200000","type":"text","text":{"body":"{{{body}}}"}}]
            }}]}]}
            """;
        var response = await _client.PostAsync("/api/webhooks/whatsapp/cloud",
            new StringContent(payload, Encoding.UTF8, "application/json"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var message = await db.Messages.FirstOrDefaultAsync(m => m.ExternalId == externalId);
        message.Should().NotBeNull();
        return message!.ConversationId;
    }

    private static string NomorUnik()
        => "628100000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");

    private static string ExternalIdUnik(string awalan)
        => awalan + Guid.NewGuid().ToString("N")[..8];

    [Fact]
    public async Task List_TanpaToken_ShouldReturn401()
    {
        var response = await _client.GetAsync("/api/inbox");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task List_DenganToken_ShouldReturnPercakapan()
    {
        var phone = NomorUnik();
        await BuatPercakapanAsync(phone, ExternalIdUnik("wamid-inbox-list-"));

        var (token, _) = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        var response = await client.GetAsync("/api/inbox?pageSize=50");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = json.RootElement.GetProperty("items");
        items.EnumerateArray().Select(i => i.GetProperty("phoneNumber").GetString())
            .Should().Contain(phone);
    }

    [Fact]
    public async Task List_FilterStatusTidakDikenal_ShouldReturn400()
    {
        var (token, _) = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        var response = await client.GetAsync("/api/inbox?status=bukan-status");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Detail_ShouldTandaiPesanMasukSudahDibaca()
    {
        var conversationId = await BuatPercakapanAsync(NomorUnik(), ExternalIdUnik("wamid-inbox-baca-"));

        var (token, _) = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        var response = await client.GetAsync($"/api/inbox/{conversationId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var message = await db.Messages.FirstAsync(m => m.ConversationId == conversationId);
        message.IsRead.Should().BeTrue();
    }

    [Fact]
    public async Task Assign_KeAgent_ShouldUbahAssignedAgentId()
    {
        var conversationId = await BuatPercakapanAsync(NomorUnik(), ExternalIdUnik("wamid-inbox-assign-"));
        var (adminToken, _) = await BuatTokenAdminAsync();
        var (_, agentId) = await BuatTokenAgentAsync("AgentAssign");
        var client = ClientDenganToken(adminToken);

        var response = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/assign", new { agentId });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var conversation = await db.Conversations.FirstAsync(c => c.Id == conversationId);
        conversation.AssignedAgentId.Should().Be(agentId);
        conversation.AssignedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Assign_KeAgentTidakAda_ShouldReturn404()
    {
        var conversationId = await BuatPercakapanAsync(NomorUnik(), ExternalIdUnik("wamid-inbox-assign404-"));
        var (token, _) = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        var response = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/assign",
            new { agentId = Guid.NewGuid() });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Assign_Null_ShouldLepasAssign()
    {
        var conversationId = await BuatPercakapanAsync(NomorUnik(), ExternalIdUnik("wamid-inbox-lepas-"));
        var (adminToken, _) = await BuatTokenAdminAsync();
        var (_, agentId) = await BuatTokenAgentAsync("AgentLepas");
        var client = ClientDenganToken(adminToken);

        (await client.PostAsJsonAsync($"/api/inbox/{conversationId}/assign", new { agentId }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/assign",
            new { agentId = (Guid?)null });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Conversations.FirstAsync(c => c.Id == conversationId))
            .AssignedAgentId.Should().BeNull();
    }

    [Fact]
    public async Task Status_Resolved_ShouldUbahStatus()
    {
        var conversationId = await BuatPercakapanAsync(NomorUnik(), ExternalIdUnik("wamid-inbox-status-"));
        var (token, _) = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        var response = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/status",
            new { status = "Resolved" });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Conversations.FirstAsync(c => c.Id == conversationId))
            .Status.Should().Be(ConversationStatus.Resolved);
    }

    [Fact]
    public async Task Status_TidakDikenal_ShouldReturn400()
    {
        var conversationId = await BuatPercakapanAsync(NomorUnik(), ExternalIdUnik("wamid-inbox-status400-"));
        var (token, _) = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        var response = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/status",
            new { status = "SelesaiBanget" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Label_TambahDanDuplikat_ShouldSimpanLalu409()
    {
        var conversationId = await BuatPercakapanAsync(NomorUnik(), ExternalIdUnik("wamid-inbox-label-"));
        var (token, _) = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        var pertama = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/labels", new { label = "vip" });
        pertama.StatusCode.Should().Be(HttpStatusCode.OK);

        // Duplikat tanpa memperhatikan huruf besar-kecil.
        var kedua = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/labels", new { label = "VIP" });
        kedua.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.ConversationLabels.CountAsync(l => l.ConversationId == conversationId)).Should().Be(1);
    }

    [Fact]
    public async Task Note_Tambah_ShouldSimpanTanpaMengirimPesan()
    {
        var conversationId = await BuatPercakapanAsync(NomorUnik(), ExternalIdUnik("wamid-inbox-note-"));
        var (token, userId) = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        var response = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/notes",
            new { body = "Pelanggan minta dihubungi besok pagi." });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var note = await db.ConversationNotes.FirstAsync(n => n.ConversationId == conversationId);
        note.Body.Should().Be("Pelanggan minta dihubungi besok pagi.");
        note.CreatedByUserId.Should().Be(userId);
        // Catatan internal: tidak ada Message baru yang dibuat.
        (await db.Messages.CountAsync(m => m.ConversationId == conversationId)).Should().Be(1);
    }

    [Fact]
    public async Task Reply_BodyKosong_ShouldReturn400()
    {
        var conversationId = await BuatPercakapanAsync(NomorUnik(), ExternalIdUnik("wamid-inbox-reply400-"));
        var (token, _) = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        var response = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/reply", new { body = "" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Reply_ProviderMenolak_ShouldReturn502DanTidakMenyimpan()
    {
        // Provider asli (Cloud) dengan token test ditolak Meta,
        // jadi balasan tidak boleh tersimpan di database.
        var conversationId = await BuatPercakapanAsync(NomorUnik(), ExternalIdUnik("wamid-inbox-reply502-"));
        var (token, _) = await BuatTokenAdminAsync();
        var client = ClientDenganToken(token);

        var response = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/reply",
            new { body = "Halo, ada yang bisa dibantu?" });

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Messages.CountAsync(m => m.ConversationId == conversationId)).Should().Be(1);
    }
}
