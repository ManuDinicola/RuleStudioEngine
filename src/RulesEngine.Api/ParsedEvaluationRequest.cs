using RulesEngine.Application;

namespace RulesEngine.Api;

/// <summary>A parsed evaluation request. The request is null exactly when there are errors.</summary>
internal sealed record ParsedEvaluationRequest(
    EvaluationRequest? Request, bool IncludeTrace, IReadOnlyList<ValidationError> Errors);
