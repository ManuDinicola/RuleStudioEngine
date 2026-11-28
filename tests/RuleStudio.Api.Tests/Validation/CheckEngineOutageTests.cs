using System.Net;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Engine;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Validation;

public sealed class CheckEngineOutageTests(StudioDatabaseServer server)
{
    [Theory]
    [InlineData("validate")]
    [InlineData("test-run")]
    [InlineData("run")]
    public async Task Without_the_engine_the_answer_is_502(string call)
    {
        await using var database = await server.CreateDatabaseAsync();
        await using var api = new StudioApi().WithDatabase(database).WithEngine(
            new StubEngine((_, _) => throw new HttpRequestException("connection refused")));
        await using (var context = database.CreateContext())
        {
            context.RuleSets.Add(Entities.RuleSet());
            context.Drafts.Add(Entities.Draft(Single()));
            context.TestCases.Add(new TestCase
            {
                Id = Guid.CreateVersion7(),
                RuleSetId = Set,
                Name = "one",
                Context = Entities.Json(SpecContext),
                ExpectedDecision = true,
                UpdatedAt = Entities.Now,
                UpdatedBy = "ann",
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var viewer = await api.CreateClientAsync("vic", StudioRoles.Viewer);
        var (path, body) = call switch
        {
            "validate" => (Validate, Entities.Text(Single())),
            "test-run" => (TestRun, TestRunBody(Single())),
            _ => (Run, (string?)null),
        };

        using var response = await SendAsync(viewer, HttpMethod.Post, path, body);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("engine-unavailable", await response.ReadProblemTypeAsync());
    }
}
