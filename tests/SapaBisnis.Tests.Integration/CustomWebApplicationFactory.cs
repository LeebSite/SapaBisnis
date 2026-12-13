using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SapaBisnis.Infrastructure.Persistence;

namespace SapaBisnis.Tests.Integration;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    // Nama database unik per instance factory. Nama tetap ("TestDb")
    // membuat semua kelas test yang jalan paralel berbagi satu store
    // InMemory yang sama: seed admin balapan membuat user admin dobel,
    // lalu FindByEmailAsync (SingleOrDefault) meledak dengan
    // "Sequence contains more than one element". Internal service
    // provider terpisah per factory mencegah cache model/store EF Core
    // ikut terbagi antar instance.
    private readonly string _dbName = $"TestDb-{Guid.NewGuid():N}";
    private readonly IServiceProvider _efInternalServiceProvider =
        new ServiceCollection().AddEntityFrameworkInMemoryDatabase().BuildServiceProvider();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // UseSetting mengalir ke WebApplicationBuilder.Configuration pada
        // minimal hosting; ConfigureAppConfiguration saja tidak terbaca
        // saat Program.cs menjalankan AddInfrastructure, sehingga secret
        // test di bawah tidak pernah sampai dan placeholder terpakai.
        // Secret ini dummy khusus test, bukan secret produksi.
        builder.UseSetting("Jwt:Secret", "TEST_SECRET_MIN_32_CHARACTERS_LONG_FOR_INTEGRATION_ONLY_123456");
        builder.UseSetting("Jwt:Issuer", "SapaBisnis");
        builder.UseSetting("Jwt:Audience", "SapaBisnis");
        builder.UseSetting("Seed:AdminPassword", "Admin123!");
        builder.UseSetting("WhatsApp:Provider", "cloud");
        builder.UseSetting("WhatsApp:CloudToken", "test-cloud-token");
        builder.UseSetting("WhatsApp:CloudPhoneNumberId", "999");
        builder.UseSetting("WhatsApp:VerifyToken", "uji-verify-token");
        builder.UseSetting("Hangfire:Enabled", "false");
        builder.UseSetting("Ai:Provider", "rule");
        builder.UseSetting("Ai:Enabled", "false");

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
                ["WhatsApp:VerifyToken"] = "uji-verify-token",
                // Hangfire Tahap 6: mati di test — job jalan inline supaya
                // hasilnya bisa diperiksa langsung setelah request.
                ["Hangfire:Enabled"] = "false",
                // AI Tahap 6: provider rule (tanpa kunci) di test.
                ["Ai:Provider"] = "rule",
                // AI mati di test umum supaya balasan otomatis tidak
                // mengotori test webhook/inbox lama; test AI memakai
                // factory sendiri dengan Ai:Enabled = true.
                ["Ai:Enabled"] = "false"
            });
        });

        builder.ConfigureServices(services =>
        {
            // Ganti PostgreSQL dengan InMemory supaya test tidak butuh database nyata.
            // EF Core menyimpan konfigurasi provider (UseNpgsql dari
            // AddInfrastructure) di IDbContextOptionsConfiguration<AppDbContext>;
            // descriptor itu wajib ikut dibersihkan, kalau tidak provider
            // Npgsql dan InMemory terdaftar bersamaan dan EF Core menolak
            // ("Only a single database provider can be registered").
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<AppDbContext>();
            services.AddDbContext<AppDbContext>(options => options
                .UseInMemoryDatabase(_dbName)
                .UseInternalServiceProvider(_efInternalServiceProvider));
        });
    }
}
