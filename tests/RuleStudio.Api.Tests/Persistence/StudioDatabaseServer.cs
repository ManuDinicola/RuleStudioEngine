using Microsoft.EntityFrameworkCore;
using Npgsql;
using RuleStudio.Api.Tests.Persistence;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(StudioDatabaseServer))]

namespace RuleStudio.Api.Tests.Persistence;

/// <summary>
/// One PostgreSQL 18 server for the whole test run. Each test gets its own database, deployed as in production: the
/// roles script as the administrator, the migrations as <c>rules_migrator</c>, then the roles script again.
/// </summary>
public sealed class StudioDatabaseServer : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    // Roles belong to the server, not to a database, so two tests must not create or alter them at the same time.
    private readonly SemaphoreSlim _roles = new(1, 1);

    private readonly string _password = Guid.NewGuid().ToString("N");

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync()
    {
        _roles.Dispose();
        await _container.DisposeAsync();
    }

    /// <summary>A new database with nothing in it.</summary>
    internal async Task<StudioDatabase> CreateEmptyDatabaseAsync()
    {
        var name = "s" + Guid.NewGuid().ToString("N");
        var server = new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Pooling = false };
        await StudioDatabase.ExecuteAsync(server.ConnectionString, $"create database \"{name}\"");
        server.Database = name;
        return new StudioDatabase(server.ConnectionString, _password);
    }

    /// <summary>A new database with the schema and the roles.</summary>
    internal async Task<StudioDatabase> CreateDatabaseAsync()
    {
        var database = await CreateEmptyDatabaseAsync();
        await ApplyRolesAsync(database);
        await using (var context = database.CreateContext(StudioDatabase.Migrator))
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        await ApplyRolesAsync(database);
        return database;
    }

    /// <summary>Runs <c>deploy/db/roles.sql</c>, then gives the roles the test password, as a deployment does.</summary>
    internal async Task ApplyRolesAsync(StudioDatabase database)
    {
        var script = await ReadRolesScriptAsync();
        await _roles.WaitAsync(TestContext.Current.CancellationToken);
        try
        {
            await database.ExecuteAsAdminAsync(script);
            await database.ExecuteAsAdminAsync($"""
                alter role rules_migrator password '{_password}';
                alter role rules_studio password '{_password}';
                alter role rules_engine password '{_password}';
                """);
        }
        finally
        {
            _roles.Release();
        }
    }

    /// <summary>
    /// Widens a role and then runs the script, in one transaction. The script has to fail: the transaction is then
    /// never committed, which matters because roles belong to the whole server, which other tests share.
    /// </summary>
    internal async Task RunRolesScriptAfterAsync(StudioDatabase database, string widening)
    {
        var script = await ReadRolesScriptAsync();
        await _roles.WaitAsync(TestContext.Current.CancellationToken);
        try
        {
            await database.ExecuteAsAdminAsync($"begin;\n{widening};\n{script}");
        }
        finally
        {
            _roles.Release();
        }
    }

    private static Task<string> ReadRolesScriptAsync() => File.ReadAllTextAsync(
        Path.Combine(AppContext.BaseDirectory, "deploy", "roles.sql"), TestContext.Current.CancellationToken);
}
