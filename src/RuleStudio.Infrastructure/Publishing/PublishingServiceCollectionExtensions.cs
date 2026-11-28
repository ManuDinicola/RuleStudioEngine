using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Application.Publishing;

namespace RuleStudio.Infrastructure.Publishing;

/// <summary>Registers publishing and the changes to versions.</summary>
public static class PublishingServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="PublishService"/>, <see cref="VersionService"/> and <see cref="BrokenVersionCheck"/>. Needs the
    /// rule sets, the conditions and testing; the host also provides the <see cref="PublishPolicy"/>.
    /// </summary>
    public static IServiceCollection AddPublishing(this IServiceCollection services)
    {
        services.AddSingleton<PublishMetrics>();
        services.AddSingleton<BrokenVersionCache>();
        services.AddScoped<BrokenVersionCheck>();
        services.AddScoped<PublishService>();
        services.AddScoped<VersionService>();
        return services;
    }
}
