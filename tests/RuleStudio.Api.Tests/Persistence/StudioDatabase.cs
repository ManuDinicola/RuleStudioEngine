using Microsoft.EntityFrameworkCore;
using Npgsql;
using RuleStudio.Infrastructure.Persistence;

namespace RuleStudio.Api.Tests.Persistence;

/// <summary>The database of one test, with connections as each of the three roles.</summary>
internal sealed class StudioDatabase(string adminConnectionString, string rolePassword) : IAsyncDisposable
{
    public const string Migrator = "rules_migrator";
    public const string Studio = "rules_studio";
    public const string Engine = "rules_engine";

    public string ConnectionString(string role) => new NpgsqlConnectionStringBuilder(adminConnectionString)
    {
        Username = role,
        Password = rolePassword,
        Pooling = false,
    }.ConnectionString;

    /// <summary>A context as Studio configures it, connected as a role; by default the one Studio runs as.</summary>
    public RuleStudioDbContext CreateContext(string role = Studio)
    {
        var options = new DbContextOptionsBuilder<RuleStudioDbContext>();
        options.UseRuleStudioDatabase(ConnectionString(role));
        return new RuleStudioDbContext(options.Options);
    }

    public Task ExecuteAsAdminAsync(string sql) => ExecuteAsync(adminConnectionString, sql);

    public Task ExecuteAsAsync(string role, string sql) => ExecuteAsync(ConnectionString(role), sql);

    /// <summary>The rows of a query as the administrator, each as its columns joined by <c>|</c>.</summary>
    public async Task<IReadOnlyList<string>> QueryAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(adminConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var rows = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            var values = new object[reader.FieldCount];
            reader.GetValues(values);
            rows.Add(string.Join('|', values));
        }

        return rows;
    }

    public static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        var builder = new NpgsqlConnectionStringBuilder(adminConnectionString);
        var name = builder.Database;
        builder.Database = "postgres";
        await ExecuteAsync(builder.ConnectionString, $"drop database if exists \"{name}\" with (force)");
    }
}
