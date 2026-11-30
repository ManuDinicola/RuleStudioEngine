using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.Configuration;

namespace RulesEngine.Infrastructure.Tests;

/// <summary>The context class of docs/rule-studio.md ("Create a context class in C#"). Keep the two the same.</summary>
public sealed class DocumentedContextTests
{
    private static readonly string[] Required = ["policyHolder", "amount", "incidentDate", "kind"];

    [Fact]
    public void The_documented_context_needs_no_rule_and_gets_the_documented_schema()
    {
        using var provider = new ServiceCollection().AddRules([typeof(InsuranceClaim)]).BuildServiceProvider();

        var schema = Assert.Single(provider.GetRequiredService<IContextSchemaRegistry>().Schemas);
        Assert.Equal("insurance-claim", schema.Id);
        Assert.Equal("Insurance claim", schema.Name);
        Assert.Equal(typeof(InsuranceClaim), schema.ClrType);
    }

    [Fact]
    public void The_documented_json_is_bound()
    {
        var (binding, claim) = Bind("""
            { "policyHolder": { "age": 42, "email": null }, "amount": 1800.50,
              "incidentDate": "2026-03-14", "kind": "Water" }
            """);

        Assert.Empty(binding.Errors);
        Assert.Equal(42, claim!.PolicyHolder.Age);
        Assert.Equal(new DateOnly(2026, 3, 14), claim.IncidentDate);
        Assert.Equal(ClaimKind.Water, claim.Kind);
        Assert.False(claim.PoliceReport);
        Assert.Null(claim.RepairEstimate);
    }

    [Fact]
    public void Every_required_field_is_reported_when_absent()
    {
        var (binding, _) = Bind("{}");

        Assert.Equal(Required.Order(StringComparer.Ordinal), binding.Errors.Select(e => e.Field).Order(StringComparer.Ordinal));
    }

    private static (ContextBinding Binding, InsuranceClaim? Claim) Bind(string json)
    {
        using var provider = new ServiceCollection().AddRules([typeof(InsuranceClaim)]).BuildServiceProvider();
        using var document = JsonDocument.Parse(json);
        var binding = provider.GetRequiredService<IContextBinder>()
            .Bind(document.RootElement, [new InputRequirement(typeof(InsuranceClaim), [])]);
        return (binding, binding.Inputs.GetValueOrDefault(typeof(InsuranceClaim)) as InsuranceClaim);
    }

    [ContextSchema("insurance-claim", "Insurance claim")]
    public sealed record InsuranceClaim
    {
        public required PolicyHolder PolicyHolder { get; init; }

        public required decimal Amount { get; init; }

        public required DateOnly IncidentDate { get; init; }

        public required ClaimKind Kind { get; init; }

        public bool PoliceReport { get; init; }

        public decimal? RepairEstimate { get; init; }
    }

    public sealed record PolicyHolder
    {
        public required int Age { get; init; }

        public string? Email { get; init; }
    }

    public enum ClaimKind
    {
        Fire,
        Water,
        Theft,
    }
}
