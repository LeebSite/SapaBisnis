using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Application.Common.Interfaces;

namespace SapaBisnis.Infrastructure.Ai;

/// <summary>
/// Registrasi AI agent (Blueprint Bab 6, Tahap 6): provider dipilih dari
/// `Ai:Provider` — "rule" (bawaan, tanpa kunci) atau "openai" (Semantic
/// Kernel, butuh AI_API_KEY). Provider yang tidak dikenal atau kunci yang
/// kosong untuk openai membuat aplikasi gagal cepat saat startup dengan
/// pesan yang jelas, supaya tidak jalan diam-diam tanpa AI.
/// </summary>
public static class AiServiceExtensions
{
    public static IServiceCollection AddAiServices(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<Application.Common.Options.AiOptions>(config.GetSection("Ai"));

        var provider = (config["Ai:Provider"] ?? "rule").Trim().ToLowerInvariant();
        if (provider == "openai")
        {
            if (string.IsNullOrWhiteSpace(config["Ai:ApiKey"]))
            {
                throw new InvalidOperationException(
                    "Ai:ApiKey belum diisi. Isi AI_API_KEY di .env untuk provider openai " +
                    "(atau pakai provider rule yang tidak butuh kunci).");
            }

            services.AddSingleton<IAiAgentService, SemanticKernelAiAgentService>();
        }
        else if (provider == "rule")
        {
            services.AddSingleton<IAiAgentService, RuleBasedAiAgentService>();
        }
        else
        {
            throw new InvalidOperationException(
                $"Ai:Provider '{provider}' tidak dikenal. Isi \"rule\" atau \"openai\" di konfigurasi.");
        }

        return services;
    }
}
