using System.Text.Json.Serialization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace RuleStudio.Api.OpenApi;

/// <summary>
/// The OpenAPI document. The SPA's client is generated from it, so it says exactly what is on the wire. A snapshot is
/// committed as <c>src/RuleStudio.Web/openapi.json</c>.
/// </summary>
internal static class StudioOpenApi
{
    public static IServiceCollection AddStudioOpenApi(this IServiceCollection services)
    {
        // Only the document reads these options (and responses, which they do not change): request bodies are read by
        // JsonRequest. With the web default, every number would be described as "a number or a string".
        services.ConfigureHttpJsonOptions(
            options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

        return services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                // The address of whichever server answered.
                document.Servers?.Clear();
                return Task.CompletedTask;
            });
            options.AddSchemaTransformer((schema, context, _) =>
            {
                // A member that is left out when it is null is not always there.
                foreach (var property in context.JsonTypeInfo.Properties.Where(IsLeftOutWhenNull))
                {
                    schema.Required?.Remove(property.Name);
                }

                return Task.CompletedTask;
            });
        });
    }

    private static bool IsLeftOutWhenNull(System.Text.Json.Serialization.Metadata.JsonPropertyInfo property) =>
        property.AttributeProvider?.GetCustomAttributes(typeof(JsonIgnoreAttribute), inherit: false)
            .OfType<JsonIgnoreAttribute>()
            .Any(ignore => ignore.Condition == JsonIgnoreCondition.WhenWritingNull) == true;
}
