using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RulesEngine.Api.Auth;
using RulesEngine.Api.Http;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;

namespace RulesEngine.Api.Evaluations;

/// <summary><c>POST /evaluations</c>.</summary>
internal static class EvaluationEndpoints
{
    private const string LogCategory = "RulesEngine.Api.Evaluations";

    // Stands for the rule set of an inline expression in logs and metric tags.
    private const string Inline = "(inline)";

    public static void MapEvaluations(this IEndpointRouteBuilder api) =>
        api.MapPost("/evaluations", EvaluateAsync)
            .DocumentsBody<EvaluationRequestDocument>()
            .DescribesBodyProperty("expression", ExpressionDescription.Text)
            .Produces<EvaluationResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> EvaluateAsync(
        HttpRequest http,
        EvaluateDecision useCase,
        IOptions<EvaluationLimitOptions> options,
        EvaluationMetrics metrics,
        ILoggerFactory loggers,
        CancellationToken ct)
    {
        var settings = options.Value;

        var body = await RequestBody.ReadObjectAsync(http, settings.MaxRequestBodyBytes, ct).ConfigureAwait(false);
        if (body.Problem is { } problem)
        {
            return problem;
        }

        // Before the request is validated, so that a caller without the role learns nothing about its expression.
        var refusal = IsInline(body.Json)
            ? await StudioAccess.CheckAsync(http.HttpContext).ConfigureAwait(false)
            : null;
        if (refusal is not null)
        {
            return refusal;
        }

        var parsed = EvaluationRequestParser.Parse(body.Json);
        if (parsed.Request is not { } request)
        {
            return ApiProblems.RequestInvalid(parsed.Errors);
        }

        if (request.Expression is not null && !settings.AllowInlineExpressions)
        {
            return ApiProblems.InlineDisabled();
        }

        var logger = loggers.CreateLogger(LogCategory);
        var evaluationId = Guid.CreateVersion7();
        Activity.Current?.SetTag("rules.evaluation.id", evaluationId);
        var started = Stopwatch.GetTimestamp();

        EvaluationOutcome outcome;
        try
        {
            outcome = await useCase
                .ExecuteAsync(request, settings.Expression, ct)
                .ConfigureAwait(false);
        }
        catch (RuleFailedException failure)
        {
            metrics.RuleFailed(failure.RuleId);
            EvaluationLog.RuleFailed(
                logger,
                failure.RuleId,
                failure.Path,
                evaluationId,
                SafeExceptionText.Describe(failure.InnerException!));
            return ApiProblems.RuleFailed(failure.RuleId, failure.Path, failure.NodeId, evaluationId);
        }

        var durationMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;

        switch (outcome)
        {
            case DecisionMade made:
                metrics.Decided(
                    made.RuleSetId ?? Inline,
                    made.RuleSetVersion?.ToString(CultureInfo.InvariantCulture) ?? Inline,
                    made.Decision,
                    durationMs);
                EvaluationLog.Decided(
                    logger,
                    evaluationId,
                    made.RuleSetId ?? Inline,
                    made.RuleSetVersion,
                    made.Decision,
                    durationMs);
                return Results.Ok(new EvaluationResponse
                {
                    Decision = made.Decision,
                    RuleSetId = made.RuleSetId,
                    RuleSetVersion = made.RuleSetVersion,
                    EvaluationId = evaluationId,
                    DurationMs = durationMs,
                    Trace = parsed.IncludeTrace ? [.. made.Trace.Select(ToResponse)] : null,
                });

            case RuleSetNotFound:
                return ApiProblems.RuleSetNotFound();

            case RuleSetUnavailable:
                return ApiProblems.RuleSetUnavailable();

            case ExpressionInvalid invalid:
                return ApiProblems.ExpressionInvalid(invalid.Errors);

            case ContextInvalid invalid:
                return ApiProblems.ContextInvalid(invalid.Errors);

            default:
                throw new InvalidOperationException($"Unknown outcome '{outcome.GetType().Name}'.");
        }
    }

    // As in the parser, a null field counts as absent.
    private static bool IsInline(JsonElement body) =>
        body.TryGetProperty("expression", out var expression) && expression.ValueKind != JsonValueKind.Null;

    private static TraceEntryResponse ToResponse(TraceEntry entry) =>
        new()
        {
            Path = entry.Path,
            Node = entry.Node,
            NodeId = entry.NodeId,
            Result = entry.Result.ToString(),
            Reason = entry.Reason,
        };
}
