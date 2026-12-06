using FluentValidation;
using LeagueOfKnowledge.Application.Analysis;
using LeagueOfKnowledge.Application.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace LeagueOfKnowledge.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(assembly);
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        services.AddScoped<AccountAnalysisLoader>();

        return services;
    }
}
