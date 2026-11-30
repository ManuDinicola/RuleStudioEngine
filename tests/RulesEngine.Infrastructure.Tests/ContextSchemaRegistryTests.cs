using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Registry;
using RulesEngine.Infrastructure.Tests.FakeRules;
using RulesEngine.Rules;

namespace RulesEngine.Infrastructure.Tests;

public sealed class ContextSchemaRegistryTests
{
    [Fact]
    public void The_rules_assembly_yields_the_loan_application_schema()
    {
        using var provider = new ServiceCollection()
            .AddRules(typeof(MinimumAgeRule).Assembly)
            .BuildServiceProvider();

        // New context schemas need no change here.
        var schema = Assert.Single(
            provider.GetRequiredService<IContextSchemaRegistry>().Schemas,
            item => item.Id == "loan-application");

        Assert.Equal(
            new ContextSchemaDescriptor("loan-application", "Loan application", typeof(LoanApplication)), schema);
        Assert.All(
            provider.GetRequiredService<IRuleRegistry>().Rules.Where(rule => rule.InputType == typeof(LoanApplication)),
            rule => Assert.Equal("loan-application", rule.ContextSchemaId));
    }

    [Fact]
    public void A_schema_without_rules_is_listed_and_schemas_are_sorted_by_id()
    {
        var registry = Registry(typeof(Zebra), typeof(RecordingRule), typeof(Alpha));

        // The input type of a rule counts even when it is not among the scanned types.
        Assert.Equal(["alpha", "fake-input", "zebra"], registry.Schemas.Select(schema => schema.Id));
    }

    [Fact]
    public void A_schema_is_found_by_its_exact_id()
    {
        var registry = Registry(typeof(Alpha));

        Assert.True(registry.TryGet("alpha", out var schema));
        Assert.Equal(typeof(Alpha), schema.ClrType);
        Assert.False(registry.TryGet("ALPHA", out _));
        Assert.False(registry.TryGet("unknown", out _));
    }

    [Fact]
    public void A_rule_whose_input_has_no_context_schema_is_rejected_naming_both()
    {
        var error = Assert.Single(Errors(typeof(UnmarkedInputRule)));

        Assert.Contains(nameof(UnmarkedInputRule), error, StringComparison.Ordinal);
        Assert.Contains(nameof(Unmarked), error, StringComparison.Ordinal);
        Assert.Contains("[ContextSchema]", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(typeof(Alpha), typeof(OtherAlpha), nameof(Alpha))]
    [InlineData(typeof(RecordingRule), typeof(OtherFakeInput), nameof(FakeInput))]
    public void A_schema_id_used_by_two_types_is_rejected_naming_both(Type first, Type second, string firstName)
    {
        var error = Assert.Single(Errors(first, second));

        Assert.Contains(firstName, error, StringComparison.Ordinal);
        Assert.Contains(second.Name, error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(typeof(BlankSchemaId))]
    [InlineData(typeof(BlankSchemaName))]
    [InlineData(typeof(UnbindableSchema))]
    [InlineData(typeof(OpenSchema<>))]
    public void An_invalid_context_schema_is_rejected_by_name(Type type) =>
        Assert.Contains(type.Name, Assert.Single(Errors(type)), StringComparison.Ordinal);

    [Fact]
    public void Schema_errors_are_reported_together_with_rule_errors()
    {
        var errors = Errors(typeof(AttributeWithoutContract), typeof(UnmarkedInputRule), typeof(BlankSchemaId));

        Assert.Equal(3, errors.Count);
    }

    private static IContextSchemaRegistry Registry(params Type[] types) =>
        new ServiceCollection().AddRules(types).BuildServiceProvider().GetRequiredService<IContextSchemaRegistry>();

    private static IReadOnlyList<string> Errors(params Type[] types) =>
        Assert.Throws<RuleRegistrationException>(() => new ServiceCollection().AddRules(types)).Errors;

    [ContextSchema("alpha", "Alpha")]
    private sealed record Alpha;

    [ContextSchema("alpha", "Also alpha")]
    private sealed record OtherAlpha;

    [ContextSchema("zebra", "Zebra")]
    private sealed record Zebra;

    [ContextSchema("fake-input", "Clashes with the input of a rule")]
    private sealed record OtherFakeInput;

    [ContextSchema(" ", "Blank id")]
    private sealed record BlankSchemaId;

    [ContextSchema("blank-name", " ")]
    private sealed record BlankSchemaName;

    [ContextSchema("unbindable", "Unbindable")]
    private sealed record UnbindableSchema
    {
        public required IDisposable Thing { get; init; }
    }

    [ContextSchema("open", "Open")]
    private sealed record OpenSchema<T>;

    private sealed record Unmarked;

    [Rule("fake.unmarked", "Reads a type without a context schema")]
    private sealed class UnmarkedInputRule : IRule<Unmarked, NoParameters>
    {
        public ValueTask<RuleOutcome> EvaluateAsync(Unmarked input, NoParameters parameters, CancellationToken ct) =>
            ValueTask.FromResult(RuleOutcome.Satisfied());
    }
}
