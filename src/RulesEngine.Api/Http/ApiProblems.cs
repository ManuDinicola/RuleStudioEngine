using RulesEngine.Application.Contexts;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Validation;

namespace RulesEngine.Api.Http;

/// <summary>Problem details with the stable error codes clients switch on.</summary>
internal static class ApiProblems
{
    public static IResult RequestInvalid(
        IReadOnlyList<ValidationError> errors, int status = StatusCodes.Status400BadRequest) =>
        Create(
            status,
            "request-invalid",
            "The request is invalid.",
            ("errors", ErrorLimit.Apply(errors)));

    public static IResult Unauthorized() =>
        Create(StatusCodes.Status401Unauthorized, "unauthorized", "Authentication is required.");

    public static IResult Forbidden() =>
        Create(StatusCodes.Status403Forbidden, "forbidden", "The caller does not have the required role.");

    public static IResult InlineDisabled() =>
        Create(StatusCodes.Status400BadRequest, "inline-disabled", "Inline expressions are disabled.");

    public static IResult ContextInvalid(IReadOnlyList<ContextError> errors) =>
        Create(
            StatusCodes.Status400BadRequest,
            "context-invalid",
            "The context is invalid.",
            ("errors", ErrorLimit.Apply(errors)));

    public static IResult RuleSetNotFound() =>
        Create(StatusCodes.Status404NotFound, "ruleset-not-found", "The rule set or version does not exist.");

    public static IResult RuleSetUnavailable() =>
        Create(
            StatusCodes.Status503ServiceUnavailable,
            "ruleset-unavailable",
            "The rule set version exists but cannot be served now.");

    public static IResult PayloadTooLarge() =>
        Create(StatusCodes.Status413PayloadTooLarge, "payload-too-large", "The request body is too large.");

    public static IResult UnsupportedMediaType() =>
        Create(StatusCodes.Status415UnsupportedMediaType, "unsupported-media-type", "The body must be JSON.");

    public static IResult ExpressionInvalid(IReadOnlyList<ValidationError> errors) =>
        Create(
            StatusCodes.Status422UnprocessableEntity,
            "expression-invalid",
            "The expression is invalid.",
            ("errors", ErrorLimit.Apply(errors)));

    public static IResult RuleFailed(string ruleId, string path, string? nodeId, Guid evaluationId)
    {
        List<(string Name, object Value)> extensions = [("ruleId", ruleId), ("path", path)];
        if (nodeId is not null)
        {
            extensions.Add(("nodeId", nodeId));
        }

        extensions.Add(("evaluationId", evaluationId));

        return Create(
            StatusCodes.Status500InternalServerError,
            "rule-failed",
            "A rule failed. No decision was made.",
            [.. extensions]);
    }

    public static IResult InternalError() =>
        Create(StatusCodes.Status500InternalServerError, "internal-error", "An unexpected error occurred.");

    private static IResult Create(
        int status, string type, string title, params (string Name, object Value)[] extensions) =>
        Results.Problem(
            statusCode: status,
            type: type,
            title: title,
            extensions: extensions.ToDictionary(item => item.Name, item => (object?)item.Value));
}
