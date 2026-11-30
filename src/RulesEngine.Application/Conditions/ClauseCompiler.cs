using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using RulesEngine.Application.Contexts;

namespace RulesEngine.Application.Conditions;

/// <summary>Checks the value of a clause whose operator fits its field, and compiles the clause.</summary>
internal static partial class ClauseCompiler
{
    /// <summary>Reports a problem with the value of the clause.</summary>
    public delegate void ValueProblem(string message);

    private delegate bool Reader<T>(JsonElement element, out T value);

    /// <summary>Operators by field kind, in the order they are listed in messages.</summary>
    public static IReadOnlyList<string> OperatorsOf(FieldKind kind) => kind switch
    {
        FieldKind.Number => ["eq", "neq", "lt", "lte", "gt", "gte", "between", "in", "notIn"],
        FieldKind.String => ["eq", "neq", "startsWith", "endsWith", "contains", "in", "notIn"],
        FieldKind.Enum => ["eq", "neq", "in", "notIn"],
        FieldKind.Date or FieldKind.DateTime => ["before", "after", "onOrBefore", "onOrAfter", "between"],
        FieldKind.Boolean => ["isTrue", "isFalse"],
        _ => [],
    };

    /// <summary>The operators that apply to a field that may be null or absent, whatever its kind.</summary>
    public static IReadOnlyList<string> NullChecks { get; } = ["isNull", "isNotNull"];

    /// <summary>Compiles a clause; null when its value is wrong, which was then reported.</summary>
    /// <param name="field">The field as written.</param>
    /// <param name="target">The field in the schema.</param>
    /// <param name="op">An operator that fits <paramref name="target"/>.</param>
    /// <param name="value">The value as written, or null when there is none.</param>
    /// <param name="report">Receives the problem with the value.</param>
    public static ConditionClause? Compile(
        string field, ContextField target, string op, JsonElement? value, ValueProblem report)
    {
        if (op is "isNull" or "isNotNull" or "isTrue" or "isFalse")
        {
            if (value is not null)
            {
                report($"must not be given for '{op}'");
                return null;
            }

            return op switch
            {
                "isNull" => new ConditionClause(field, "null", _ => false, whenMissing: true),
                "isNotNull" => new ConditionClause(field, "not null", _ => true, whenMissing: false),
                "isTrue" => new ConditionClause(
                    field, "true", element => element.ValueKind == JsonValueKind.True, whenMissing: false),
                _ => new ConditionClause(
                    field, "false", element => element.ValueKind == JsonValueKind.False, whenMissing: false),
            };
        }

        if (value is not { } given)
        {
            report($"is required for '{op}'");
            return null;
        }

        var clause = new Clause(field, op, given, report);
        return target.Kind switch
        {
            FieldKind.Number => clause.Ordered<decimal>(
                ReadNumber, ReadContextNumber, Comparer<decimal>.Default, EqualityComparer<decimal>.Default,
                "a number in the decimal range"),
            FieldKind.String when op is "startsWith" or "endsWith" or "contains" => clause.Text(),
            FieldKind.String => clause.Ordered<string>(
                ReadString, ReadString, StringComparer.OrdinalIgnoreCase, StringComparer.OrdinalIgnoreCase,
                "a string"),
            FieldKind.Enum => clause.Ordered<string>(
                ReadEnum(target.EnumValues), ReadString, StringComparer.OrdinalIgnoreCase,
                StringComparer.OrdinalIgnoreCase, $"one of the enum values {string.Join(", ", target.EnumValues)}"),
            FieldKind.Date => clause.Ordered<DateOnly>(
                ReadDate, ReadDate, Comparer<DateOnly>.Default, EqualityComparer<DateOnly>.Default,
                "a date in the form YYYY-MM-DD"),
            FieldKind.DateTime => clause.Ordered<DateTimeOffset>(
                ReadDateTime, ReadContextDateTime, Comparer<DateTimeOffset>.Default,
                EqualityComparer<DateTimeOffset>.Default, "an ISO 8601 date-time with an offset"),
            _ => throw new InvalidOperationException($"No value operator applies to a field of kind {target.Kind}."),
        };
    }

