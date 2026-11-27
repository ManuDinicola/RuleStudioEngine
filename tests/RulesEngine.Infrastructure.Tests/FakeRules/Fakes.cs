using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Tests.FakeRules;

[ContextSchema("fake-input", "Fake input")]
internal sealed record FakeInput
{
    public required int Value { get; init; }
}

internal sealed record FakeParameters
{
    public required int Threshold { get; init; }
}

/// <summary>Remembers what it was called with.</summary>
[Rule("fake.recording", "Records its calls")]
internal sealed class RecordingRule : IRule<FakeInput, FakeParameters>
{
    public List<(FakeInput Input, FakeParameters Parameters, CancellationToken Token)> Calls { get; } = [];

    public ValueTask<RuleOutcome> EvaluateAsync(FakeInput input, FakeParameters parameters, CancellationToken ct)
    {
        Calls.Add((input, parameters, ct));
        return ValueTask.FromResult(RuleOutcome.Satisfied($"call {Calls.Count}"));
    }
}

[Rule("fake.clock", "Needs a constructor dependency")]
internal sealed class ClockRule(TimeProvider clock) : IRule<FakeInput, NoParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(FakeInput input, NoParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(new RuleOutcome(clock.GetUtcNow().Year == input.Value));
}

[Rule("fake.recording", "Same id as RecordingRule")]
internal sealed class DuplicateIdRule : IRule<FakeInput, NoParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(FakeInput input, NoParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(RuleOutcome.Satisfied());
}

[Rule("fake.not-a-rule", "Has the attribute only")]
internal sealed class AttributeWithoutContract;

internal sealed class ContractWithoutAttribute : IRule<FakeInput, NoParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(FakeInput input, NoParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(RuleOutcome.Satisfied());
}

[Rule("   ", "Blank id")]
internal sealed class BlankIdRule : IRule<FakeInput, NoParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(FakeInput input, NoParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(RuleOutcome.Satisfied());
}

[Rule("fake.generic", "Open generic")]
internal sealed class OpenGenericRule<T> : IRule<FakeInput, NoParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(FakeInput input, NoParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(RuleOutcome.Satisfied());
}

[Rule("fake.two-contracts", "Implements the contract twice")]
internal sealed class TwoContractsRule : IRule<FakeInput, NoParameters>, IRule<FakeInput, FakeParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(FakeInput input, NoParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(RuleOutcome.Satisfied());

    public ValueTask<RuleOutcome> EvaluateAsync(FakeInput input, FakeParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(RuleOutcome.Satisfied());
}

[Rule("fake.abstract", "Abstract class with the attribute")]
internal abstract class AbstractAttributedRule : IRule<FakeInput, NoParameters>
{
    public abstract ValueTask<RuleOutcome> EvaluateAsync(
        FakeInput input, NoParameters parameters, CancellationToken ct);
}

internal abstract class AbstractBaseWithoutAttribute : IRule<FakeInput, NoParameters>
{
    public abstract ValueTask<RuleOutcome> EvaluateAsync(
        FakeInput input, NoParameters parameters, CancellationToken ct);
}

[Rule("fake.named", "Has a display name", DisplayName = "A friendly name", Deprecated = true)]
internal sealed class NamedRule : IRule<FakeInput, NoParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(FakeInput input, NoParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(RuleOutcome.Satisfied());
}

[Rule("fake.blank-name", "Has a blank display name", DisplayName = " ")]
internal sealed class BlankNameRule : IRule<FakeInput, NoParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(FakeInput input, NoParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(RuleOutcome.Satisfied());
}
