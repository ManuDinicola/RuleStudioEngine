using RulesEngine.Application.Validation;

namespace RulesEngine.Api.Definitions;

/// <summary>Whether a rule-set definition is valid, with every error.</summary>
internal sealed record ValidationResponse(bool Valid, IReadOnlyList<ValidationError> Errors);
