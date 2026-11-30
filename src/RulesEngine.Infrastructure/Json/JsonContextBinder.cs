using System.Text.Json;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Ports.Driven;

namespace RulesEngine.Infrastructure.Json;

/// <summary>Binds a context with System.Text.Json. Stateless and thread-safe.</summary>
public sealed class JsonContextBinder : IContextBinder
{
    private readonly JsonShape _shape = new(RulesJson.Context);

    /// <inheritdoc />
    public ContextBinding Bind(JsonElement context, IReadOnlyList<InputRequirement> requirements)
    {
        ArgumentNullException.ThrowIfNull(requirements);

        var inputs = new Dictionary<Type, object>();
        var problems = new List<(JsonShapeError Error, IEnumerable<string> RuleIds)>();

        foreach (var requirement in requirements.GroupBy(requirement => requirement.InputType))
        {
            string[] ruleIds = [.. requirement.SelectMany(r => r.RuleIds).Distinct(StringComparer.Ordinal)];
            var errors = new List<JsonShapeError>();
            var input = _shape.Deserialize(context, requirement.Key, errors);

            if (input is not null)
            {
                inputs.Add(requirement.Key, input);
            }

            problems.AddRange(errors.Select(error => (error, (IEnumerable<string>)ruleIds)));
        }

        // Input types that share a field report it once, with the rules of all of them.
        ContextError[] merged =
        [
            .. problems
                .GroupBy(problem => problem.Error.Field, StringComparer.Ordinal)
                .Select(field => new ContextError(
                    field.Key,
                    field.First().Error.Message,
                    [.. field.SelectMany(problem => problem.RuleIds).Distinct(StringComparer.Ordinal)])),
        ];

        return merged.Length == 0
            ? new ContextBinding(inputs, [])
            : new ContextBinding(new Dictionary<Type, object>(), merged);
    }
}
