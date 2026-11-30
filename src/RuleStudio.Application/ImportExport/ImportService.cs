using System.Globalization;
using System.Text.Json;
using RuleStudio.Application.Audit;
using RuleStudio.Application.Conditions;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;
using RuleStudio.Application.Ports;
using RuleStudio.Application.Publishing;
using RuleStudio.Application.RuleSets;
using RuleStudio.Domain;

namespace RuleStudio.Application.ImportExport;

/// <summary>
/// Creates a rule set and its draft from a SPEC 1 definition (SPEC 2 sections 10 and 11). Each inline condition pins a
/// stored version with the same content: an existing one, else a new version of the condition, else version 1 of a new
/// condition named after its id. The engine checks every definition that is stored; the rest of the expression is
/// checked like any draft, when it is validated or published.
/// </summary>
public sealed class ImportService(
    IRuleSetStore ruleSets,
    IConditionStore conditions,
    IAuditWriter audit,
    IEngineClient engine,
    ICurrentUser user,
    TimeProvider time)
{
    /// <summary>Imports a definition: all of it is stored, or nothing. The text must have been checked.</summary>
    public async Task<RuleSetResult<RuleSetDetail>> ImportAsync(ImportRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = request.Name?.Trim();
        var description = RuleSetService.Description(request.Description);
        if ((RuleSetService.HeaderProblem(request.Id, name, description)
            ?? DefinitionProblem(request.Definition)) is { } invalid)
        {
            return Refused(RuleSetError.Invalid, invalid);
        }

        var imported = ExpressionImporter.Import(request.Definition);
        if (imported.Graph is not { } graph)
        {
            return Rejected(imported.Problems);
        }

        var id = request.Id!;
        if (await ruleSets.FindAsync(id, ct).ConfigureAwait(false) is not null)
        {
            return Refused(RuleSetError.Conflict, "A rule set with this id already exists.");
        }

        var schemas = await engine.GetContextSchemasAsync(ct).ConfigureAwait(false);
        if (!schemas.Any(schema => schema.Id == graph.ContextSchema))
        {
            return Rejected([Problem("contextSchema: the engine has no such context schema.")]);
        }

        var pins = new Dictionary<ConditionRef, ConditionRef>();
        if (imported.Conditions.Count > 0)
        {
            string[] ids = [.. imported.Conditions.Keys.Select(pin => pin.Id).Distinct(StringComparer.Ordinal)];
            if (ids.Any(conditionId => conditionId.Length > ConditionService.MaxIdLength))
            {
                return Rejected([Problem(string.Create(
                    CultureInfo.InvariantCulture,
                    $"A condition id has more than {ConditionService.MaxIdLength} characters."))]);
            }

            // Everything that needs the engine comes before the lock.
            var existing = await LoadAsync(ids, ct).ConfigureAwait(false);
            var planned = ConditionPlan.Create(imported.Conditions, existing);
            var problems = await CheckAsync(id, graph.ContextSchema, planned, existing, ct).ConfigureAwait(false);
            if (problems.Count > 0)
            {
                return Rejected(problems);
            }

            // Versions are never removed, so under the lock there is at most that much left to create, all checked.
            // What is read after the lock may have changed since the check, so the conditions are looked at again.
            await conditions.LockAsync(ids, ct).ConfigureAwait(false);
            var current = await LoadAsync(ids, ct).ConfigureAwait(false);
            var unusable = Unusable(graph.ContextSchema, current.Values.Select(item => item.Header));
            if (unusable.Count > 0)
            {
                return Rejected(unusable);
            }

            var plan = ConditionPlan.Create(imported.Conditions, current);
            Store(id, graph.ContextSchema, plan);
            pins = plan.Pins;
        }

        graph = graph with
        {
            Nodes =
            [
                .. graph.Nodes.Select(node => node.Condition is { } pin ? node with { Condition = pins[pin] } : node),
            ],
        };
        var now = time.StoredNow();
        ruleSets.Add(new RuleSet
        {
            Id = id,
            Name = name!,
            Description = description,
            ContextSchema = graph.ContextSchema,
            CreatedAt = now,
            CreatedBy = user.Name,
        });
        ruleSets.Add(new RuleSetDraft { RuleSetId = id, Graph = graph, UpdatedAt = now, UpdatedBy = user.Name });
        audit.Add(AuditAction.Imported, AuditEntityType.RuleSet, id);
        if (!await ruleSets.TrySaveAsync(ct).ConfigureAwait(false))
        {
            return Refused(RuleSetError.Conflict, "A rule set or condition with the same id was saved just now.");
        }

        var item = new RuleSetListItem(
            id, name!, description, graph.ContextSchema, null, true, user.Name, now, null, null, false);
        return new RuleSetResult<RuleSetDetail>(new RuleSetDetail(item, []), RuleSetError.None);
    }

    // The request's text is checked where it is read; numbers, anywhere in the definition, are checked here.
    private static string? DefinitionProblem(JsonElement definition) =>
        definition.ValueKind == JsonValueKind.Undefined ? "definition: required."
        : JsonInput.HasUnstorableNumber(definition) ? string.Create(
            CultureInfo.InvariantCulture,
            $"definition: a number has more than {JsonInput.MaxNumberDigits} digits before or after the point.")
        : null;

    // An archived condition would stop a publish, and one of another context schema cannot be used.
    private static List<Problem> Unusable(string contextSchema, IEnumerable<Condition> found) =>
    [
        .. found.Where(condition => condition.ArchivedAt is not null || condition.ContextSchema != contextSchema)
            .Select(condition => Problem(condition.ArchivedAt is not null
                ? $"Condition '{condition.Id}' is archived."
                : $"Condition '{condition.Id}' belongs to the context schema '{condition.ContextSchema}'.")),
    ];

    private static Problem Problem(string message) =>
        new(ProblemCodes.DefinitionInvalid, ProblemSeverities.Error, null, message);

    private static RuleSetResult<RuleSetDetail> Refused(RuleSetError error, string detail) => new(null, error, detail);

    private static RuleSetResult<RuleSetDetail> Rejected(IReadOnlyList<Problem> problems) =>
        new(null, RuleSetError.ImportInvalid, Problems: problems);

    // The conditions that exist among the ids, with their versions.
    private async Task<IReadOnlyDictionary<string, ExistingCondition>> LoadAsync(
        IReadOnlyList<string> ids, CancellationToken ct)
    {
        var versions = (await conditions.FindVersionsAsync([.. ids], ct).ConfigureAwait(false))
            .ToLookup(version => version.ConditionId, StringComparer.Ordinal);
        var existing = new Dictionary<string, ExistingCondition>(StringComparer.Ordinal);
        foreach (var found in versions)
        {
            if (await conditions.FindAsync(found.Key, ct).ConfigureAwait(false) is { } header)
            {
                existing.Add(found.Key, new ExistingCondition(header, [.. found]));
            }
        }

        return existing;
    }

    private async Task<IReadOnlyList<Problem>> CheckAsync(
        string ruleSetId,
        string contextSchema,
        ConditionPlan plan,
        IReadOnlyDictionary<string, ExistingCondition> existing,
        CancellationToken ct)
    {
        var unusable = Unusable(contextSchema, existing.Values.Select(item => item.Header));
        if (unusable.Count > 0 || plan.Additions.Count == 0)
        {
            return unusable;
        }

        // Conditions and code rules share their ids.
        var rules = await engine.GetCodeRulesAsync(ct).ConfigureAwait(false);
        foreach (var (pin, definition, isNewCondition) in plan.Additions)
        {
            if (isNewCondition && rules.Any(rule => string.Equals(rule.Id, pin.Id, StringComparison.OrdinalIgnoreCase)))
            {
                return [Problem($"Condition '{pin.Id}': a code rule has this id.")];
            }

            var check = new EngineRuleSetDefinition(
                ruleSetId,
                1,
                contextSchema,
                EvaluationModes.ShortCircuit,
                ConditionService.Expression(pin.Id, definition.Match, definition.Clauses));
            var problems = await engine.ValidateAsync(check, ct).ConfigureAwait(false);
            if (problems.Count > 0)
            {
                // The node of the check is made up: the message says which condition it is.
                return
                [
                    .. problems.Select(problem => problem with
                    {
                        NodeId = null,
                        Message = $"Condition '{pin.Id}': {problem.Message}",
                    }),
                ];
            }
        }

        return [];
    }

    private void Store(string ruleSetId, string contextSchema, ConditionPlan plan)
    {
        var now = time.StoredNow();
        foreach (var (pin, definition, isNewCondition) in plan.Additions)
        {
            if (isNewCondition)
            {
                conditions.Add(new Condition
                {
                    Id = pin.Id,
                    Name = pin.Id,
                    ContextSchema = contextSchema,
                    CreatedAt = now,
                    CreatedBy = user.Name,
                });
            }

            conditions.Add(new ConditionVersion
            {
                ConditionId = pin.Id,
                Version = pin.Version,
                Definition = JsonSerializer.SerializeToElement(
                    new { match = definition.Match, clauses = definition.Clauses }),
                Comment = $"Imported with rule set '{ruleSetId}'",
                CreatedAt = now,
                CreatedBy = user.Name,
            });
            audit.Add(
                isNewCondition ? AuditAction.ConditionCreated : AuditAction.ConditionVersionCreated,
                AuditEntityType.Condition,
                pin.Id,
                pin.Version);
        }
    }
}
