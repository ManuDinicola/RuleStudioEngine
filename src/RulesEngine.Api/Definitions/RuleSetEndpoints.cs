using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RulesEngine.Api.Auth;
using RulesEngine.Api.Evaluations;
using RulesEngine.Api.Http;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Ports.Driving;
using RulesEngine.Application.Validation;

namespace RulesEngine.Api.Definitions;

/// <summary>The <c>/rulesets</c> endpoints.</summary>
internal static class RuleSetEndpoints
{
    public static void MapRuleSets(this IEndpointRouteBuilder api)
    {
        api.MapGet("/rulesets", List).Produces<RuleSetSummaryResponse[]>();

        api.MapGet("/rulesets/{id}", Get)
            .DocumentsIntegerQuery("version")
            .Produces<RuleSetDefinitionDocument>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        api.MapPost("/rulesets/validate", ValidateAsync)
            .DocumentsBody<RuleSetDefinitionDocument>()
            .DescribesBodyProperty("expression", ExpressionDescription.Text)
            .Produces<ValidationResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType);
    }

    private static IResult List(IRuleSetProvider ruleSets) =>
        Results.Ok(ruleSets.RuleSets
            .GroupBy(ruleSet => ruleSet.Id, StringComparer.Ordinal)
            .Select(group =>
            {
                int[] versions = [.. group.Select(ruleSet => ruleSet.Version).Order()];
                return new RuleSetSummaryResponse(group.Key, versions[^1], versions);
            })
            .ToArray());

    // The version is bound as text, so that a bad value gets this API's problem details.
    private static IResult Get(
        string id, [FromQuery(Name = "version")] string[]? version, IRuleSetProvider ruleSets)
    {
        int? requested = null;
        if (version is { Length: > 0 })
        {
            if (version.Length != 1
                || !int.TryParse(version[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                || number < 1)
            {
                return ApiProblems.RequestInvalid(
                    [new ValidationError("version", "must be a whole number of at least 1")]);
            }

            requested = number;
        }

        if (ruleSets.TryGetDefinition(id, requested, out JsonElement definition))
        {
            return Results.Ok(definition);
        }

        return ruleSets.IsUnavailable(id, requested)
            ? ApiProblems.RuleSetUnavailable()
            : ApiProblems.RuleSetNotFound();
    }

    private static async Task<IResult> ValidateAsync(
        HttpRequest http,
        IRuleSetDefinitionValidator validator,
        IOptions<EvaluationLimitOptions> options,
        CancellationToken ct)
    {
        if (await StudioAccess.CheckAsync(http.HttpContext).ConfigureAwait(false) is { } refusal)
        {
            return refusal;
        }

        var settings = options.Value;
        var body = await RequestBody.ReadObjectAsync(http, settings.MaxRequestBodyBytes, ct).ConfigureAwait(false);
        if (body.Problem is { } problem)
        {
            return problem;
        }

        var errors = validator.Validate(body.Json, settings.Expression);
        return Results.Ok(new ValidationResponse(errors.Count == 0, ErrorLimit.Apply(errors)));
    }
}
