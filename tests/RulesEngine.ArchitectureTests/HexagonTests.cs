using System.Reflection;
using System.Text.RegularExpressions;
using NetArchTest.Rules;

namespace RulesEngine.ArchitectureTests;

/// <summary>The ports and adapters: what the core may know, and who may know the driven adapters.</summary>
public sealed partial class HexagonTests
{
    [Theory]
    [InlineData("RulesEngine.Application")]
    [InlineData("RuleStudio.Application")]
    public void Application_knows_no_technology(string assembly)
    {
        var result = Types.InAssembly(Assembly.Load(assembly))
            .That()
            .DoNotResideInNamespace("Coverlet")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Microsoft.AspNetCore",
                "Microsoft.EntityFrameworkCore",
                "Microsoft.Extensions.Configuration",
                "Microsoft.Extensions.Hosting",
                "Npgsql",
                "System.Data",
                "System.IO.File",
                "System.IO.Directory",
                "System.Net.Http",
                "RulesEngine.Infrastructure",
                "RulesEngine.Api",
                "RuleStudio.Infrastructure",
                "RuleStudio.Api")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Theory]
    [InlineData("RulesEngine.Application")]
    [InlineData("RuleStudio.Application")]
    public void Ports_are_interfaces_and_every_public_interface_is_a_port(string assembly)
    {
        var types = Assembly.Load(assembly).GetExportedTypes();
        var ports = types.Where(type => IsPort(type, assembly)).ToList();

        Assert.NotEmpty(ports);
        Assert.All(ports, port => Assert.True(port.IsInterface, $"{port.FullName} is not an interface."));
        Assert.All(
            types.Where(type => type.IsInterface),
            type => Assert.True(IsPort(type, assembly), $"{type.FullName} is not in a Ports folder."));
    }

    // Endpoints talk to the application; only the host wires the adapters behind it. The health check is the one
    // exception: what it checks is the adapter itself.
    [Theory]
    [InlineData("RulesEngine", "Program.cs")]
    [InlineData("RuleStudio", "DatabaseHealthCheck.cs,Program.cs")]
    public void Only_the_host_knows_the_driven_adapters(string system, string expected)
    {
        var actual = SourceFiles(system + ".Api")
            .Where(file => File.ReadAllText(file).Contains(system + ".Infrastructure", StringComparison.Ordinal))
            .Select(file => Path.GetFileName(file))
            .Order(StringComparer.Ordinal);

        Assert.Equal(expected.Split(','), actual);
    }

    // The folder says what a type is for, so it is the namespace too. The domains and the rules keep one namespace
    // each: rule authors import it, and the names of Studio's entities are in the EF Core migrations.
    [Theory]
    [InlineData("RulesEngine.Application")]
    [InlineData("RulesEngine.Infrastructure")]
    [InlineData("RulesEngine.Api")]
    [InlineData("RuleStudio.Application")]
    [InlineData("RuleStudio.Infrastructure")]
    [InlineData("RuleStudio.Api")]
    public void Namespaces_follow_folders(string project)
    {
        var root = ProjectFolder(project);
        var wrong = new List<string>();
        foreach (var file in SourceFiles(project))
        {
            var folder = Path.GetDirectoryName(Path.GetRelativePath(root, file))!;
            var expected = folder.Length == 0
                ? project
                : $"{project}.{folder.Replace(Path.DirectorySeparatorChar, '.')}";
            var declared = Namespace().Match(File.ReadAllText(file));
            if (declared.Success && declared.Groups[1].Value != expected)
            {
                wrong.Add($"{file}: {declared.Groups[1].Value}");
            }
        }

        Assert.Empty(wrong);
    }

    private static bool IsPort(Type type, string assembly) =>
        type.Namespace == assembly + ".Ports"
        || type.Namespace?.StartsWith(assembly + ".Ports.", StringComparison.Ordinal) == true;

    private static string ProjectFolder(string project) => Path.Combine(RepositoryRoot(), "src", project);

    private static IEnumerable<string> SourceFiles(string project)
    {
        var root = ProjectFolder(project);
        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(file => Path.GetRelativePath(root, file).Split(Path.DirectorySeparatorChar)[0]
                is not ("bin" or "obj"));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RulesEngine.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository was not found.");
    }

    [GeneratedRegex(@"^namespace ([\w.]+)", RegexOptions.Multiline)]
    private static partial Regex Namespace();
}
