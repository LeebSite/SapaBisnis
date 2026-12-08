using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SapaBisnis.Application.Common.Behaviors;
using SapaBisnis.Application.Common.Features;
using SapaBisnis.Application.Common.Interfaces;

namespace SapaBisnis.Application.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
        });

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddSingleton<IFeatureGate, CoreFeatureGate>();
        return services;
    }
}
