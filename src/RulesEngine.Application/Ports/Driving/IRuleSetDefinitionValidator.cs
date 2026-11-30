using System.Text.Json;
using RulesEngine.Application.Validation;

namespace RulesEngine.Application.Ports.Driving;

/// <summary>Checks a rule-set definition without loading or evaluating it.</summary>
public interface IRuleSetDefinitionValidator
{
    /// <summary>Applies the checks of loading a rule-set file and returns every error.</summary>
    IReadOnlyList<ValidationError> Validate(JsonElement definition, ExpressionLimits limits);
}
