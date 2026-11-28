namespace RulesEngine.Infrastructure.Tests;

/// <summary>A temporary rule-set folder, deleted when disposed.</summary>
internal sealed class RuleSetFolder : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("rulesets-").FullName;

    /// <summary>A minimal valid rule set with one rule.</summary>
    public static string Json(string id, int version, string rule = "loan.has-guarantor") =>
        $$"""
        { "id": "{{id}}", "version": {{version}}, "contextSchema": "loan-application",
          "expression": { "kind": "rule", "rule": "{{rule}}" } }
        """;

    public string PathOf(string file) => Path.Combine(Root, file);

    public void Write(string file, string content) => File.WriteAllText(PathOf(file), content);

    public void Delete(string file) => File.Delete(PathOf(file));

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