    private static bool ReadNumber(JsonElement element, out decimal value)
    {
        value = default;
        return element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out value);
    }

    // A field with its own number handling may hold a number as a string.
    private static bool ReadContextNumber(JsonElement element, out decimal value)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            return decimal.TryParse(element.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        return ReadNumber(element, out value);
    }

    private static bool ReadString(JsonElement element, out string value)
    {
        value = element.ValueKind == JsonValueKind.String ? element.GetString()! : string.Empty;
        return element.ValueKind == JsonValueKind.String;
    }

    private static Reader<string> ReadEnum(IReadOnlyList<string> names) => (JsonElement element, out string value) =>
        ReadString(element, out value) && names.Contains(value, StringComparer.OrdinalIgnoreCase);

    private static bool ReadDate(JsonElement element, out DateOnly value)
    {
        value = default;
        return element.ValueKind == JsonValueKind.String
            && DateOnly.TryParseExact(
                element.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    private static bool ReadDateTime(JsonElement element, out DateTimeOffset value)
    {
        value = default;
        return element.ValueKind == JsonValueKind.String
            && Offset().IsMatch(element.GetString()!)
            && element.TryGetDateTimeOffset(out value);
    }

    // A context date-time without an offset (a DateTime field) is read as UTC, never as the server's local time.
    private static bool ReadContextDateTime(JsonElement element, out DateTimeOffset value)
    {
        if (ReadDateTime(element, out value))
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String
            && !Offset().IsMatch(element.GetString()!)
            && element.TryGetDateTime(out var local))
        {
            value = new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Utc));
            return true;
        }

        return false;
    }

    [GeneratedRegex(@"(?:[Zz]|[+-][0-9]{2}:[0-9]{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex Offset();

    private static string Symbol(string op) => op switch
    {
        "eq" => "=",
        "neq" => "!=",
        "lt" => "<",
        "lte" => "<=",
        "gt" => ">",
        "gte" => ">=",
        "before" => "before",
        "after" => "after",
        "onOrBefore" => "on or before",
        _ => "on or after",
    };

    private sealed class Clause(string field, string op, JsonElement value, ValueProblem report)
    {
        public ConditionClause? Ordered<T>(
            Reader<T> readValue,
            Reader<T> readContext,
            IComparer<T> comparer,
            IEqualityComparer<T> equality,
            string noun)
        {
            switch (op)
            {
                case "between":
                    return Between(readValue, readContext, comparer, noun);

                case "in" or "notIn":
                    return In(readValue, readContext, equality, noun);

                default:
                    if (!readValue(value, out var expected))
                    {
                        report($"must be {noun}");
                        return null;
                    }

                    Func<int, bool> holds = op switch
                    {
                        "eq" => order => order == 0,
                        "neq" => order => order != 0,
                        "lt" or "before" => order => order < 0,
                        "lte" or "onOrBefore" => order => order <= 0,
                        "gt" or "after" => order => order > 0,
                        _ => order => order >= 0,
                    };
                    return new ConditionClause(
                        field,
                        $"{Symbol(op)} {value.GetRawText()}",
                        element => readContext(element, out var actual) && holds(comparer.Compare(actual, expected)),
                        whenMissing: false);
            }
        }

        public ConditionClause? Text()
        {
            if (!ReadString(value, out var expected))
            {
                report("must be a string");
                return null;
            }

            Func<string, bool> holds = op switch
            {
                "startsWith" => actual => actual.StartsWith(expected, StringComparison.OrdinalIgnoreCase),
                "endsWith" => actual => actual.EndsWith(expected, StringComparison.OrdinalIgnoreCase),
                _ => actual => actual.Contains(expected, StringComparison.OrdinalIgnoreCase),
            };
            var words = op switch
            {
                "startsWith" => "starts with",
                "endsWith" => "ends with",
                _ => "contains",
            };
            return new ConditionClause(
                field,
                $"{words} {value.GetRawText()}",
                element => ReadString(element, out var actual) && holds(actual),
                whenMissing: false);
        }

        private ConditionClause? Between<T>(
            Reader<T> readValue, Reader<T> readContext, IComparer<T> comparer, string noun)
        {
            if (value.ValueKind != JsonValueKind.Array
                || value.GetArrayLength() != 2
                || !readValue(value[0], out var min)
                || !readValue(value[1], out var max))
            {
                report($"must be an array of two bounds, each {noun}");
                return null;
            }

            if (comparer.Compare(min, max) > 0)
            {
                report("the first bound must not be greater than the second");
                return null;
            }

            return new ConditionClause(
                field,
                $"between {value[0].GetRawText()} and {value[1].GetRawText()}",
                element => readContext(element, out var actual)
                    && comparer.Compare(actual, min) >= 0
                    && comparer.Compare(actual, max) <= 0,
                whenMissing: false);
        }

        private ConditionClause? In<T>(
            Reader<T> readValue, Reader<T> readContext, IEqualityComparer<T> equality, string noun)
        {
            var items = new HashSet<T>(equality);
            var valid = value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0;
            if (valid)
            {
                foreach (var item in value.EnumerateArray())
                {
                    if (!readValue(item, out var read))
                    {
                        valid = false;
                        break;
                    }

                    items.Add(read);
                }
            }

            if (!valid)
            {
                report($"must be a non-empty array, each item {noun}");
                return null;
            }

            var isIn = op == "in";
            var listed = string.Join(", ", value.EnumerateArray().Select(item => item.GetRawText()));
            return new ConditionClause(
                field,
                $"{(isIn ? "in" : "not in")} [{listed}]",
                element => readContext(element, out var actual) && items.Contains(actual) == isIn,
                whenMissing: false);
        }
    }
}
