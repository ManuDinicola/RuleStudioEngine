using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;

namespace RulesEngine.ArchitectureTests;

public sealed class DependencyTests
{
    [Theory]
    [InlineData("RulesEngine.Domain", "")]
    [InlineData("RulesEngine.Application", "RulesEngine.Domain")]
    [InlineData("RulesEngine.Rules", "RulesEngine.Domain")]
    [InlineData("RulesEngine.Infrastructure", "RulesEngine.Application,RulesEngine.Domain")]
    [InlineData("RulesEngine.Api", "RulesEngine.Application,RulesEngine.Infrastructure,RulesEngine.Rules")]
    public void Project_references_match_the_spec(string project, string expected)
    {
        var actual = LoadProject(project)
            .Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace((char)92, '/')))
            .Order(StringComparer.Ordinal);

        Assert.Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries), actual);
    }

    [Fact]
    public void Domain_has_no_package_references()
    {
        var domain = LoadProject("RulesEngine.Domain");

        Assert.Empty(domain.Descendants("PackageReference"));
        Assert.Empty(domain.Descendants("FrameworkReference"));
    }

    [Fact]
    public void Domain_does_not_depend_on_forbidden_namespaces() =>
        AssertNoDependency(
            "RulesEngine.Domain",
            "Microsoft.AspNetCore",
            "System.Text.Json",
            "System.IO",
            "System.Net",
            "System.Data",
            "RulesEngine.Application",
            "RulesEngine.Rules",
            "RulesEngine.Infrastructure",
            "RulesEngine.Api");

    [Fact]
    public void Rules_do_not_depend_on_io_namespaces() =>
        AssertNoDependency(
            "RulesEngine.Rules",
            "System.Net.Http",
            "System.Data",
            "Microsoft.EntityFrameworkCore",
            "Dapper");

    // The development scheme believes whatever a caller says. EngineAuthentication registers it only in Development,
    // so nothing else may name it.
    [Fact]
    public void Only_the_gated_registration_uses_the_development_scheme_handler() =>
        Assert.Equal(
            ["DevAuthHandler.cs", "EngineAuthentication.cs"],
            EngineFiles("*.cs", "DevAuthHandler"));

    [Fact]
    public void Only_the_development_settings_turn_the_development_scheme_on() =>
        Assert.Equal(["appsettings.Development.json"], EngineFiles("appsettings*.json", "DevAuth"));

    /// <summary>The names of the engine's source files, build output aside, that contain the text.</summary>
    private static IEnumerable<string> EngineFiles(string pattern, string text) =>
        Directory.EnumerateDirectories(Path.Combine(RepositoryRoot(), "src"), "RulesEngine.*")
            .SelectMany(project => Directory.EnumerateFiles(project, pattern, SearchOption.AllDirectories)
                .Where(file => Path.GetRelativePath(project, file).Split(Path.DirectorySeparatorChar)[0]
                    is not ("bin" or "obj")))
            .Where(file => File.ReadAllText(file).Contains(text, StringComparison.Ordinal))
            .Select(file => Path.GetFileName(file))
            .Order(StringComparer.Ordinal);

    private static void AssertNoDependency(string assemblyName, params string[] forbidden)
    {
        // Collecting coverage injects a tracker type, which uses System.IO, into the assembly under test.
        var result = Types.InAssembly(Assembly.Load(assemblyName))
            .That()
            .DoNotResideInNamespace("Coverlet")
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    private static XDocument LoadProject(string project) =>
        XDocument.Load(Path.Combine(RepositoryRoot(), "src", project, project + ".csproj"));

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RulesEngine.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory.FullName;
    }
}
