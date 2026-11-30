using System.Text.Json;
using RulesEngine.Application.Rules;

namespace RulesEngine.Application.Ports.Driven;

/// <summary>
/// Binds and validates the parameters of a rule node. Used when an expression is loaded, never during
/// evaluation. DataAnnotations are checked on the top-level properties of the parameter type only.
/// </summary>
public interface IParameterBinder
{
    /// <summary>Binds <paramref name="parameters"/>, which is null when the node has none.</summary>
    ParameterBinding Bind(RuleDescriptor rule, JsonElement? parameters);
}
