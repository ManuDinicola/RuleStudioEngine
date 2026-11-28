using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Api.Tests.RuleSets;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;

namespace RuleStudio.Api.Tests;

/// <summary>
/// A database failure is logged with its SQLSTATE and the name of the constraint, and never with what PostgreSQL says
/// about it: message and detail can quote row values.
/// </summary>
public sealed class DatabaseErrorLoggingTests(StudioDatabaseServer server)
{
    [Fact]
    public async Task A_database_failure_is_logged_with_its_SQLSTATE_and_constraint_only()
    {
        using var log = new CapturingLoggerProvider();
        await using var host = await RuleSetHost.CreateAsync(server, services => services.AddLogging(logging => logging
            .AddProvider(log)
            .AddFilter<CapturingLoggerProvider>(null, LogLevel.Trace)));
        await host.Database.ExecuteAsAdminAsync(
            """
            create function rules.refuse() returns trigger language plpgsql as $$
            begin
                raise exception 'SECRET-MESSAGE %', new.name
                    using errcode = '23514', constraint = 'ck_refused', detail = 'SECRET-DETAIL ' || new.name;
            end $$;
            create trigger refuse before insert on rules.rule_set for each row execute function rules.refuse();
            """);
        using var editor = await host.EditorAsync();

        using var response = await SendAsync(editor, HttpMethod.Post, Sets, NewSet("loan", "SECRET-NAME"));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var entries = log.Entries.ToArray();
        var error = Assert.Single(entries, entry => entry.Contains("Unexpected error:", StringComparison.Ordinal));
        Assert.Contains("SqlState 23514", error, StringComparison.Ordinal);
        Assert.Contains("constraint ck_refused", error, StringComparison.Ordinal);
        Assert.DoesNotContain(entries, entry => entry.Contains("SECRET", StringComparison.Ordinal));
    }
}
