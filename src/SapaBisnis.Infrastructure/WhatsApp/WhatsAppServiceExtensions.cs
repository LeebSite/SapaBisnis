using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Options;

namespace SapaBisnis.Infrastructure.WhatsApp;

/// <summary>
/// Registrasi WhatsApp: binding konfigurasi, HttpClient per provider,
/// dan pemilihan implementasi IWhatsAppProvider dari "WhatsApp:Provider".
/// Provider yang tidak dikenal atau konfigurasinya belum diisi akan gagal
/// cepat (fail fast) dengan pesan yang jelas saat pertama dipakai.
/// </summary>
public static class WhatsAppServiceExtensions
{
    public static IServiceCollection AddWhatsApp(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<WhatsAppOptions>(config.GetSection("WhatsApp"));

        services.AddHttpClient("whatsapp-cloud", client =>
        {
            client.BaseAddress = new Uri("https://graph.facebook.com/v21.0/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddHttpClient("whatsapp-evolution", (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<WhatsAppOptions>>().Value;
            var baseUrl = string.IsNullOrWhiteSpace(options.EvolutionUrl)
                ? "http://localhost:8082"
                : options.EvolutionUrl;
            client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddScoped<IWhatsAppProvider>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<WhatsAppOptions>>().Value;
            var provider = (options.Provider ?? "cloud").Trim().ToLowerInvariant();

            return provider switch
            {
                "cloud" => CreateCloud(sp, options),
                "evolution" => CreateEvolution(sp, options),
                _ => throw new InvalidOperationException(
                    $"WhatsApp:Provider '{options.Provider}' tidak dikenal. Isi \"cloud\" atau \"evolution\" di konfigurasi.")
            };
        });

        return services;
    }

    private static CloudWhatsAppProvider CreateCloud(IServiceProvider sp, WhatsAppOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.CloudToken) || options.CloudToken == "CHANGE_ME")
        {
            throw new InvalidOperationException(
                "WhatsApp:CloudToken belum diisi. Isi WHATSAPP_CLOUD_TOKEN di .env (lihat .env.example).");
        }

        if (string.IsNullOrWhiteSpace(options.CloudPhoneNumberId))
        {
            throw new InvalidOperationException(
                "WhatsApp:CloudPhoneNumberId belum diisi. Isi WHATSAPP_CLOUD_PHONE_NUMBER_ID di .env (lihat .env.example).");
        }

        return ActivatorUtilities.CreateInstance<CloudWhatsAppProvider>(sp);
    }

    private static EvolutionWhatsAppProvider CreateEvolution(IServiceProvider sp, WhatsAppOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.EvolutionApiKey) || options.EvolutionApiKey == "CHANGE_ME")
        {
            throw new InvalidOperationException(
                "WhatsApp:EvolutionApiKey belum diisi. Isi EVOLUTION_API_KEY di .env (lihat .env.example).");
        }

        return ActivatorUtilities.CreateInstance<EvolutionWhatsAppProvider>(sp);
    }
}
