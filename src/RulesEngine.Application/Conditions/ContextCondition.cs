using System.Text.Json;
using RulesEngine.Domain;

namespace RulesEngine.Application.Conditions;

/// <summary>
/// A condition compiled against a context schema, evaluated on the context JSON. Immutable and thread-safe.
/// </summary>
/// <param name="matchAll">True for <c>all</c>, false for <c>any</c>.</param>
/// <param name="clauses">One or more clauses.</param>
internal sealed class ContextCondition(bool matchAll, IReadOnlyList<ConditionClause> clauses) : ICondition
{
    private const string Separator = "; ";

    /// <summary>
    /// Every clause is evaluated. The reason lists every clause, except for a false <c>all</c>, which lists only the
    /// failing ones.
    /// </summary>
    /// <param name="context">The context as a <see cref="JsonElement"/>.</param>
    public RuleOutcome Evaluate(object context)
    {
        if (context is not JsonElement json)
        {
            throw new ArgumentException("A condition is evaluated on the context JSON.", nameof(context));
        }

        var results = clauses.Select(clause => clause.Evaluate(json)).ToList();
        var satisfied = matchAll
            ? results.TrueForAll(result => result.IsSatisfied)
            : results.Exists(result => result.IsSatisfied);

        var listed = matchAll && !satisfied ? results.Where(result => !result.IsSatisfied) : results;
        return new RuleOutcome(satisfied, string.Join(Separator, listed.Select(result => result.Reason)));
    }
}
