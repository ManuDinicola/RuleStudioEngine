using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Evaluation;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Validation;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Json;

namespace RulesEngine.Infrastructure.Tests.Conditions;

/// <summary>Reads, validates and evaluates condition nodes written as JSON, on <see cref="TypedContext"/>.</summary>
internal sealed class ConditionHarness : IDisposable
{
    public static readonly ContextSchemaDescriptor Typed = new("typed", "Typed context", typeof(TypedContext));

    private static readonly ExpressionLimits Limits = new(10, 200);

    private readonly ServiceProvider _provider = new ServiceCollection()
        .AddRules([typeof(TypedContext)])
        .BuildServiceProvider();

    public void Dispose() => _provider.Dispose();

    /// <summary>A condition node with id <c>n-c</c> on condition <c>c</c>, version 1.</summary>
    public static string Node(string match, params string[] clauses) => $$"""
        { "kind": "condition", "id": "n-c", "condition": {
            "id": "c", "version": 1, "match": "{{match}}", "clauses": [ {{string.Join(", ", clauses)}} ] } }
        """;

    /// <summary>A clause; a null value is left out.</summary>
    public static string Clause(string field, string op, string? value = null) => value is null
        ? $$"""{ "field": "{{field}}", "operator": "{{op}}" }"""
        : $$"""{ "field": "{{field}}", "operator": "{{op}}", "value": {{value}} }""";

    public ExpressionValidation Validate(string node, ContextSchemaDescriptor? schema)
    {
        var read = new JsonExpressionReader().Read(JsonElement.Parse(node), "e");
        Assert.Empty(read.Errors);
        return Validator().Validate(read.Root, schema, Limits);
    }

    public ExpressionValidation Validate(string node) => Validate(node, Typed);

    public ExpressionValidator Validator() => new(
        _provider.GetRequiredService<IRuleRegistry>(),
        _provider.GetRequiredService<IParameterBinder>(),
        new JsonRuleSchemaProvider());

    public async Task<TraceEntry> EvaluateAsync(string node, string context)
    {
        var validation = Validate(node);
        Assert.Empty(validation.Errors);

        var invoker = new BoundRuleInvoker(
            _provider.GetRequiredService<IRuleRegistry>(), new Dictionary<Type, object>(), JsonElement.Parse(context));
        var result = await new ExpressionEvaluator().EvaluateAsync(
            validation.Root!, EvaluationMode.Full, invoker, TestContext.Current.CancellationToken);

        var entry = Assert.Single(result.Trace);
        Assert.Equal(result.Decision, entry.Result == TraceResult.Satisfied);
        return entry;
    }

    /// <summary>Evaluates one clause on a context with only that field, or on <c>{}</c> without a value.</summary>
    public Task<TraceEntry> EvaluateClauseAsync(string field, string op, string? value, string? contextValue) =>
        EvaluateAsync(
            Node("all", Clause(field, op, value)),
            contextValue is null ? "{}" : $$"""{ "{{field}}": {{contextValue}} }""");
}
