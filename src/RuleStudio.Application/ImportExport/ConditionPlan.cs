using System.Text.Json;
using RuleStudio.Application.Graphs;
using RuleStudio.Domain;

namespace RuleStudio.Application.ImportExport;

/// <summary>Which stored version each imported pin stands for, and the versions that have to be created for that.</summary>
internal sealed class ConditionPlan
{
    private ConditionPlan()
    {
    }

    /// <summary>The stored (or planned) version of each pin of the definition.</summary>
    public Dictionary<ConditionRef, ConditionRef> Pins { get; } = [];

    /// <summary>The versions to create, in the order of their numbers for each condition.</summary>
    public List<PlannedVersion> Additions { get; } = [];

    /// <summary>
    /// A pin takes a version with the same content, whatever the order of its members: the one with the pinned number,
    /// else the latest. Without one, it takes the next number.
    /// </summary>
    /// <param name="imported">The inline definitions, already checked by <see cref="ExpressionImporter"/>.</param>
    /// <param name="existing">The conditions that exist.</param>
    public static ConditionPlan Create(
        IReadOnlyDictionary<ConditionRef, ConditionDefinition> imported,
        IReadOnlyDictionary<string, ExistingCondition> existing)
    {
        var plan = new ConditionPlan();
        foreach (var group in imported
            .OrderBy(item => item.Key.Id, StringComparer.Ordinal)
            .ThenBy(item => item.Key.Version)
            .GroupBy(item => item.Key.Id, StringComparer.Ordinal))
        {
            var found = existing.GetValueOrDefault(group.Key);
            var numbers = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var latest = 0;
            foreach (var version in found?.Versions ?? [])
            {
                var match = version.Definition.GetProperty("match").GetString()!;
                Remember(numbers, Content(match, version.Definition.GetProperty("clauses")), version.Version);
                latest = Math.Max(latest, version.Version);
            }

            var isNew = found is null;
            foreach (var (pin, definition) in group)
            {
                var content = Content(definition.Match, definition.Clauses);
                if (numbers.TryGetValue(content, out var same))
                {
                    plan.Pins.Add(pin, pin with { Version = same.Contains(pin.Version) ? pin.Version : same.Max() });
                    continue;
                }

                var next = pin with { Version = ++latest };
                Remember(numbers, content, next.Version);
                plan.Pins.Add(pin, next);
                plan.Additions.Add(new PlannedVersion(next, definition, isNew));
                isNew = false;
            }
        }

        return plan;
    }

    private static string Content(string match, JsonElement clauses) => match + "\n" + JsonInput.Canonical(clauses);

    private static void Remember(Dictionary<string, List<int>> numbers, string content, int version)
    {
        if (!numbers.TryGetValue(content, out var same))
        {
            numbers.Add(content, same = []);
        }

        same.Add(version);
    }
}
