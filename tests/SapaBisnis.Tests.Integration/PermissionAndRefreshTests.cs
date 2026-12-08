using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace SapaBisnis.Tests.Integration;

// Membuktikan perbaikan Batch 1 secara end-to-end:
// 1. Refresh token berhasil, token baru tetap membawa permission.
// 2. User biasa (hanya products.read) ditolak 403 saat membuat produk,
//    sedangkan admin berhasil 201.
public class PermissionAndRefreshTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public PermissionAndRefreshTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private static async Task<(string AccessToken, string RefreshToken)> LoginAsync(
        HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        return (
            json.GetProperty("accessToken").GetString()!,
            json.GetProperty("refreshToken").GetString()!);
    }

    private static async Task<string> RegisterUserAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Pengguna Biasa",
            email,
            password = "User1234"
        });
        response.EnsureSuccessStatusCode();
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        return json.GetProperty("accessToken").GetString()!;
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string token)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    [Fact]
    public async Task Refresh_WithValidToken_ShouldReturnNewTokensAndKeepPermissions()
    {
        var (_, refreshToken) = await LoginAsync(_client, "admin@demo.id", "Admin123!");

        var refreshResponse = await _client.PostAsJsonAsync(
            "/api/auth/refresh", new { refreshToken });
        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = JsonDocument.Parse(await refreshResponse.Content.ReadAsStringAsync()).RootElement;
        var newAccessToken = json.GetProperty("accessToken").GetString()!;
        var newRefreshToken = json.GetProperty("refreshToken").GetString()!;
        newRefreshToken.Should().NotBe(refreshToken);

        // Token baru hasil refresh harus tetap bisa membaca produk:
        // permission products.read harus ikut terbawa, bukan hilang.
        var productsResponse = await _client.SendAsync(
            Authorized(HttpMethod.Get, "/api/products", newAccessToken));
        productsResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Refresh token lama sudah di-revoke (rotasi), tidak bisa dipakai lagi.
        var reuseResponse = await _client.PostAsJsonAsync(
            "/api/auth/refresh", new { refreshToken });
        reuseResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateProduct_AsRegularUser_ShouldReturn403_AndAsAdmin_ShouldSucceed()
    {
        var userEmail = $"user-{Guid.NewGuid():N}@demo.id";
        var userToken = await RegisterUserAsync(_client, userEmail);

        // User biasa boleh membaca produk (products.read).
        var listResponse = await _client.SendAsync(
            Authorized(HttpMethod.Get, "/api/products", userToken));
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Tapi tidak boleh membuat produk (tidak punya products.create).
        var request = Authorized(HttpMethod.Post, "/api/products", userToken);
        request.Content = JsonContent.Create(new
        {
            name = "Kopi Test",
            description = "Kopi untuk test",
            price = 15000,
            stock = 10,
            isAvailable = true
        });
        var forbidden = await _client.SendAsync(request);
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Admin boleh membuat produk.
        var (adminToken, _) = await LoginAsync(_client, "admin@demo.id", "Admin123!");
        var adminRequest = Authorized(HttpMethod.Post, "/api/products", adminToken);
        adminRequest.Content = JsonContent.Create(new
        {
            name = "Kopi Test",
            description = "Kopi untuk test",
            price = 15000,
            stock = 10,
            isAvailable = true
        });
        var created = await _client.SendAsync(adminRequest);
        created.StatusCode.Should().Be(HttpStatusCode.Created);

        var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement;
        var productId = createdJson.GetProperty("id").GetString()!;

        // User biasa bisa membaca produk yang baru dibuat admin.
        var getResponse = await _client.SendAsync(
            Authorized(HttpMethod.Get, $"/api/products/{productId}", userToken));
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
