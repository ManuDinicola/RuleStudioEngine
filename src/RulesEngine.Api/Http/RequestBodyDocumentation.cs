using Microsoft.OpenApi;

namespace RulesEngine.Api.Http;

/// <summary>
/// Describes in the OpenAPI document what is read by hand. Declaring a body with <c>Accepts</c> would also make
/// routing reject other content types before the size check, without problem details.
/// </summary>
internal static class RequestBodyDocumentation
{
    public static RouteHandlerBuilder DocumentsIntegerQuery(this RouteHandlerBuilder endpoint, string name) =>
        endpoint.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            var parameter = operation.Parameters!.OfType<OpenApiParameter>().Single(item => item.Name == name);
            parameter.Schema = new OpenApiSchema
            {
                Type = JsonSchemaType.Integer,
                Format = "int32",
                Minimum = "1",
            };
            return Task.CompletedTask;
        });

    public static RouteHandlerBuilder DocumentsBody<T>(this RouteHandlerBuilder endpoint) =>
        endpoint.AddOpenApiOperationTransformer(async (operation, context, ct) =>
        {
            var schema = await context.GetOrCreateSchemaAsync(typeof(T), null, ct).ConfigureAwait(false);
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/json"] = new() { Schema = schema },
                },
            };
        });

    /// <summary>
    /// Describes a property of an inline body schema. Must follow <see cref="DocumentsBody{T}"/>, whose schema it
    /// changes; an attribute is lost when the body is not a component.
    /// </summary>
    public static RouteHandlerBuilder DescribesBodyProperty(
        this RouteHandlerBuilder endpoint, string name, string description) =>
        endpoint.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            var schema = operation.RequestBody!.Content!["application/json"].Schema;
            if (schema is OpenApiSchema { Properties: { } properties }
                && properties.TryGetValue(name, out var property)
                && property is OpenApiSchema inline)
            {
                inline.Description = description;
            }

            return Task.CompletedTask;
        });
}
