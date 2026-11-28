using Npgsql;
using RulesEngine.Api.Tests;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(PostgresServer))]

namespace RulesEngine.Api.Tests;

/// <summary>One PostgreSQL 18 server for the whole test run. Each test gets its own database and engine role.</summary>
public sealed class PostgresServer : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    /// <summary>A new database with the rule-set tables of SPEC 2 section 9 and a role with the engine rights.</summary>
    internal async Task<TestDatabase> CreateDatabaseAsync()
    {
        var database = new TestDatabase(_container.GetConnectionString());
        await database.CreateAsync();
        return database;
    }

    /// <summary>A connection string to this server's host on a port where nothing listens.</summary>
    internal string UnreachableConnectionString()
    {
        using var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        probe.Start();
        var port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Host = "127.0.0.1",
            Port = port,
            Timeout = 2,
        }.ConnectionString;
    }
}
