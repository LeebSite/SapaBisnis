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
/// Test endpoint Kontak &amp; Pipeline Tahap 3 (tanpa database nyata):
/// CRUD kontak (termasuk nomor duplikat 409 dan soft delete), daftar
/// (cari nama/nomor, filter label), detail kontak + riwayat chat per
/// kontak, papan kanban, tahap CRUD + reorder, kartu deal CRUD + pindah
/// tahap + riwayat, dan otorisasi. Token dibuat langsung lewat
/// ITokenService supaya test tidak kena rate limit login (5/menit).
/// </summary>
public class ContactsPipelineTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private static int _nomorUrutan;

    public ContactsPipelineTests(CustomWebApplicationFactory factory)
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
        => "628200000" + Interlocked.Increment(ref _nomorUrutan).ToString("D4");

    private async Task<JsonElement> BuatKontakAsync(HttpClient client, string phone, string? nama = "Pelanggan Uji")
    {
        var response = await client.PostAsJsonAsync("/api/contacts", new
        {
            phoneNumber = phone,
            name = nama,
            source = "manual",
            optInBroadcast = true,
            labels = new[] { "vip" }
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private async Task<JsonElement> MuatPapanAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/pipeline/board");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private async Task<Guid> BuatPercakapanAsync(string phone, string externalId)
    {
        var payload = $$$"""
            {"object":"whatsapp_business_account","entry":[{"id":"123","changes":[{"field":"messages","value":{
            "messages":[{"from":"{{{phone}}}","id":"{{{externalId}}}","timestamp":"1765200000","type":"text","text":{"body":"Halo, mau order"}}]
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
    public async Task Kontak_TanpaToken_ShouldReturn401()
    {
        var response = await _client.GetAsync("/api/contacts");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var board = await _client.GetAsync("/api/pipeline/board");
        board.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Kontak_BuatDuplikat_ShouldReturn409()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var phone = NomorUnik();
        await BuatKontakAsync(client, phone);

        var duplikat = await client.PostAsJsonAsync("/api/contacts", new
        {
            phoneNumber = phone,
            name = "Duplikat",
            source = "manual",
            optInBroadcast = false,
            labels = Array.Empty<string>()
        });
        duplikat.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Kontak_CariDanFilterLabel_ShouldReturnYangCocok()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var phone = NomorUnik();
        await BuatKontakAsync(client, phone, "Sari Pelanggan");

        var cari = await client.GetAsync($"/api/contacts?search=Sari&pageSize=50");
        cari.StatusCode.Should().Be(HttpStatusCode.OK);
        var cariJson = JsonDocument.Parse(await cari.Content.ReadAsStringAsync());
        cariJson.RootElement.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("phoneNumber").GetString())
            .Should().Contain(phone);

        var label = await client.GetAsync("/api/contacts?label=vip&pageSize=50");
        label.StatusCode.Should().Be(HttpStatusCode.OK);
        var labelJson = JsonDocument.Parse(await label.Content.ReadAsStringAsync());
        labelJson.RootElement.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("phoneNumber").GetString())
            .Should().Contain(phone);
    }

    [Fact]
    public async Task Kontak_Detail_ShouldReturnRiwayatChatDanDeal()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var phone = NomorUnik();
        var kontak = await BuatKontakAsync(client, phone);
        var kontakId = kontak.GetProperty("id").GetGuid();

        await BuatPercakapanAsync(phone, "wamid-kontak-" + Guid.NewGuid().ToString("N")[..8]);

        var papan = await MuatPapanAsync(client);
        var tahapId = papan.GetProperty("columns")[0].GetProperty("stageId").GetGuid();
        var deal = await client.PostAsJsonAsync("/api/pipeline/deals", new
        {
            contactId = kontakId,
            pipelineStageId = tahapId,
            title = "Order pertama",
            value = 150000m,
            notes = (string?)null
        });
        deal.StatusCode.Should().Be(HttpStatusCode.Created);

        var response = await client.GetAsync($"/api/contacts/{kontakId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        json.GetProperty("conversations").GetArrayLength().Should().BeGreaterThan(0);
        json.GetProperty("conversations")[0].GetProperty("messages")[0].GetProperty("body").GetString()
            .Should().Be("Halo, mau order");
        json.GetProperty("deals").GetArrayLength().Should().Be(1);
        json.GetProperty("deals")[0].GetProperty("title").GetString().Should().Be("Order pertama");
    }

    [Fact]
    public async Task Kontak_Hapus_ShouldSoftDeleteDanDetail404()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var kontak = await BuatKontakAsync(client, NomorUnik());
        var kontakId = kontak.GetProperty("id").GetGuid();

        var hapus = await client.DeleteAsync($"/api/contacts/{kontakId}");
        hapus.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var detail = await client.GetAsync($"/api/contacts/{kontakId}");
        detail.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Pipeline_Papan_ShouldReturnTahapDefaultSeed()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var papan = await MuatPapanAsync(client);
        var nama = papan.GetProperty("columns").EnumerateArray()
            .Select(c => c.GetProperty("stageName").GetString()).ToList();
        nama.Should().Contain(new[] { "Lead", "Order", "Lunas", "Terkirim" });
    }

    [Fact]
    public async Task Pipeline_PindahKartu_ShouldTercatatRiwayat()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var kontak = await BuatKontakAsync(client, NomorUnik());
        var kontakId = kontak.GetProperty("id").GetGuid();

        var papan = await MuatPapanAsync(client);
        var kolom = papan.GetProperty("columns");
        var tahapAsal = kolom[0].GetProperty("stageId").GetGuid();
        var tahapTujuan = kolom[1].GetProperty("stageId").GetGuid();

        var deal = await client.PostAsJsonAsync("/api/pipeline/deals", new
        {
            contactId = kontakId,
            pipelineStageId = tahapAsal,
            title = "Order pindah tahap",
            value = 50000m,
            notes = (string?)null
        });
        deal.StatusCode.Should().Be(HttpStatusCode.Created);
        var dealId = JsonDocument.Parse(await deal.Content.ReadAsStringAsync())
            .RootElement.GetProperty("id").GetGuid();

        var pindah = await client.PostAsJsonAsync($"/api/pipeline/deals/{dealId}/move", new
        {
            toPipelineStageId = tahapTujuan,
            position = (int?)null
        });
        pindah.StatusCode.Should().Be(HttpStatusCode.OK);

        var detail = await client.GetAsync($"/api/pipeline/deals/{dealId}");
        detail.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = JsonDocument.Parse(await detail.Content.ReadAsStringAsync()).RootElement;
        json.GetProperty("deal").GetProperty("pipelineStageId").GetGuid().Should().Be(tahapTujuan);
        var riwayat = json.GetProperty("history");
        riwayat.GetArrayLength().Should().BeGreaterThanOrEqualTo(1);
        riwayat[0].GetProperty("toStageName").GetString()
            .Should().Be(kolom[1].GetProperty("stageName").GetString());
    }

    [Fact]
    public async Task Pipeline_HapusTahapBerisiKartu_ShouldReturn409()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var kontak = await BuatKontakAsync(client, NomorUnik());
        var papan = await MuatPapanAsync(client);
        var tahapId = papan.GetProperty("columns")[0].GetProperty("stageId").GetGuid();

        var deal = await client.PostAsJsonAsync("/api/pipeline/deals", new
        {
            contactId = kontak.GetProperty("id").GetGuid(),
            pipelineStageId = tahapId,
            title = "Kartu penghalang",
            value = 10000m,
            notes = (string?)null
        });
        deal.StatusCode.Should().Be(HttpStatusCode.Created);

        var hapus = await client.DeleteAsync($"/api/pipeline/stages/{tahapId}");
        hapus.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Pipeline_Reorder_ShouldUbahUrutanKolom()
    {
        var client = ClientDenganToken(await BuatTokenAdminAsync());
        var papan = await MuatPapanAsync(client);
        var ids = papan.GetProperty("columns").EnumerateArray()
            .Select(c => c.GetProperty("stageId").GetGuid()).Reverse().ToList();

        var reorder = await client.PostAsJsonAsync("/api/pipeline/stages/reorder", new { stageIds = ids });
        reorder.StatusCode.Should().Be(HttpStatusCode.OK);

        var papanBaru = await MuatPapanAsync(client);
        papanBaru.GetProperty("columns")[0].GetProperty("stageId").GetGuid().Should().Be(ids[0]);
    }
}
