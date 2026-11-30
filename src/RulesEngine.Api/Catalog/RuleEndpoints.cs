using RulesEngine.Application.Ports.Driven;

namespace RulesEngine.Api.Catalog;

/// <summary><c>GET /rules</c>.</summary>
internal static class RuleEndpoints
{
    public static void MapRules(this IEndpointRouteBuilder api) =>
        api.MapGet("/rules", List).Produces<RuleResponse[]>();

    private static IResult List(IRuleRegistry registry, IRuleSchemaProvider schemas) =>
        Results.Ok(registry.Rules
            .Select(rule => new RuleResponse(
                rule.Id,
                rule.DisplayName,
                rule.Description,
                rule.ContextSchemaId,
                schemas.DescribeParameters(rule),
                rule.Deprecated))
            .ToArray());
}
