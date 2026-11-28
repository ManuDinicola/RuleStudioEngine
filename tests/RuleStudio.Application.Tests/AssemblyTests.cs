using System.Reflection;

namespace RuleStudio.Application.Tests;

public sealed class AssemblyTests
{
    // The layer has no behaviour yet. This keeps "dotnet test" from reporting an empty test assembly.
    [Fact]
    public void The_application_assembly_loads() =>
        Assert.Equal("RuleStudio.Application", Assembly.Load("RuleStudio.Application").GetName().Name);
}
