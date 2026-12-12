using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Permissions;
using SapaBisnis.Domain.Entities;
using SapaBisnis.Domain.Identity;
using SapaBisnis.Infrastructure.Persistence;

namespace SapaBisnis.Tests.Integration;

/// <summary>
/// Factory khusus test AI: provider palsu + AI dinyalakan (Ai:Enabled = true).
/// </summary>
public class AiAutoReplyWebApplicationFactory : InboxReplyWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Ai:Enabled"] = "true"
            });
        });
    }
}

/// <summary>
/// Test AI agent Tahap 6 end-to-end lewat webhook: jawab FAQ dari dokumen
/// toko, handoff bila di luar cakupan (AI mati + status Pending + catatan),
/// saklar AI manual, handoff manual, dan webhook yang dikirim ulang tidak
/// memicu balasan kedua.
/// </summary>
public class AiAutoReplyTests : IClassFixture<AiAutoReplyWebApplicationFactory>
{
    private readonly AiAutoReplyWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private static int _nomorUrutan;

    public AiAutoReplyTests(AiAutoReplyWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private static string NomorUnik()
        => "628500000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");

    private async Task<string> BuatTokenAgentAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var tokens = scope.ServiceProvider.GetRequiredService<ITokenService>();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        var email = $"agent-ai-{Guid.NewGuid():N}"[..40] + "@demo.id";
        var user = new AppUser { UserName = email, Email = email, FullName = "Agent AI" };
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

    private async Task BuatFaqGaransiAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!await db.FaqDocuments.AnyAsync(f => f.Question == "Apakah ada garansi produk?"))
        {
            db.FaqDocuments.Add(new FaqDocument
            {
                Question = "Apakah ada garansi produk?",
                Answer = "Ya, garansi 30 hari.",
                Keywords = "garansi, jaminan",
                IsActive = true
            });
            await db.SaveChangesAsync();
        }
    }

    private async Task<Guid> KirimPesanMasukAsync(string phone, string externalId, string body)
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

    private async Task<List<Message>> PesanAiAsync(Guid conversationId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Messages
            .Where(m => m.ConversationId == conversationId && m.Sender == MessageSender.Ai)
            .OrderBy(m => m.SentAt)
            .ToListAsync();
    }

    [Fact]
    public async Task Webhook_PertanyaanFaq_ShouldDibalasAiDariFaq()
    {
        await BuatFaqGaransiAsync();
        var phone = NomorUnik();
        var conversationId = await KirimPesanMasukAsync(
            phone, "wamid-ai-faq-" + Guid.NewGuid().ToString("N")[..8], "Apakah ada garansi produk?");

        var balasanAi = await PesanAiAsync(conversationId);
        balasanAi.Should().ContainSingle();
        balasanAi[0].Body.Should().Be("Ya, garansi 30 hari.");
        balasanAi[0].Direction.Should().Be(MessageDirection.Out);

        _factory.Fake.Terkirim.Should().Contain(t => t.To == phone && t.Body == "Ya, garansi 30 hari.");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Conversations.FirstAsync(c => c.Id == conversationId)).AiEnabled.Should().BeTrue();
    }

    [Fact]
    public async Task Webhook_DiLuarCakupan_ShouldHandoffDanMatikanAi()
    {
        var phone = NomorUnik();
        var conversationId = await KirimPesanMasukAsync(
            phone, "wamid-ai-handoff-" + Guid.NewGuid().ToString("N")[..8], "Berapa gaji karyawan toko?");

        var balasanAi = await PesanAiAsync(conversationId);
        balasanAi.Should().ContainSingle();
        balasanAi[0].Body.Should().Contain("sambungkan ke admin");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var conversation = await db.Conversations
            .Include(c => c.Notes)
            .FirstAsync(c => c.Id == conversationId);
        conversation.AiEnabled.Should().BeFalse();
        conversation.Status.Should().Be(ConversationStatus.Pending);
        conversation.Notes.Should().Contain(n => n.Body.Contains("AI menyerahkan"));
    }

    [Fact]
    public async Task Webhook_PesanSamaDuaKali_ShouldBalasanAiSekali()
    {
        await BuatFaqGaransiAsync();
        var phone = NomorUnik();
        var externalId = "wamid-ai-dedupe-" + Guid.NewGuid().ToString("N")[..8];
        var conversationId = await KirimPesanMasukAsync(phone, externalId, "Apakah ada garansi produk?");

        // Meta mengirim ulang webhook yang sama (respons pertama dianggap gagal).
        var payload = $$$"""
            {"object":"whatsapp_business_account","entry":[{"id":"123","changes":[{"field":"messages","value":{
            "messages":[{"from":"{{{phone}}}","id":"{{{externalId}}}","timestamp":"1765200000","type":"text","text":{"body":"Apakah ada garansi produk?"}}]
            }}]}]}
            """;
        var ulang = await _client.PostAsync("/api/webhooks/whatsapp/cloud",
            new StringContent(payload, Encoding.UTF8, "application/json"));
        ulang.StatusCode.Should().Be(HttpStatusCode.OK);

        (await PesanAiAsync(conversationId)).Should().ContainSingle();
    }

    [Fact]
    public async Task SaklarAi_Dimatikan_ShouldTidakAdaBalasanAiBerikutnya()
    {
        await BuatFaqGaransiAsync();
        var phone = NomorUnik();
        var conversationId = await KirimPesanMasukAsync(
            phone, "wamid-ai-saklar-" + Guid.NewGuid().ToString("N")[..8], "Apakah ada garansi produk?");
        (await PesanAiAsync(conversationId)).Should().ContainSingle();

        var client = ClientDenganToken(await BuatTokenAgentAsync());
        var matikan = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/ai", new { aiEnabled = false });
        matikan.StatusCode.Should().Be(HttpStatusCode.OK);
        var detail = JsonDocument.Parse(await matikan.Content.ReadAsStringAsync()).RootElement;
        detail.GetProperty("aiEnabled").GetBoolean().Should().BeFalse();

        await KirimPesanMasukAsync(
            phone, "wamid-ai-saklar-2-" + Guid.NewGuid().ToString("N")[..8], "Apakah ada garansi produk?");

        (await PesanAiAsync(conversationId)).Should().ContainSingle();
    }

    [Fact]
    public async Task HandoffManual_ShouldMatikanAiDanJadiPending()
    {
        await BuatFaqGaransiAsync();
        var phone = NomorUnik();
        var conversationId = await KirimPesanMasukAsync(
            phone, "wamid-ai-handoff-manual-" + Guid.NewGuid().ToString("N")[..8], "Apakah ada garansi produk?");
        (await PesanAiAsync(conversationId)).Should().ContainSingle();

        var client = ClientDenganToken(await BuatTokenAgentAsync());
        var response = await client.PostAsJsonAsync($"/api/inbox/{conversationId}/handoff", new { reason = "Pelanggan marah" });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var conversation = await db.Conversations
            .Include(c => c.Notes)
            .FirstAsync(c => c.Id == conversationId);
        conversation.AiEnabled.Should().BeFalse();
        conversation.Status.Should().Be(ConversationStatus.Pending);
        conversation.Notes.Should().Contain(n => n.Body.Contains("Agent mengambil alih"));
    }
}
