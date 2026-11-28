using Npgsql;

namespace RulesEngine.Api.Tests;

/// <summary>
/// A database of its own with the <c>rule_set</c> and <c>rule_set_version</c> tables exactly as SPEC 2 section 9
/// defines them, and a login role with the rights of <c>rules_engine</c>: select on those two tables only. Rows are
/// written as Studio writes them.
/// </summary>
internal sealed class TestDatabase : IAsyncDisposable
{
    private const string Schema = """
        create schema rules;

        create table rules.rule_set (
          id              text primary key check (id ~ '^[a-z0-9]+([.-][a-z0-9]+)*$'),
          name            text not null,
          description     text,
          context_schema  text not null,
          created_at      timestamptz not null,
          created_by      text not null,
          archived_at     timestamptz,
          archived_by     text
        );

        create table rules.rule_set_version (
          rule_set_id      text not null references rules.rule_set(id),
          version          int  not null check (version > 0),
          context_schema   text not null,
          evaluation_mode  text not null check (evaluation_mode in ('ShortCircuit', 'Full')),
          expression       jsonb not null,
          graph            jsonb not null,
          status           text not null check (status in ('Published', 'Retired')),
          comment          text not null,
          published_at     timestamptz not null,
          published_by     text not null,
          retired_at       timestamptz,
          retired_by       text,
          primary key (rule_set_id, version)
        );
        """;

    private readonly string _server;
    private readonly string _name = "t" + Guid.NewGuid().ToString("N");
    private readonly string _role = "e" + Guid.NewGuid().ToString("N");
    private readonly string _password = Guid.NewGuid().ToString("N");

    public TestDatabase(string serverConnectionString) => _server = serverConnectionString;

    /// <summary>The engine's connection: the engine role, which may only read the two tables.</summary>
    public string EngineConnectionString => new NpgsqlConnectionStringBuilder(_server)
    {
        Database = _name,
        Username = _role,
        Password = _password,
    }.ConnectionString;

    private string AdminConnectionString => new NpgsqlConnectionStringBuilder(_server)
    {
        Database = _name,
        Pooling = false,
    }.ConnectionString;

    public async Task CreateAsync()
    {
        await ExecuteOnServerAsync($"""create database "{_name}" """);
        await ExecuteOnServerAsync($"""create role "{_role}" login password '{_password}'""");
        await ExecuteAsync($"""
            {Schema}
            grant connect on database "{_name}" to "{_role}";
            grant usage on schema rules to "{_role}";
            grant select on rules.rule_set, rules.rule_set_version to "{_role}";
            """);
    }

    public async Task AddRuleSetAsync(string id, string? description = null) =>
        await ExecuteAsync(
            """
            insert into rules.rule_set (id, name, description, context_schema, created_at, created_by)
            values (@id, @id, @description, 'loan-application', now(), 'test')
            """,
            ("id", id),
            ("description", description));

    /// <summary>Inserts a published version; with <paramref name="notify"/>, notifies in the same transaction.</summary>
    public async Task PublishAsync(
        string id, int version, string expression, bool notify = true, string mode = "ShortCircuit") =>
        await ExecuteAsync(
            $$"""
            begin;
            insert into rules.rule_set_version (
              rule_set_id, version, context_schema, evaluation_mode, expression, graph, status, comment,
              published_at, published_by)
            values (@id, @version, 'loan-application', @mode, @expression::jsonb, '{}', 'Published', 'test',
              now(), 'test');
            {{(notify ? "select pg_notify('rules_changed', @id);" : "")}}
            commit;
            """,
            ("id", id),
            ("version", version),
            ("mode", mode),
            ("expression", expression));

    public async Task RetireAsync(string id, int version) =>
        await ExecuteAsync(
            """
            begin;
            update rules.rule_set_version set status = 'Retired', retired_at = now(), retired_by = 'test'
            where rule_set_id = @id and version = @version;
            select pg_notify('rules_changed', @id);
            commit;
            """,
            ("id", id),
            ("version", version));

    /// <summary>Archives the rule set but leaves its versions published, so only the archive hides them.</summary>
    public async Task ArchiveAsync(string id) =>
        await ExecuteAsync(
            """
            begin;
            update rules.rule_set set archived_at = now(), archived_by = 'test' where id = @id;
            select pg_notify('rules_changed', @id);
            commit;
            """,
            ("id", id));

    /// <summary>Whether the engine role may connect. Existing connections are not affected.</summary>
    public async Task SetEngineLoginAsync(bool allowed) =>
        await ExecuteAsync($"""alter role "{_role}" {(allowed ? "login" : "nologin")}""");

    /// <summary>Terminates every connection of the engine role.</summary>
    public async Task KillEngineConnectionsAsync() =>
        await ExecuteAsync(
            "select pg_terminate_backend(pid) from pg_stat_activity where usename = @role", ("role", _role));

    /// <summary>The process ids of the engine's connections that are listening for changes.</summary>
    public async Task<IReadOnlyList<int>> ListenerProcessesAsync()
    {
        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "select pid from pg_stat_activity where usename = @role and query ilike 'listen%'", connection);
        command.Parameters.AddWithValue("role", _role);
        var processes = new List<int>();
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            processes.Add(reader.GetInt32(0));
        }

        return processes;
    }

    public async ValueTask DisposeAsync()
    {
        await ExecuteOnServerAsync($"""drop database if exists "{_name}" with (force)""");
        await ExecuteOnServerAsync($"""drop role if exists "{_role}" """);
    }

    private async Task ExecuteOnServerAsync(string sql)
    {
        var server = new NpgsqlConnectionStringBuilder(_server) { Pooling = false }.ConnectionString;
        await using var connection = new NpgsqlConnection(server);
        await connection.OpenAsync(CancellationToken.None);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    private async Task ExecuteAsync(string sql, params (string Name, object? Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(AdminConnectionString);
        await connection.OpenAsync(CancellationToken.None);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }
}
