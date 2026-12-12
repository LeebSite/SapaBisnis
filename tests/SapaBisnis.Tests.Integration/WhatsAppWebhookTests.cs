using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Infrastructure.Persistence;

namespace SapaBisnis.Tests.Integration;

/// <summary>
/// Test webhook Tahap 1: verifikasi token Meta, pesan Cloud + Evolution
/// tersimpan sebagai Contact/Conversation/Message, dan dedupe.
/// ID eksternal dibuat unik per test agar tidak bentrok dengan test lain
/// yang memakai database InMemory yang sama ("TestDb").
/// </summary>
public class WhatsAppWebhookTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public WhatsAppWebhookTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Verify_DenganTokenBenar_ShouldReturnChallenge()
    {
        var response = await _client.GetAsync(
            "/api/webhooks/whatsapp?hub.mode=subscribe&hub.verify_token=uji-verify-token&hub.challenge=abc123");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("abc123");
    }

    [Fact]
    public async Task Verify_DenganTokenSalah_ShouldReturn403()
    {
        var response = await _client.GetAsync(
            "/api/webhooks/whatsapp?hub.mode=subscribe&hub.verify_token=token-salah&hub.challenge=abc123");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CloudWebhook_PesanTeks_ShouldSimpanContactConversationMessage()
    {
        var externalId = "wamid.tahap1-" + Guid.NewGuid().ToString("N")[..8];
        var payload = $$$"""
            {"object":"whatsapp_business_account","entry":[{"id":"123","changes":[{"field":"messages","value":{
            "messaging_product":"whatsapp",
            "contacts":[{"profile":{"name":"Budi"},"wa_id":"6281234567890"}],
            "messages":[{"from":"6281234567890","id":"{{{externalId}}}","timestamp":"1765200000","type":"text","text":{"body":"Halo, ada stok?"}}]
            }}]}]}
            """;

        var response = await _client.PostAsync("/api/webhooks/whatsapp/cloud",
            new StringContent(payload, Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var message = await db.Messages.FirstOrDefaultAsync(m => m.ExternalId == externalId);
        message.Should().NotBeNull();
        message!.Body.Should().Be("Halo, ada stok?");
        message.Provider.Should().Be("cloud");
        message.Direction.Should().Be(SapaBisnis.Domain.Entities.MessageDirection.In);

        var conversation = await db.Conversations.FirstOrDefaultAsync(c => c.Id == message.ConversationId);
        conversation.Should().NotBeNull();

        var contact = await db.Contacts.FirstOrDefaultAsync(c => c.Id == conversation!.ContactId);
        contact.Should().NotBeNull();
        contact!.PhoneNumber.Should().Be("6281234567890");
        contact.Name.Should().Be("Budi");
    }

    [Fact]
    public async Task CloudWebhook_PesanSamaDuaKali_ShouldSimpanSekali()
    {
        var externalId = "wamid.tahap1-dedupe-" + Guid.NewGuid().ToString("N")[..8];
        var payload = $$$"""
            {"object":"whatsapp_business_account","entry":[{"id":"123","changes":[{"field":"messages","value":{
            "messages":[{"from":"6281299998888","id":"{{{externalId}}}","timestamp":"1765200000","type":"text","text":{"body":"Pesan duplikat"}}]
            }}]}]}
            """;
        var content = new StringContent(payload, Encoding.UTF8, "application/json");

        (await _client.PostAsync("/api/webhooks/whatsapp/cloud", content)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _client.PostAsync("/api/webhooks/whatsapp/cloud",
            new StringContent(payload, Encoding.UTF8, "application/json"))).StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Messages.CountAsync(m => m.ExternalId == externalId)).Should().Be(1);
    }

    [Fact]
    public async Task CloudWebhook_HanyaStatus_ShouldReturn200TanpaPesan()
    {
        var payload = """
            {"object":"whatsapp_business_account","entry":[{"id":"123","changes":[{"field":"messages","value":{
            "statuses":[{"id":"wamid.status-1","status":"delivered","recipient_id":"6281234567890"}]
            }}]}]}
            """;

        var response = await _client.PostAsync("/api/webhooks/whatsapp/cloud",
            new StringContent(payload, Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task EvolutionWebhook_MessagesUpsert_ShouldSimpanPesan()
    {
        var externalId = "evo-tahap1-" + Guid.NewGuid().ToString("N")[..8];
        var payload = $$$"""
            {"event":"messages.upsert","instance":"default","data":{
            "key":{"remoteJid":"6287776665555@s.whatsapp.net","fromMe":false,"id":"{{{externalId}}}"},
            "pushName":"Sari",
            "message":{"conversation":"Halo dari Evolution"},
            "messageTimestamp":"1765200000"}}
            """;

        var response = await _client.PostAsync("/api/webhooks/whatsapp/evolution",
            new StringContent(payload, Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var message = await db.Messages.FirstOrDefaultAsync(m => m.ExternalId == externalId);
        message.Should().NotBeNull();
        message!.Body.Should().Be("Halo dari Evolution");
        message.Provider.Should().Be("evolution");
    }

    [Fact]
    public void ProviderSelection_KonfigurasiCloud_ShouldResolveCloudProvider()
    {
        using var scope = _factory.Services.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredService<IWhatsAppProvider>();

        provider.ProviderName.Should().Be("cloud");
        provider.GetType().Name.Should().Be("CloudWhatsAppProvider");
    }
}
