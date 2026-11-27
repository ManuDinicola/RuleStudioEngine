using System.Globalization;
using System.Text.Json;
using RulesEngine.Application;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure;

/// <summary>
/// Reads the JSON form of an expression node by node, so that one mistake does not hide the next. Stateless and
/// thread-safe.
/// </summary>
public sealed class JsonExpressionReader : IExpressionReader
{
    private const int MaxIdLength = 64;
    private const string UnknownKind = "must be one of 'rule', 'and', 'or', 'xor', 'not'";

    /// <inheritdoc />
    public ExpressionRead Read(JsonElement expression, string location)
    {
        ArgumentNullException.ThrowIfNull(location);

        var errors = new List<ValidationError>();
        try
        {
            var root = ReadNode(expression, location, errors);
            return new ExpressionRead(root, errors);
        }
        catch (InvalidOperationException)
        {
            // Raised when a string is decoded, for example an unpaired surrogate escape.
            return new ExpressionRead(
                new UnreadableDefinition(location, null),
                [new ValidationError(location, "contains a string that cannot be read")]);
        }
    }

    // Recursion is bounded by the depth limit of the parser that produced the element.
    private static NodeDefinition ReadNode(JsonElement element, string location, List<ValidationError> errors)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            return ReadObject(element, location, errors);
        }

        errors.Add(new ValidationError(location, "must be a JSON object"));
        return new UnreadableDefinition(location, null) { OrderIsUnreadable = true };
    }

    private static NodeDefinition ReadObject(JsonElement element, string location, List<ValidationError> errors)
    {
        var firstError = errors.Count;
        var members = JsonMembers.Read(element, location, errors);
        var id = ReadId(members, location, errors);
        var (order, orderIsUnreadable) = ReadOrder(members, location, errors);

        NodeDefinition node;
        if (!members.TryGetValue("kind", out var kind))
        {
            errors.Add(new ValidationError($"{location}.kind", "is required"));
            node = new UnreadableDefinition(location, order);
        }
        else
        {
            node = (kind.ValueKind == JsonValueKind.String ? kind.GetString() : null) switch
            {
                "rule" => ReadRule(members, location, order, errors),
                "and" => ReadGroup(members, location, order, LogicalOperator.And, id, firstError, errors),
                "or" => ReadGroup(members, location, order, LogicalOperator.Or, id, firstError, errors),
                "xor" => ReadGroup(members, location, order, LogicalOperator.Xor, id, firstError, errors),
                "not" => ReadGroup(members, location, order, LogicalOperator.Not, id, firstError, errors),
                _ => ReadUnknown(location, order, errors),
            };
        }

        // A group has done this already, before its children added their own errors.
        if (node is not GroupDefinition)
        {
            AttributeTo(id, firstError, errors);
        }

        return node with { Id = id, OrderIsUnreadable = orderIsUnreadable };
    }

    private static string? ReadId(
        Dictionary<string, JsonElement> members, string location, List<ValidationError> errors)
    {
        if (!members.TryGetValue("id", out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String
            && value.GetString() is { Length: <= MaxIdLength } id
            && !string.IsNullOrWhiteSpace(id))
        {
            return id;
        }

        errors.Add(new ValidationError($"{location}.id", "must be a non-empty string of at most 64 characters"));
        return null;
    }

    /// <summary>Marks the errors from <paramref name="firstError"/> onwards as those of one node.</summary>
    private static void AttributeTo(string? nodeId, int firstError, List<ValidationError> errors)
    {
        for (var i = firstError; i < errors.Count; i++)
        {
            errors[i] = errors[i] with { NodeId = nodeId };
        }
    }

    private static (int? Order, bool IsUnreadable) ReadOrder(
        Dictionary<string, JsonElement> members, string location, List<ValidationError> errors)
    {
        if (!members.TryGetValue("order", out var value))
        {
            return (null, false);
        }

        if (value.ValueKind == JsonValueKind.Number
            && int.TryParse(value.GetRawText(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var order))
        {
            return (order, false);
        }

        errors.Add(new ValidationError($"{location}.order", "must be a whole number"));
        return (null, true);
    }

    private static UnreadableDefinition ReadUnknown(string location, int? order, List<ValidationError> errors)
    {
        errors.Add(new ValidationError($"{location}.kind", UnknownKind));
        return new UnreadableDefinition(location, order);
    }

    private static RuleDefinition ReadRule(
        Dictionary<string, JsonElement> members, string location, int? order, List<ValidationError> errors)
    {
        JsonMembers.ReportUnknown(members, location, errors, "id", "kind", "order", "rule", "parameters");

        string? ruleId = null;
        if (!members.TryGetValue("rule", out var rule))
        {
            errors.Add(new ValidationError($"{location}.rule", "is required"));
        }
        else if (rule.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(rule.GetString()))
        {
            ruleId = rule.GetString();
        }
        else
        {
            errors.Add(new ValidationError($"{location}.rule", "must be a non-empty string"));
        }

        // Cloned so that the definition outlives the parsed document.
        JsonElement? parameters = members.TryGetValue("parameters", out var value) ? value.Clone() : null;

        return new RuleDefinition(location, order, ruleId, parameters);
    }

    private static GroupDefinition ReadGroup(
        Dictionary<string, JsonElement> members,
        string location,
        int? order,
        LogicalOperator logicalOperator,
        string? id,
        int firstError,
        List<ValidationError> errors)
    {
        JsonMembers.ReportUnknown(members, location, errors, "id", "kind", "order", "children");

        List<NodeDefinition>? children = null;
        if (!members.TryGetValue("children", out var array))
        {
            errors.Add(new ValidationError($"{location}.children", "is required"));
        }
        else if (array.ValueKind != JsonValueKind.Array)
        {
            errors.Add(new ValidationError($"{location}.children", "must be an array"));
        }

        AttributeTo(id, firstError, errors);

        if (array.ValueKind == JsonValueKind.Array)
        {
            children = [];
            foreach (var child in array.EnumerateArray())
            {
                var childLocation = string.Create(
                    CultureInfo.InvariantCulture, $"{location}.children[{children.Count}]");
                children.Add(ReadNode(child, childLocation, errors));
            }
        }

        return new GroupDefinition(location, order, logicalOperator, children);
    }
}
