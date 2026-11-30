using System.Text.Json.Nodes;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Rules;

namespace RulesEngine.Application.Ports.Driven;

/// <summary>Describes what rules read, as JSON schemas.</summary>
public interface IRuleSchemaProvider
{
    /// <summary>
    /// Returns a new JSON schema of the context. Every field that binding reads is a property; <c>required</c> lists
    /// the fields a context must have; a nullable field has <c>null</c> in its <c>type</c>; an enum is a string with
    /// <c>enum</c>; numbers are only <c>integer</c> or <c>number</c>. A recursive type repeats through <c>$ref</c>.
    /// </summary>
    JsonNode DescribeContext(ContextSchemaDescriptor schema);

    /// <summary>Returns a new JSON schema of the parameters of <paramref name="rule"/>.</summary>
    JsonNode DescribeParameters(RuleDescriptor rule);
}
