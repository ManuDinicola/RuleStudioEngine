using System.Text.Json;

namespace RulesEngine.Application.Conditions;

/// <summary>A compiled clause. Immutable and thread-safe; evaluation never throws.</summary>
/// <param name="field">The field as written, for the reason.</param>
/// <param name="expectation">What the clause expects, for the reason, e.g. <c>&gt;= 18</c>.</param>
/// <param name="test">Tests a present, non-null value. It may assume nothing about the value's kind.</param>
/// <param name="whenMissing">The result when the value is null or absent.</param>
internal sealed class ConditionClause(string field, string expectation, Func<JsonElement, bool> test, bool whenMissing)
{
    private readonly string[] _segments = field.Split('.');

    /// <summary>Evaluates the clause on the context JSON.</summary>
    public (bool IsSatisfied, string Reason) Evaluate(JsonElement context)
    {
        string actual;
        bool satisfied;
        try
        {
            var (value, isNull) = Find(context);
            if (value is { } present)
            {
                satisfied = test(present);
                actual = $"{field} = {Show(present)}";
            }
            else
            {
                satisfied = whenMissing;
                actual = isNull ? $"{field} = null" : $"{field} is absent";
            }
        }
        catch (InvalidOperationException)
        {
            // A string in the context that cannot be decoded; binding normally rejects it first.
            satisfied = false;
            actual = $"{field} cannot be read";
        }

        return (satisfied, $"{actual}, expected {expectation}");
    }

    /// <summary>
    /// The value at the path; null when it is absent, when it or an object above it is null, or when something above
    /// it is not an object. Names match without regard to case; when two match, the last wins, like binding.
    /// </summary>
    private (JsonElement? Value, bool IsNull) Find(JsonElement context)
    {
        var current = context;
        foreach (var segment in _segments)
        {
            if (current.ValueKind != JsonValueKind.Object)
            {
                return (null, false);
            }

            JsonElement? found = null;
            foreach (var property in current.EnumerateObject())
            {
                if (string.Equals(property.Name, segment, StringComparison.OrdinalIgnoreCase))
                {
                    found = property.Value;
                }
            }

            if (found is not { } next)
            {
                return (null, false);
            }

            current = next;
        }

        return current.ValueKind == JsonValueKind.Null ? (null, true) : (current, false);
    }

    private static string Show(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => "{...}",
        JsonValueKind.Array => "[...]",
        _ => value.GetRawText(),
    };
}
