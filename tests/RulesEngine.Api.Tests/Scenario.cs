using System.Text.Json;

namespace RulesEngine.Api.Tests;

/// <summary>One golden scenario. Mistakes in a file are reported with its name, because analysts write them.</summary>
internal sealed record Scenario(
    string? RuleSetId, int? RuleSetVersion, JsonElement? RuleSet, JsonElement Context, bool ExpectedDecision)
{
    private static readonly string[] Fields =
        ["description", "ruleSetId", "ruleSetVersion", "ruleSet", "context", "expectedDecision"];

    public static Scenario Parse(string file, string text)
    {
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(text, new JsonDocumentOptions { AllowDuplicateProperties = false });
            root = document.RootElement.Clone();
        }
        catch (JsonException exception)
        {
            throw new FormatException($"{file}: not valid JSON. {exception.Message}", exception);
        }

        Require(root.ValueKind == JsonValueKind.Object, file, "must be a JSON object");
        foreach (var property in root.EnumerateObject())
        {
            Require(Fields.Contains(property.Name, StringComparer.Ordinal), file, $"unknown field '{property.Name}'");
        }

        var hasId = root.TryGetProperty("ruleSetId", out var id);
        var hasRuleSet = root.TryGetProperty("ruleSet", out var ruleSet);
        var hasVersion = root.TryGetProperty("ruleSetVersion", out var version);
        Require(hasId != hasRuleSet, file, "needs exactly one of 'ruleSetId' or 'ruleSet'");
        Require(!hasVersion || hasId, file, "'ruleSetVersion' needs 'ruleSetId'");
        Require(root.TryGetProperty("context", out var context), file, "needs 'context'");
        Require(
            root.TryGetProperty("expectedDecision", out var expected)
                && expected.ValueKind is JsonValueKind.True or JsonValueKind.False,
            file,
            "needs 'expectedDecision' as true or false");

        return new Scenario(
            hasId ? id.GetString() : null,
            hasVersion ? version.GetInt32() : null,
            hasRuleSet ? ruleSet : null,
            context,
            expected.GetBoolean());
    }

    private static void Require(bool condition, string file, string problem)
    {
        if (!condition)
        {
            throw new FormatException($"{file}: {problem}.");
        }
    }
}
