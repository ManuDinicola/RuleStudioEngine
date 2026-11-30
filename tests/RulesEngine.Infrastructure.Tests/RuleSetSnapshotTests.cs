using System.Text.Json;
using RulesEngine.Domain;
using RulesEngine.Infrastructure.RuleSets;

namespace RulesEngine.Infrastructure.Tests;

public sealed class RuleSetSnapshotTests
{
    [Fact]
    public void An_unavailable_version_is_not_returned_and_is_reported()
    {
        var snapshot = new RuleSetSnapshot([Loaded("loan", 1)], [("loan", 2)]);

        Assert.False(snapshot.TryGet("loan", 2, out _));
        Assert.True(snapshot.IsUnavailable("loan", 2));
        Assert.True(snapshot.TryGet("loan", 1, out _));
        Assert.False(snapshot.IsUnavailable("loan", 1));
    }

    [Fact]
    public void Without_a_version_an_unavailable_highest_version_is_never_replaced_by_a_lower_one()
    {
        var snapshot = new RuleSetSnapshot([Loaded("loan", 1)], [("loan", 2)]);

        Assert.False(snapshot.TryGet("loan", null, out _));
        Assert.True(snapshot.IsUnavailable("loan", null));
    }

    [Fact]
    public void Without_a_version_an_unavailable_lower_version_does_not_matter()
    {
        var snapshot = new RuleSetSnapshot([Loaded("loan", 2)], [("loan", 1)]);

        Assert.True(snapshot.TryGet("loan", null, out var loaded));
        Assert.Equal(2, loaded.RuleSet.Version);
        Assert.False(snapshot.IsUnavailable("loan", null));
    }

    [Fact]
    public void A_rule_set_with_only_unavailable_versions_is_unavailable_and_not_listed()
    {
        var snapshot = new RuleSetSnapshot([], [("loan", 1)]);

        Assert.True(snapshot.IsUnavailable("loan", null));
        Assert.True(snapshot.IsUnavailable("loan", 1));
        Assert.False(snapshot.IsUnavailable("loan", 2));
        Assert.False(snapshot.IsUnavailable("other", null));
        Assert.Empty(snapshot.RuleSets);
    }

    [Fact]
    public void Until_a_snapshot_is_loaded_the_store_is_not_loaded_and_every_rule_set_is_unavailable()
    {
        var store = new RuleSetStore();

        Assert.False(store.IsLoaded);
        Assert.True(store.IsUnavailable("loan", null));

        store.Replace(RuleSetSnapshot.Empty);

        Assert.True(store.IsLoaded);
        Assert.False(store.IsUnavailable("loan", null));
    }

    private static LoadedRuleSet Loaded(string id, int version) =>
        new(
            new RuleSet(
                id,
                version,
                null,
                EvaluationMode.ShortCircuit,
                new RuleNode(0, "loan.has-guarantor", new NoParameters()),
                "loan-application"),
            JsonElement.Parse("{}"));
}
