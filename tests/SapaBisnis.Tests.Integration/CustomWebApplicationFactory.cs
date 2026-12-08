using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SapaBisnis.Infrastructure.Persistence;

namespace SapaBisnis.Tests.Integration;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            // Secret test yang panjang, hanya untuk integration test.
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "TEST_SECRET_MIN_32_CHARACTERS_LONG_FOR_INTEGRATION_ONLY_123456",
                ["Jwt:Issuer"] = "SapaBisnis",
                ["Jwt:Audience"] = "SapaBisnis",
                ["Seed:AdminPassword"] = "Admin123!",
                // WhatsApp Tahap 1: token verify untuk uji webhook.
                ["WhatsApp:Provider"] = "cloud",
                ["WhatsApp:CloudToken"] = "test-cloud-token",
                ["WhatsApp:CloudPhoneNumberId"] = "999",
                ["WhatsApp:VerifyToken"] = "uji-verify-token"
            });
        });

        builder.ConfigureServices(services =>
        {
            // Ganti SQL Server dengan InMemory supaya test tidak butuh database nyata.
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase("TestDb"));
        });
    }
}
