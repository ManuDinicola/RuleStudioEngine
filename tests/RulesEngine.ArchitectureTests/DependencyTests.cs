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
    [InlineData("RuleStudio.Domain", "")]
    [InlineData("RuleStudio.Application", "RuleStudio.Domain")]
    [InlineData("RuleStudio.Infrastructure", "RuleStudio.Application,RuleStudio.Domain")]
    [InlineData("RuleStudio.Api", "RuleStudio.Application,RuleStudio.Infrastructure")]
    public void Project_references_match_the_spec(string project, string expected)
    {
        var actual = LoadProject(project)
            .Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace((char)92, '/')))
            .Order(StringComparer.Ordinal);

        Assert.Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries), actual);
    }

    // Studio and the engine are separate applications: they only talk over HTTP and the database.
    [Fact]
    public void Studio_projects_do_not_reference_engine_projects()
    {
        var projects = Directory.EnumerateDirectories(Path.Combine(RepositoryRoot(), "src"), "RuleStudio.*")
            .SelectMany(directory => Directory.EnumerateFiles(directory, "*.csproj"))
            .ToList();

        // Guards against the test passing because it found nothing.
        Assert.True(projects.Count >= 4, $"Found only {projects.Count} Rule Studio projects.");
        Assert.All(projects, project => Assert.DoesNotContain(
            XDocument.Load(project).Descendants()
                .Where(element => element.Name.LocalName is "ProjectReference" or "PackageReference" or "Reference"),
            reference => reference.Attribute("Include")!.Value.Contains("RulesEngine.", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("RulesEngine.Domain")]
    [InlineData("RuleStudio.Domain")]
    public void Domain_has_no_package_references(string project)
    {
        var domain = LoadProject(project);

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

    // Unlike the engine's domain, Studio's may use System.Text.Json: the canvas graph and the jsonb columns are JSON.
    [Fact]
    public void Studio_domain_does_not_depend_on_forbidden_namespaces() =>
        AssertNoDependency(
            "RuleStudio.Domain",
            "Microsoft.AspNetCore",
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "System.IO",
            "System.Net",
            "System.Data",
            "RuleStudio.Application",
            "RuleStudio.Infrastructure",
            "RuleStudio.Api",
            "RulesEngine");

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

    // SPEC 2 section 13: Studio's development scheme is registered only in Development. StudioAuthentication does
    // that (its tests build the host in Production and find no such scheme); nothing else may name the handler.
    [Fact]
    public void Only_the_gated_registration_uses_the_Studio_development_scheme_handler() =>
        Assert.Equal(
            ["DevAuthHandler.cs", "StudioAuthentication.cs"],
            SourceFiles("RuleStudio.*", "*.cs", "DevAuthHandler"));

    [Fact]
    public void Only_the_development_settings_name_a_Studio_development_user() =>
        Assert.Equal(["appsettings.Development.json"], SourceFiles("RuleStudio.*", "appsettings*.json", "DevAuth"));

    // SPEC 2 section 9: the migration bundle applies migrations, never the application.
    [Theory]
    [InlineData("Migrate(")]
    [InlineData("MigrateAsync")]
    [InlineData("EnsureCreated")]
    public void Studio_never_creates_or_migrates_its_database(string call)
    {
        var sources = Directory.EnumerateDirectories(Path.Combine(RepositoryRoot(), "src"), "RuleStudio.*")
            .SelectMany(project => Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories))
            .ToList();

        Assert.NotEmpty(sources);
        Assert.DoesNotContain(sources, file => File.ReadAllText(file).Contains(call, StringComparison.Ordinal));
    }

    /// <summary>The names of the engine's source files, build output aside, that contain the text.</summary>
    private static IEnumerable<string> EngineFiles(string pattern, string text) =>
        SourceFiles("RulesEngine.*", pattern, text);

    /// <summary>The names of the source files of the projects, build output aside, that contain the text.</summary>
    private static IEnumerable<string> SourceFiles(string projects, string pattern, string text) =>
        Directory.EnumerateDirectories(Path.Combine(RepositoryRoot(), "src"), projects)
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
