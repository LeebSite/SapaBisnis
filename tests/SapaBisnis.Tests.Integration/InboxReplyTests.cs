using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Models;
using SapaBisnis.Application.Common.Permissions;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;
using SapaBisnis.Infrastructure.Persistence;

namespace SapaBisnis.Tests.Integration;

/// <summary>
/// Provider WhatsApp palsu untuk test balasan: selalu berhasil,
/// dan mencatat semua pesan yang "dikirim" supaya bisa diverifikasi.
/// </summary>
public class FakeWhatsAppProvider : IWhatsAppProvider
{
    public string ProviderName => "cloud";

    public List<(string To, string Body)> Terkirim { get; } = [];

    public Task<Result> SendTextMessageAsync(string toPhoneNumber, string body, CancellationToken cancellationToken = default)
    {
        Terkirim.Add((toPhoneNumber, body));
        return Task.FromResult(Result.Success());
    }
}

/// <summary>
/// Factory khusus test balasan: IWhatsAppProvider asli diganti palsu,
/// supaya balasan bisa diuji end-to-end tanpa menghubungi Meta.
/// </summary>
public class InboxReplyWebApplicationFactory : CustomWebApplicationFactory
{
    public FakeWhatsAppProvider Fake { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IWhatsAppProvider>();
            // Wajib eksplisit sebagai IWhatsAppProvider: AddSingleton(Fake)
            // mendaftarkan tipe konkret FakeWhatsAppProvider saja, sehingga
            // handler yang meminta IWhatsAppProvider (balasan inbox, AI,
            // broadcast) gagal resolve dan request berakhir 500.
            services.AddSingleton<IWhatsAppProvider>(Fake);
        });
    }
}

/// <summary>
/// Test balasan inbox Tahap 2 dengan provider palsu, termasuk bukti
/// selesai Tahap 2 (Blueprint Bab 8): dua akun agent bergantian
/// menangani satu percakapan — masing-masing assign ke dirinya lalu
/// membalas, dan kedua balasan tersimpan dengan pengirim yang benar.
/// </summary>
public class InboxReplyTests : IClassFixture<InboxReplyWebApplicationFactory>
{
    private readonly InboxReplyWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private static int _nomorUrutan = 5000;

    public InboxReplyTests(InboxReplyWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<(string Token, Guid UserId)> BuatTokenAgentAsync(string nama)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var tokens = scope.ServiceProvider.GetRequiredService<ITokenService>();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        var email = $"agent-{nama}-{Guid.NewGuid():N}"[..40] + "@demo.id";
        var user = new AppUser { UserName = email, Email = email, FullName = nama };
        (await users.CreateAsync(user, "Agent123!")).Succeeded.Should().BeTrue();
        await users.AddToRoleAsync(user, "User");

        var roles = await users.GetRolesAsync(user);
        var permissions = await PermissionLoader.LoadForRolesAsync(db, roles, CancellationToken.None);
        return (tokens.GenerateAccessToken(user, roles, permissions), user.Id);
    }

    private HttpClient ClientDenganToken(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<Guid> BuatPercakapanAsync(string phone, string externalId)
    {
        var payload = $$$"""
            {"object":"whatsapp_business_account","entry":[{"id":"123","changes":[{"field":"messages","value":{
            "messages":[{"from":"{{{phone}}}","id":"{{{externalId}}}","timestamp":"1765200000","type":"text","text":{"body":"Mau tanya harga"}}]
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

    [Fact]
    public async Task Reply_ShouldSimpanPesanKeluarDenganPengirimAgent()
    {
        var phone = "628100000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");
        var conversationId = await BuatPercakapanAsync(phone, "wamid-inbox-balasan-" + Guid.NewGuid().ToString("N")[..8]);
        var (token, agentId) = await BuatTokenAgentAsync("AgentBalas");
        var client = ClientDenganToken(token);

        var response = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/reply",
            new { body = "Halo, harganya Rp15.000." });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        _factory.Fake.Terkirim.Should().ContainSingle(t => t.To == phone && t.Body == "Halo, harganya Rp15.000.");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var balasan = await db.Messages
            .FirstOrDefaultAsync(m => m.ConversationId == conversationId && m.Direction == MessageDirection.Out);
        balasan.Should().NotBeNull();
        balasan!.Sender.Should().Be(MessageSender.Agent);
        balasan.SentByUserId.Should().Be(agentId);
        balasan.Provider.Should().Be("cloud");
        balasan.Body.Should().Be("Halo, harganya Rp15.000.");
    }

    [Fact]
    public async Task DuaAgent_BergantianMenanganiSatuPercakapan()
    {
        var phone = "628100000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");
        var conversationId = await BuatPercakapanAsync(phone, "wamid-inbox-dua-agent-" + Guid.NewGuid().ToString("N")[..8]);

        var (tokenA, agentA) = await BuatTokenAgentAsync("AgentA");
        var (tokenB, agentB) = await BuatTokenAgentAsync("AgentB");
        var clientA = ClientDenganToken(tokenA);
        var clientB = ClientDenganToken(tokenB);

        // Agent A mengambil percakapan dan membalas.
        (await clientA.PostAsJsonAsync($"/api/inbox/{conversationId}/assign", new { agentId = agentA }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await clientA.PostAsJsonAsync($"/api/inbox/{conversationId}/reply", new { body = "Halo, saya Agent A." }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        // Agent B mengambil alih dan membalas.
        (await clientB.PostAsJsonAsync($"/api/inbox/{conversationId}/assign", new { agentId = agentB }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await clientB.PostAsJsonAsync($"/api/inbox/{conversationId}/reply", new { body = "Saya Agent B, lanjutkan ya." }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var conversation = await db.Conversations.FirstAsync(c => c.Id == conversationId);
        conversation.AssignedAgentId.Should().Be(agentB);

        var balasan = await db.Messages
            .Where(m => m.ConversationId == conversationId && m.Direction == MessageDirection.Out)
            .OrderBy(m => m.SentAt)
            .ToListAsync();
        balasan.Should().HaveCount(2);
        balasan[0].SentByUserId.Should().Be(agentA);
        balasan[0].Body.Should().Be("Halo, saya Agent A.");
        balasan[1].SentByUserId.Should().Be(agentB);
        balasan[1].Body.Should().Be("Saya Agent B, lanjutkan ya.");

        _factory.Fake.Terkirim.Count(t => t.To == phone).Should().Be(2);
    }

    [Fact]
    public async Task Reply_PercakapanResolved_ShouldBukaLagiMenjadiOpen()
    {
        var phone = "628100000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");
        var conversationId = await BuatPercakapanAsync(phone, "wamid-inbox-buka-lagi-" + Guid.NewGuid().ToString("N")[..8]);
        var (token, _) = await BuatTokenAgentAsync("AgentBukaLagi");
        var client = ClientDenganToken(token);

        (await client.PostAsJsonAsync($"/api/inbox/{conversationId}/status", new { status = "Resolved" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/inbox/{conversationId}/reply", new { body = "Maaf, ada info tambahan." }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Conversations.FirstAsync(c => c.Id == conversationId))
            .Status.Should().Be(ConversationStatus.Open);
    }
}
