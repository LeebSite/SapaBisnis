using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Application.Common.Interfaces;
using SapaBisnis.Application.Common.Options;

namespace SapaBisnis.Infrastructure.Jobs;

/// <summary>
/// Registrasi Hangfire (Blueprint Bab 6, Tahap 6): antrean broadcast &amp;
/// balasan AI dengan penyimpanan PostgreSQL. Bila `Hangfire:Enabled =
/// false` (integration test), tidak ada server Hangfire yang jalan dan
/// <see cref="IBackgroundJobService"/> memakai implementasi inline.
/// </summary>
public static class HangfireServiceExtensions
{
    public static IServiceCollection AddBroadcastJobs(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<BroadcastOptions>(config.GetSection("Broadcast"));

        services.AddScoped<IBroadcastJob, BroadcastJob>();
        services.AddScoped<IAiReplyJob, AiReplyJob>();

        if (config.GetValue<bool>("Hangfire:Enabled", true))
        {
            var connectionString = config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection belum dikonfigurasi.");

            services.AddHangfire(cfg => cfg
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UsePostgreSqlStorage(options => options.UseNpgsqlConnection(connectionString)));
            services.AddHangfireServer();
            services.AddScoped<IBackgroundJobService, HangfireBackgroundJobService>();
        }
        else
        {
            services.AddSingleton<IBackgroundJobService, InlineBackgroundJobService>();
        }

        return services;
    }
}
