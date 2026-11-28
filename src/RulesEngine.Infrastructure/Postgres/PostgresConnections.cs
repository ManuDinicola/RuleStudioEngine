using Npgsql;

namespace RulesEngine.Infrastructure.Postgres;

/// <summary>
/// How the engine connects to the rule-set database: pooled connections for loads, and one unpooled connection that
/// listens for changes.
/// </summary>
internal sealed class PostgresConnections : IDisposable, IAsyncDisposable
{
    /// <summary>The name under <c>ConnectionStrings</c>.</summary>
    public const string Name = "RulesEngine";

    // While a connection waits for notifications, Npgsql sends a keepalive after this much silence, so that a
    // connection that was dropped without a word is noticed.
    private const int ListenKeepAliveSeconds = 30;

    public PostgresConnections(string connectionString)
    {
        Queries = NpgsqlDataSource.Create(connectionString);

        var listening = new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false };
        if (listening.KeepAlive == 0)
        {
            listening.KeepAlive = ListenKeepAliveSeconds;
        }

        Listening = NpgsqlDataSource.Create(listening);
    }

    /// <summary>Pooled connections for the loads.</summary>
    public NpgsqlDataSource Queries { get; }

    /// <summary>Unpooled connections that are held open to listen.</summary>
    public NpgsqlDataSource Listening { get; }

    public void Dispose()
    {
        Queries.Dispose();
        Listening.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await Queries.DisposeAsync().ConfigureAwait(false);
        await Listening.DisposeAsync().ConfigureAwait(false);
    }
}
