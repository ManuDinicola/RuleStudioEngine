using Microsoft.EntityFrameworkCore;
using Npgsql;
using RuleStudio.Infrastructure.Persistence;

namespace RuleStudio.Api.Tests.Persistence;

/// <summary>
/// PostgreSQL's error detail quotes row values, test contexts among them, and EF Core logs the error. So the
/// connection string cannot turn it on.
/// </summary>
public sealed class ErrorDetailTests(StudioDatabaseServer server)
{
    [Fact]
    public async Task A_connection_string_cannot_turn_error_detail_on()
    {
        await using var database = await server.CreateDatabaseAsync();
        var options = new DbContextOptionsBuilder<RuleStudioDbContext>();
        options.UseRuleStudioDatabase(database.ConnectionString(StudioDatabase.Studio) + ";Include Error Detail=true");
        await using var context = new RuleStudioDbContext(options.Options);
        context.RuleSets.AddRange(Entities.RuleSet(), Entities.RuleSet("other"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        context.ChangeTracker.Clear();
        context.RuleSets.Add(Entities.RuleSet("other"));

        var failure = await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync(TestContext.Current.CancellationToken));

        var detail = Assert.IsType<PostgresException>(failure.InnerException).Detail;
        Assert.DoesNotContain("other", detail, StringComparison.Ordinal);
    }
}
