using RulesEngine.Application.Ports.Driven;

namespace RulesEngine.Api.Catalog;

/// <summary><c>GET /context-schemas</c>.</summary>
internal static class ContextSchemaEndpoints
{
    public static void MapContextSchemas(this IEndpointRouteBuilder api) =>
        api.MapGet("/context-schemas", List).Produces<ContextSchemaResponse[]>();

    private static IResult List(IContextSchemaRegistry registry, IRuleSchemaProvider schemas) =>
        Results.Ok(registry.Schemas
            .Select(schema => new ContextSchemaResponse(schema.Id, schema.Name, schemas.DescribeContext(schema)))
            .ToArray());
}
