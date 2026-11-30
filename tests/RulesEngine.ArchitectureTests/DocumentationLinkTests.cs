using System.Text.RegularExpressions;

namespace RulesEngine.ArchitectureTests;

public sealed partial class DocumentationLinkTests
{
    [Theory]
    [InlineData("README.md")]
    [InlineData("docs/architecture.md")]
    [InlineData("docs/rule-studio.md")]
    [InlineData("docs/demo/README.md")]
    [InlineData("docs/SPEC.md")]
    [InlineData("tests/RuleStudio.Web.E2E/README.md")]
    [InlineData("tests/scenarios/README.md")]
    public void Every_relative_link_and_anchor_resolves(string document)
    {
        var path = Path.Combine(RepositoryRoot(), document);
        var broken = new List<string>();

        foreach (Match match in Link().Matches(Prose(path)))
        {
            var target = match.Groups[1].Value;
            if (target.Contains("://", StringComparison.Ordinal))
            {
                continue;
            }

            var parts = target.Split('#', 2);
            var file = parts[0].Length == 0 ? path : Path.Combine(Path.GetDirectoryName(path)!, parts[0]);
            if (!File.Exists(file) && !Directory.Exists(file))
            {
                broken.Add(target);
            }
            else if (parts.Length == 2 && !Anchors(file).Contains(parts[1]))
            {
                broken.Add(target);
            }
        }

        Assert.Empty(broken);
    }

    // The text without its code blocks, where brackets and '#' mean something else.
    private static string Prose(string path) => CodeBlock().Replace(File.ReadAllText(path), string.Empty);

    // Anchors as GitHub makes them from headings. Repeated headings, which get a suffix, are not linked to.
    private static HashSet<string> Anchors(string path) =>
        [.. Heading().Matches(Prose(path)).Select(match => NotInAnchor()
            .Replace(match.Groups[1].Value.Trim().ToLowerInvariant(), string.Empty)
            .Replace(' ', '-'))];

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RulesEngine.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository was not found.");
    }

    [GeneratedRegex(@"\]\(([^)\s]+)\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"^```.*?^```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex CodeBlock();

    [GeneratedRegex(@"^#{1,6} (.+)$", RegexOptions.Multiline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"[^\p{L}\p{N} _-]")]
    private static partial Regex NotInAnchor();
}
