using Microsoft.AspNetCore.Http.HttpResults;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Ports;

namespace RuleStudio.Api.Catalog;

/// <summary>What rule sets can be built from, as the engine reports it.</summary>
internal static class CatalogEndpoints
{
    public static RouteGroupBuilder MapCatalog(this RouteGroupBuilder api)
    {
        var catalog = api.MapGroup("/catalog")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status502BadGateway);
        catalog.MapGet("/code-rules", GetCodeRules)
            .WithName("GetCodeRules")
            .WithSummary("The C# rules of the engine, and how often each is used.");
        catalog.MapGet("/context-schemas", GetContextSchemas)
            .WithName("GetContextSchemas")
            .WithSummary("The context schemas of the engine.");
        return api;
    }

    private static async Task<Ok<CodeRuleResponse[]>> GetCodeRules(
        IEngineClient engine, ICodeRuleUsage usage, CancellationToken ct)
    {
        var rules = await engine.GetCodeRulesAsync(ct).ConfigureAwait(false);
        var counts = await usage.CountAsync(ct).ConfigureAwait(false);
        return TypedResults.Ok(rules
            .Select(rule => new CodeRuleResponse(
                rule.Id,
                rule.DisplayName,
                rule.Description,
                rule.ContextSchema,
                rule.ParameterSchema,
                rule.Deprecated,
                counts.GetValueOrDefault(rule.Id)))
            .ToArray());
    }

    private static async Task<Ok<ContextSchemaResponse[]>> GetContextSchemas(
        IEngineClient engine, CancellationToken ct)
    {
        var schemas = await engine.GetContextSchemasAsync(ct).ConfigureAwait(false);
        return TypedResults.Ok(schemas
            .Select(schema => new ContextSchemaResponse(schema.Id, schema.Name, schema.JsonSchema))
            .ToArray());
    }
}
