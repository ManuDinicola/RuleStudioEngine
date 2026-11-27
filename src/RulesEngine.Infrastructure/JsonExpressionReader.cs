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
        var members = JsonMembers.Read(element, location, errors);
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
                "and" => ReadGroup(members, location, order, LogicalOperator.And, errors),
                "or" => ReadGroup(members, location, order, LogicalOperator.Or, errors),
                "xor" => ReadGroup(members, location, order, LogicalOperator.Xor, errors),
                "not" => ReadGroup(members, location, order, LogicalOperator.Not, errors),
                _ => ReadUnknown(location, order, errors),
            };
        }

        return node with { OrderIsUnreadable = orderIsUnreadable };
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
        JsonMembers.ReportUnknown(members, location, errors, "kind", "order", "rule", "parameters");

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
        List<ValidationError> errors)
    {
        JsonMembers.ReportUnknown(members, location, errors, "kind", "order", "children");

        List<NodeDefinition>? children = null;
        if (!members.TryGetValue("children", out var array))
        {
            errors.Add(new ValidationError($"{location}.children", "is required"));
        }
        else if (array.ValueKind != JsonValueKind.Array)
        {
            errors.Add(new ValidationError($"{location}.children", "must be an array"));
        }
        else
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
