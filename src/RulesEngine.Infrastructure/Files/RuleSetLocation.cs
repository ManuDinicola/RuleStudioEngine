using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RulesEngine.Infrastructure.Configuration;

namespace RulesEngine.Infrastructure.Files;

/// <summary>The configured rule-set folder.</summary>
internal sealed class RuleSetLocation(IOptions<RulesEngineOptions> options, IHostEnvironment environment)
{
    /// <summary>Full path; a relative setting starts at the content root.</summary>
    public string Folder => Path.GetFullPath(options.Value.RuleSetsPath, environment.ContentRootPath);
}
