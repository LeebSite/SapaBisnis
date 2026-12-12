using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using SapaBisnis.Api.Services;
using SapaBisnis.Application.Common.Interfaces;

namespace SapaBisnis.Api.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddApiServices(
        this IServiceCollection services,
        IConfiguration config,
        bool isDevelopment)
    {
        services.AddControllers();
        services.AddEndpointsApiExplorer();
        services.AddOpenApi();
        services.AddHealthChecks();
        services.AddSignalR();

        // Siaran inbox realtime untuk job latar (balasan AI Tahap 6).
        services.AddScoped<IInboxNotifier, SignalRInboxNotifier>();

        // CORS dari konfigurasi "Cors:AllowedOrigins".
        // Di Development, kalau daftarnya kosong, baru dilonggarkan
        // ke semua origin. Di luar Development, daftar kosong berarti
        // tidak ada origin yang diizinkan (fail closed).
        var allowedOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options =>
        {
            options.AddPolicy("Default", policy =>
            {
                if (allowedOrigins.Length > 0)
                {
                    policy.WithOrigins(allowedOrigins);
                    // SignalR di browser butuh kredensial; hanya aman dipakai
                    // bersama daftar origin eksplisit di atas, bukan AllowAnyOrigin.
                    policy.AllowCredentials();
                }
                else if (isDevelopment)
                {
                    policy.AllowAnyOrigin();
                }

                policy.AllowAnyHeader().AllowAnyMethod();
            });
        });

        // Rate limiting auth: 5 percobaan per menit per IP.
        // "login" dipakai Login dan Refresh, "register" untuk Register.
        services.AddRateLimiter(options =>
        {
            options.AddFixedWindowLimiter("login", limiter =>
            {
                limiter.PermitLimit = 5;
                limiter.Window = TimeSpan.FromMinutes(1);
                limiter.QueueLimit = 0;
            });
            options.AddFixedWindowLimiter("register", limiter =>
            {
                limiter.PermitLimit = 5;
                limiter.Window = TimeSpan.FromMinutes(1);
                limiter.QueueLimit = 0;
            });
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        });

        return services;
    }
}
