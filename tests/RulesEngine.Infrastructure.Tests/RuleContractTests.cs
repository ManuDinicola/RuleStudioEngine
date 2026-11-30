using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Infrastructure.Registry;

namespace RulesEngine.Infrastructure.Tests;

/// <summary>A type JSON cannot bind to must stop startup, not fail every request.</summary>
public sealed class RuleContractTests
{
    [Theory]
    [InlineData(typeof(Probe<InterfaceMember, NoParameters>))]
    [InlineData(typeof(Probe<AbstractMember, NoParameters>))]
    [InlineData(typeof(Probe<InterfaceInList, NoParameters>))]
    [InlineData(typeof(Probe<IThing, NoParameters>))]
    [InlineData(typeof(Probe<IgnoredRequired, NoParameters>))]
    [InlineData(typeof(Probe<NameCollision, NoParameters>))]
    [InlineData(typeof(Probe<ConstructorMismatch, NoParameters>))]
    [InlineData(typeof(Probe<NoUsableConstructor, NoParameters>))]
    [InlineData(typeof(Probe<Fine, InterfaceMember>))]
    public void An_unbindable_input_or_parameter_type_is_a_registration_error(Type closedProbe)
    {
        // Close the attributed rule over the types under test.
        var thrown = Assert.Throws<RuleRegistrationException>(
            () => new ServiceCollection().AddRules([closedProbe]));

        Assert.Contains("Probe", Assert.Single(thrown.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Recursive_and_polymorphic_types_are_accepted()
    {
        var services = new ServiceCollection().AddRules([typeof(Probe<Tree, Fine>)]);

        Assert.NotEmpty(services);
    }

    [Rule("fake.probe", "Closed over the types under test")]
    private sealed class Probe<TInput, TParameters> : IRule<TInput, TParameters>
        where TInput : class
        where TParameters : class
    {
        public ValueTask<RuleOutcome> EvaluateAsync(TInput input, TParameters parameters, CancellationToken ct) =>
            ValueTask.FromResult(RuleOutcome.Satisfied());
    }

    private interface IThing;

    private abstract record AbstractThing;

    private sealed record InterfaceMember
    {
        public required IThing Thing { get; init; }
    }

    private sealed record AbstractMember
    {
        public required AbstractThing Thing { get; init; }
    }

    private sealed record InterfaceInList
    {
        public required IReadOnlyList<IThing> Things { get; init; }
    }

    private sealed record IgnoredRequired
    {
        [JsonIgnore]
        public required int Value { get; init; }
    }

    private sealed class NameCollision
    {
        public int Value { get; set; }

        [JsonPropertyName("value")]
        public int Other { get; set; }
    }

    private sealed class ConstructorMismatch(int other)
    {
        public int Value { get; } = other;
    }

    private sealed class NoUsableConstructor
    {
        private NoUsableConstructor()
        {
        }

        public int Value { get; set; }
    }

    private sealed record Fine
    {
        public int Value { get; init; }
    }

    [JsonDerivedType(typeof(Leaf), "leaf")]
    private abstract record Branch;

    private sealed record Leaf : Branch;

    [ContextSchema("tree", "Tree")]
    private sealed record Tree
    {
        public Tree? Next { get; init; }

        public IReadOnlyList<Tree> Children { get; init; } = [];

        public IReadOnlyDictionary<string, Branch> Branches { get; init; } = new Dictionary<string, Branch>();
    }
}
