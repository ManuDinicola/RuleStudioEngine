using RulesEngine.Application;

namespace RulesEngine.Api;

/// <summary><c>GET /rules</c>.</summary>
internal static class RuleEndpoints
{
    public static void MapRules(this IEndpointRouteBuilder api) =>
        api.MapGet("/rules", List).Produces<RuleResponse[]>();

    private static IResult List(IRuleRegistry registry, IRuleSchemaProvider schemas) =>
        Results.Ok(registry.Rules
            .Select(rule =>
            {
                var schema = schemas.Describe(rule);
                return new RuleResponse(rule.Id, rule.Description, schema.Input, schema.Parameters);
            })
            .ToArray());
}
