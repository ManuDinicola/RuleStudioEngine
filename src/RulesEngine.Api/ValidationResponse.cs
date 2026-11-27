using RulesEngine.Application;

namespace RulesEngine.Api;

/// <summary>Whether a rule-set definition is valid, with every error.</summary>
internal sealed record ValidationResponse(bool Valid, IReadOnlyList<ValidationError> Errors);
