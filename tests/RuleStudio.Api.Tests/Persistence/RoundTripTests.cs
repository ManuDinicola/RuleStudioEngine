using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RuleStudio.Domain;

namespace RuleStudio.Api.Tests.Persistence;

/// <summary>Every entity written by <c>rules_studio</c> is read back as it was.</summary>
public sealed class RoundTripTests(StudioDatabaseServer server)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_rule_set_with_its_draft_version_and_test_case_comes_back()
    {
        await using var database = await server.CreateDatabaseAsync();
        var testCase = new TestCase
        {
            Id = Guid.CreateVersion7(),
            RuleSetId = "loan",
            Name = "adult from Belgium",
            Context = Entities.Json("""{ "applicant": { "age": 34 }, "amount": 25000.50 }"""),
            ExpectedDecision = true,
            UpdatedAt = Entities.Now,
            UpdatedBy = "ann",
        };
        var version = Entities.Version(Entities.Json("""{ "id": "n", "kind": "rule", "rule": "r" }"""), Entities.Graph());
        version.Status = RuleSetVersionStatus.Retired;
        version.RetiredAt = Entities.Now.AddHours(1);
        version.RetiredBy = "pat";
        var draft = Entities.Draft(Entities.Graph());
        draft.BasedOnVersion = 1;
        await using (var context = database.CreateContext())
        {
            context.AddRange(Entities.RuleSet(), draft, version, testCase);
            await context.SaveChangesAsync(Ct);
        }

        await using var reader = database.CreateContext();
        var ruleSet = await reader.RuleSets.SingleAsync(Ct);
        var storedDraft = await reader.Drafts.SingleAsync(Ct);
        var storedVersion = await reader.Versions.SingleAsync(Ct);
        var storedCase = await reader.TestCases.SingleAsync(Ct);

        Assert.Equivalent(Entities.RuleSet(), ruleSet, strict: true);
        AssertGraph(Entities.Graph(), storedDraft.Graph);
        Assert.Equal(1, storedDraft.BasedOnVersion);
        Assert.Equal(draft.Version, storedDraft.Version);
        AssertGraph(Entities.Graph(), storedVersion.Graph);
        AssertJson(version.Expression, storedVersion.Expression);
        Assert.Equal(
            (RuleSetVersionStatus.Retired, Entities.Now, version.RetiredAt, "pat", "First version"),
            (storedVersion.Status, storedVersion.PublishedAt, storedVersion.RetiredAt, storedVersion.RetiredBy,
                storedVersion.Comment));
        Assert.Equal((testCase.Id, testCase.Name, true), (storedCase.Id, storedCase.Name, storedCase.ExpectedDecision));
        AssertJson(testCase.Context, storedCase.Context);
        Assert.Equal(["Retired"], await database.QueryAsync("select status from rules.rule_set_version"));
    }

    [Fact]
    public async Task A_condition_with_its_version_comes_back()
    {
        await using var database = await server.CreateDatabaseAsync();
        var condition = new Condition
        {
            Id = "applicant.is-adult",
            Name = "Applicant is an adult",
            ContextSchema = "loan-application",
            CreatedAt = Entities.Now,
            CreatedBy = "ann",
        };
        var version = new ConditionVersion
        {
            ConditionId = condition.Id,
            Version = 1,
            Definition = Entities.Json(
                """{ "match": "all", "clauses": [ { "field": "applicant.age", "operator": "gte", "value": 18 } ] }"""),
            CreatedAt = Entities.Now,
            CreatedBy = "ann",
        };
        await using (var context = database.CreateContext())
        {
            context.AddRange(condition, version);
            await context.SaveChangesAsync(Ct);
        }

        await using var reader = database.CreateContext();

        Assert.Equivalent(condition, await reader.Conditions.SingleAsync(Ct), strict: true);
        var stored = await reader.ConditionVersions.SingleAsync(Ct);
        AssertJson(version.Definition, stored.Definition);
        Assert.Null(stored.Comment);
    }

    [Fact]
    public async Task Audit_events_get_an_id_and_store_enum_names_and_optional_details()
    {
        await using var database = await server.CreateDatabaseAsync();
        var first = Event(AuditAction.TestCaseCreated, null);
        var second = Event(AuditAction.TestCaseDeleted, Entities.Json("""{ "name": "x" }"""));
        await using (var context = database.CreateContext())
        {
            context.Add(first);
            await context.SaveChangesAsync(Ct);
            context.Add(second);
            await context.SaveChangesAsync(Ct);
        }

        await using var reader = database.CreateContext();
        var stored = await reader.AuditEvents.OrderBy(e => e.Id).ToListAsync(Ct);

        Assert.True(first.Id > 0 && second.Id > first.Id);
        Assert.Null(stored[0].Details);
        AssertJson(second.Details!.Value, stored[1].Details!.Value);
        Assert.Equal(AuditAction.TestCaseDeleted, stored[1].Action);
        Assert.Equal(
            ["TestCaseCreated|TestCase|True", "TestCaseDeleted|TestCase|False"],
            await database.QueryAsync("select action, entity_type, details is null from rules.audit_event order by id"));
    }

    [Fact]
    public async Task An_expression_deeper_than_the_default_json_depth_comes_back()
    {
        await using var database = await server.CreateDatabaseAsync();
        var text = string.Concat(Enumerable.Repeat("""{"kind":"not","children":[""", 110))
            + """{"kind":"rule","rule":"r"}""" + string.Concat(Enumerable.Repeat("]}", 110));
        await using (var context = database.CreateContext())
        {
            context.AddRange(Entities.RuleSet(), Entities.Version(Entities.Json(text), Entities.Graph()));
            await context.SaveChangesAsync(Ct);
        }

        await using var reader = database.CreateContext();

        AssertJson(Entities.Json(text), (await reader.Versions.SingleAsync(Ct)).Expression);
    }

    // A graph that cannot be published, as the editor may save it: a cycle and gates without inputs.
    [Fact]
    public async Task A_half_built_graph_comes_back()
    {
        await using var database = await server.CreateDatabaseAsync();
        var graph = new CanvasGraph(
            CanvasGraph.CurrentSchemaVersion,
            "loan-application",
            EvaluationModes.ShortCircuit,
            [
                new("decision", GraphNodeTypes.Decision, new(0, 0), null, null, null, null),
                new("a", GraphNodeTypes.Gate, new(0, 0), GateOperators.Not, null, null, null),
                new("b", GraphNodeTypes.Gate, new(1e300, -0.1), GateOperators.Or, null, null, null),
            ],
            [new("e1", "a", "a", 10)]);
        await using (var context = database.CreateContext())
        {
            context.AddRange(Entities.RuleSet(), Entities.Draft(graph));
            await context.SaveChangesAsync(Ct);
        }

        await using var reader = database.CreateContext();

        AssertGraph(graph, (await reader.Drafts.SingleAsync(Ct)).Graph);
    }

    [Fact]
    public async Task An_id_that_is_not_a_slug_is_refused_by_the_database()
    {
        await using var database = await server.CreateDatabaseAsync();
        await using var context = database.CreateContext();
        context.Add(Entities.RuleSet("Not A Slug"));

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct));

        Assert.Contains("rule_set_id_check", error.InnerException!.Message, StringComparison.Ordinal);
    }

    // The foreign keys have no ON DELETE rule: deleting a rule set never silently deletes its history.
    [Fact]
    public async Task Deleting_a_rule_set_that_has_a_version_is_refused()
    {
        await using var database = await server.CreateDatabaseAsync();
        await using (var context = database.CreateContext())
        {
            context.AddRange(Entities.RuleSet(), Entities.Version(Entities.Json("{}"), Entities.Graph()));
            await context.SaveChangesAsync(Ct);
        }

        await using var deleter = database.CreateContext();
        deleter.Remove(await deleter.RuleSets.SingleAsync(Ct));

        await Assert.ThrowsAsync<DbUpdateException>(() => deleter.SaveChangesAsync(Ct));
        Assert.Equal(["1"], await database.QueryAsync("select count(*) from rules.rule_set_version"));
    }

    private static AuditEvent Event(AuditAction action, JsonElement? details) => new()
    {
        OccurredAt = Entities.Now,
        Actor = "ann",
        Action = action,
        EntityType = AuditEntityType.TestCase,
        EntityId = "loan",
        Details = details,
    };

    // jsonb does not keep member order or spacing, so JSON is compared by content.
    private static void AssertJson(JsonElement expected, JsonElement actual) =>
        Assert.True(JsonElement.DeepEquals(expected, actual), $"Expected {expected} but got {actual}.");

    private static void AssertGraph(CanvasGraph expected, CanvasGraph actual) =>
        AssertJson(Entities.Json(Entities.Text(expected)), Entities.Json(Entities.Text(actual)));
}
