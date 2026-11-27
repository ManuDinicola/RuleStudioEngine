using System.Text.Json.Schema;
using RulesEngine.Application;

namespace RulesEngine.Infrastructure;

/// <summary>Exports schemas with the same JSON settings that binding uses.</summary>
public sealed class JsonRuleSchemaProvider : IRuleSchemaProvider
{
    private static readonly JsonSchemaExporterOptions ExporterOptions = new()
    {
        TreatNullObliviousAsNonNullable = true,
    };

    /// <inheritdoc />
    public RuleSchema Describe(RuleDescriptor rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return new RuleSchema(
            RulesJson.Context.GetJsonSchemaAsNode(rule.InputType, ExporterOptions),
            RulesJson.Parameters.GetJsonSchemaAsNode(rule.ParametersType, ExporterOptions));
    }
}
