namespace RulesEngine.Api.Tests;

/// <summary>A temporary rule-set folder.</summary>
internal sealed class TempRuleSets : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("api-rulesets-");

    public string Path => _folder.FullName;

    public void Add(string file, string id, int version) =>
        File.WriteAllText(
            System.IO.Path.Combine(Path, file),
            $$"""
            { "id": "{{id}}", "version": {{version}}, "contextSchema": "loan-application",
              "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }
            """);

    public void Dispose() => _folder.Delete(recursive: true);
}
