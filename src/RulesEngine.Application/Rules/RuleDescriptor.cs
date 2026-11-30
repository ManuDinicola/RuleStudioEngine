using RulesEngine.Application.Evaluation;

namespace RulesEngine.Application.Rules;

/// <summary>A registered rule.</summary>
/// <param name="Id">Stable id.</param>
/// <param name="Description">What the rule checks.</param>
/// <param name="RuleType">Class that implements the rule.</param>
/// <param name="InputType">Type the context is bound to.</param>
/// <param name="ParametersType">Type the parameters are bound to.</param>
/// <param name="InvokeAsync">Runs the rule.</param>
/// <param name="DisplayName">Name shown to people; the id when the rule declares none.</param>
/// <param name="Deprecated">Whether the rule should no longer be used in new rule sets.</param>
/// <param name="ContextSchemaId">Id of the context schema of <paramref name="InputType"/>.</param>
public sealed record RuleDescriptor(
    string Id,
    string Description,
    Type RuleType,
    Type InputType,
    Type ParametersType,
    RuleInvocation InvokeAsync,
    string DisplayName,
    bool Deprecated,
    string ContextSchemaId);
