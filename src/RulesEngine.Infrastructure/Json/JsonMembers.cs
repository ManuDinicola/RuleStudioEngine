using System.Text.Json;
using RulesEngine.Application.Validation;

namespace RulesEngine.Infrastructure.Json;

/// <summary>The fields of one JSON object in a rule-set file. Field names are case-sensitive.</summary>
internal static class JsonMembers
{
    /// <summary>Collects the fields, reporting any that appear twice; the first one wins.</summary>
    public static Dictionary<string, JsonElement> Read(
        JsonElement element, string location, List<ValidationError> errors)
    {
        var members = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var member in element.EnumerateObject())
        {
            if (!members.TryAdd(member.Name, member.Value))
            {
                errors.Add(new ValidationError(At(location, member.Name), "appears more than once"));
            }
        }

        return members;
    }

    public static void ReportUnknown(
        Dictionary<string, JsonElement> members,
        string location,
        List<ValidationError> errors,
        params ReadOnlySpan<string> known)
    {
        foreach (var name in members.Keys)
        {
            if (!known.Contains(name))
            {
                errors.Add(new ValidationError(At(location, name), "is not a known field"));
            }
        }
    }

    public static string At(string location, string name) => location.Length == 0 ? name : $"{location}.{name}";
}
