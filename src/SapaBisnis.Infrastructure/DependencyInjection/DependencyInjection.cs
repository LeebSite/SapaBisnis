using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Domain.Identity;
using SapaBisnis.Infrastructure.Persistence;
using SapaBisnis.Infrastructure.Persistence.Seed;
using SapaBisnis.Infrastructure.Ai;
using SapaBisnis.Infrastructure.Jobs;
using SapaBisnis.Infrastructure.Midtrans;
using SapaBisnis.Infrastructure.Services;
using SapaBisnis.Infrastructure.WhatsApp;

namespace SapaBisnis.Infrastructure.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection belum dikonfigurasi.");

        services.AddDbContext<AppDbContext>(options =>
            // PostgreSQL (lihat docker-compose.yml).
            options.UseNpgsql(connectionString, b =>
                b.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddIdentity<AppUser, AppRole>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredLength = 8;
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders();

        var jwtSecret = config["Jwt:Secret"]
            ?? throw new InvalidOperationException("Jwt:Secret belum dikonfigurasi. Isi di appsettings / environment.");

        // Gagal cepat dengan pesan yang jelas kalau secret masih placeholder
        // atau terlalu pendek — jangan sampai aplikasi jalan dengan secret lemah.
        if (jwtSecret.Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:Secret harus diisi secret acak minimal 32 karakter via " +
                "appsettings.Development.json atau environment Jwt__Secret. " +
                "Jangan pakai placeholder di appsettings.json.");
        }

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = config["Jwt:Issuer"],
                ValidAudience = config["Jwt:Audience"],
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
                ClockSkew = TimeSpan.Zero
            };
        });

        // Satu policy per permission. Nama policy sama dengan key permission,
        // dan mensyaratkan claim "permission" dengan nilai tersebut di JWT.
        // Daftar permission-nya satu sumber kebenaran di SeedData.PermissionKeys.
        services.AddAuthorization(options =>
        {
            foreach (var permission in SeedData.PermissionKeys)
            {
                options.AddPolicy(permission, policy =>
                    policy.RequireClaim("permission", permission));
            }
        });
        services.AddHttpContextAccessor();
        services.AddSingleton<IDateTimeService, DateTimeService>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddWhatsApp(config);
        services.AddMidtrans(config);
        // Hangfire (Tahap 6): antrean broadcast & balasan AI.
        services.AddBroadcastJobs(config);
        // AI agent (Tahap 6): provider rule (bawaan) atau openai.
        services.AddAiServices(config);

        return services;
    }
}
