using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Options;

namespace SapaBisnis.Infrastructure.Midtrans;

/// <summary>
/// Registrasi Midtrans: binding konfigurasi dan HttpClient "midtrans"
/// (sandbox atau produksi sesuai `Midtrans:IsProduction`).
/// Server Key TIDAK dicek di sini — dicek saat pertama dipakai
/// (`MidtransClient`), supaya API tetap bisa jalan tanpa Midtrans
/// saat tahap lain diuji.
/// </summary>
public static class MidtransServiceExtensions
{
    public static IServiceCollection AddMidtrans(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<MidtransOptions>(config.GetSection("Midtrans"));

        services.AddHttpClient("midtrans", (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<MidtransOptions>>().Value;
            client.BaseAddress = new Uri(options.IsProduction
                ? "https://api.midtrans.com/"
                : "https://api.sandbox.midtrans.com/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddScoped<IMidtransClient, MidtransClient>();

        return services;
    }
}
