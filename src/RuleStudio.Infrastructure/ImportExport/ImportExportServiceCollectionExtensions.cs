using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Application.Audit;
using RuleStudio.Application.ImportExport;
using RuleStudio.Application.Ports;
using RuleStudio.Infrastructure.Audit;

namespace RuleStudio.Infrastructure.ImportExport;

/// <summary>Registers export, import and the audit log.</summary>
public static class ImportExportServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="ExportService"/>, <see cref="ImportService"/> and <see cref="AuditService"/> with its reader,
    /// scoped over the request's database context. What they need comes with <c>AddRuleSets</c> and
    /// <c>AddConditions</c>.
    /// </summary>
    public static IServiceCollection AddImportExport(this IServiceCollection services)
    {
        services.AddScoped<ExportService>();
        services.AddScoped<ImportService>();
        services.AddScoped<IAuditReader, AuditReader>();
        services.AddScoped<AuditService>();
        return services;
    }
}
