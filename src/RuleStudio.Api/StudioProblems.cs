namespace RuleStudio.Api;

/// <summary>
/// Problem details (RFC 9457) with the stable <c>type</c>s the SPA switches on (plan ruling R5). Each takes an optional
/// <c>detail</c> and extension members, for example <c>StudioProblems.GraphInvalid(null, ("problems", problems))</c>.
/// </summary>
internal static class StudioProblems
{
    public static IResult RequestInvalid(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(StatusCodes.Status400BadRequest, "request-invalid", "The request is invalid.", detail, extensions);

    public static IResult ContextInvalid(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(StatusCodes.Status400BadRequest, "context-invalid", "The context is invalid.", detail, extensions);

    public static IResult Unauthorized(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(StatusCodes.Status401Unauthorized, "unauthorized", "Sign-in is required.", detail, extensions);

    public static IResult Forbidden(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(
            StatusCodes.Status403Forbidden, "forbidden", "The user does not have the required role.", detail, extensions);

    public static IResult FourEyesRequired(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(
            StatusCodes.Status403Forbidden,
            "four-eyes-required",
            "The last editor of a draft cannot publish it.",
            detail,
            extensions);

    public static IResult NotFound(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(StatusCodes.Status404NotFound, "not-found", "The resource does not exist.", detail, extensions);

    public static IResult Conflict(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(
            StatusCodes.Status409Conflict,
            "conflict",
            "The request conflicts with the current state.",
            detail,
            extensions);

    public static IResult DraftConflict(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(
            StatusCodes.Status409Conflict,
            "draft-conflict",
            "The draft was changed by someone else.",
            detail,
            extensions);

    public static IResult PayloadTooLarge(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(
            StatusCodes.Status413PayloadTooLarge, "payload-too-large", "The request body is too large.", detail, extensions);

    public static IResult GraphInvalid(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(StatusCodes.Status422UnprocessableEntity, "graph-invalid", "The graph has errors.", detail, extensions);

    public static IResult TestsFailed(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(StatusCodes.Status422UnprocessableEntity, "tests-failed", "Test cases failed.", detail, extensions);

    public static IResult TestsRequired(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(
            StatusCodes.Status422UnprocessableEntity,
            "tests-required",
            "The rule set needs at least one test case.",
            detail,
            extensions);

    public static IResult ImportInvalid(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(
            StatusCodes.Status422UnprocessableEntity,
            "import-invalid",
            "The rule set cannot be imported.",
            detail,
            extensions);

    public static IResult PreconditionRequired(
        string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(
            StatusCodes.Status428PreconditionRequired,
            "precondition-required",
            "The If-Match header is required.",
            detail,
            extensions);

    public static IResult InternalError(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(
            StatusCodes.Status500InternalServerError, "internal-error", "An unexpected error occurred.", detail, extensions);

    public static IResult EngineUnavailable(string? detail = null, params (string Name, object? Value)[] extensions) =>
        Create(
            StatusCodes.Status502BadGateway,
            "engine-unavailable",
            "The rules engine cannot be reached.",
            detail,
            extensions);

    /// <summary>A problem of one of the types above with another status, such as 408 for <c>request-invalid</c>.</summary>
    public static IResult Create(
        int status, string type, string title, string? detail, params (string Name, object? Value)[] extensions) =>
        Results.Problem(
            statusCode: status,
            type: type,
            title: title,
            detail: detail,
            extensions: extensions.ToDictionary(item => item.Name, item => item.Value));
}
