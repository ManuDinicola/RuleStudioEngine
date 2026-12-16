# Design: pluggable database and change notifications

Status: **draft, waiting for approval**. Nothing described here is built.
It extends SPEC 2 (`docs/SPEC-2.md`) and changes D6, D7, section 8 (publish) and section 9 (data model) of it.

Marks: **[agreed]** = asked for by the product owner. **[proposed]** = a detail chosen while writing, please check it.
Statements about today's code were checked by reading it. Nothing was run.

## Delivery rule

**[proposed]** All work stays on branches. Nothing is merged to `main` or pushed without the product owner's approval.

## 1. Intent

- The person who installs Rule Studio chooses the database engine by configuration. **[agreed]**
- Typical use: SQLite for development and tests, PostgreSQL in production. **[agreed]**
- The way engines learn about a change does not depend on the database technology. **[agreed]**
- With PostgreSQL, `LISTEN`/`NOTIFY` can be used. A message broker is another option. **[agreed]**
- The system runs with several instances. **[agreed]**
- Notifications are idempotent, retried and protected by a circuit breaker. **[agreed]**

## 2. Goals and non-goals

Goals: select PostgreSQL, SQLite or SQL Server without a code change; keep today's behaviour on PostgreSQL; several
Studio and engine instances; a change reaches every engine within 5 seconds in normal operation; no change is lost
for good when a notification is lost.

Non-goals (first version) **[proposed]**:

- MariaDB and MySQL. Microsoft's EF Core provider list showed Pomelo for EF Core 8 and 9 only on 2026-12-16, and this
  repository is on .NET 10. That page may be out of date: check again before deciding.
- Moving data from one database engine to another.
- Changing the database engine while a service runs.
- SQLite with more than one Studio or engine instance, or on a network share.
- The `Files` rule-set source. It stays as it is and ignores all settings of this design.

## 3. Approaches for the notifications

| Approach | Good | Trade-off |
|---|---|---|
| `LISTEN`/`NOTIFY` only (today) | Immediate, no extra server | PostgreSQL only |
| Broker only | Immediate, any database | A server to run; a message can be lost |
| Polling a change stamp only | Any database, no extra server, nothing lost | Delay up to one interval |
| **Change stamp, plus an optional accelerator (chosen [proposed])** | Correct with any database; immediate where possible | Two mechanisms to test |

The **database is the source of truth**. A notification is only a hint that something changed: it carries no state.
The change stamp makes the system correct. `NOTIFY` or a broker only makes it faster.

## 4. What exists today (checked in the code)

- `UseNpgsql` is the only way to configure `RuleStudioDbContext`. There is one set of migrations, for PostgreSQL.
- PostgreSQL-specific in Studio: `for update` / `for share` and `any(...)` in raw SQL, `jsonb_array_elements` in the
  usage queries, `xmin` as the draft's concurrency token, `ILike` in the rule-set search, `jsonb` columns, identity
  "always", regular-expression check constraints, `PostgresException` in the stores and in the error handler.
- Publish, retire and archive call `IRuleSetStore.TrySaveAndNotifyAsync`, which runs
  `pg_notify('rules_changed', <id>)` inside the transaction.
- The engine reads `rule_set` and `rule_set_version` with Npgsql. `PostgresRuleSetListener` listens, reloads
  everything on a notification, after a reconnection and every `RulesEngine:PollSeconds` (60), and retries with a
  delay from 1 s to 30 s, without jitter.
- A publish deletes the draft in its transaction, so a repeated publish request is refused and cannot create a second
  version. A repeated retire or archive is refused as well.
- Studio and engine projects must not reference each other (`DependencyTests`). Public interfaces in an Application
  project must be in `Ports`, and in the API projects only the named files may know the Infrastructure namespace
  (`HexagonTests`).

## 5. Configuration

The same keys apply to Studio and engine. Both must point to the same database.

```json
{
  "Database": { "Provider": "Postgres" },
  "Notifications": {
    "Provider": "Auto",
    "CheckIntervalSeconds": 2
  },
  "ConnectionStrings": {
    "RuleStudio": "...",
    "RulesEngine": "...",
    "Broker": "..."
  }
}
```

| Key | Values | Default |
|---|---|---|
| `Database:Provider` | `Postgres`, `Sqlite`, `SqlServer` | `Postgres` |
| `Notifications:Provider` | `Auto`, `PostgresNotify`, `Broker`, `Polling` | `Auto` |
| `Notifications:CheckIntervalSeconds` | 1 to 3600 | 2 |
| `RulesEngine:PollSeconds` | 1 to 86400 (existing: full reload) | 60 |
| `RulesEngine:RuleSetSource` | `Files`, `Database` | `Files` |

- `Auto` means `PostgresNotify` with PostgreSQL and `Polling` otherwise. A broker is used only when asked for.
- The change stamp is checked with **every** notification provider. `Polling` means: no accelerator.
- `RuleSetSource = Postgres` stays accepted and means `Database`, so existing deployments keep working.
- Startup fails with a clear message for: an unknown value; `PostgresNotify` without PostgreSQL; `Broker` without
  `ConnectionStrings:Broker`; a missing connection string.
- **[proposed]** `Sqlite` is refused when the environment is `Production`.

Example for development:

```sh
Database__Provider=Sqlite
ConnectionStrings__RuleStudio="Data Source=/data/rules.db"
ConnectionStrings__RulesEngine="Data Source=/data/rules.db;Mode=ReadOnly"
```

## 6. Design

### 6.1 Change stamp

A table with one row:

| Column | Type | Rule |
|---|---|---|
| `id` | small integer | primary key, always 1 |
| `value` | 64-bit integer | starts at 0 |

- The migration creates the row.
- Publish, retire and archive add 1 to `value` **in their transaction**, as the last statement before the commit, so
  the row is locked as briefly as possible. This serialises those three operations, which is acceptable: they are rare.
- `IRuleSetStore.TrySaveAndNotifyAsync` becomes `TrySaveAndMarkChangedAsync`. It no longer sends anything.

### 6.2 Studio: publishing a hint

New port in `RuleStudio.Application/Ports`:

```csharp
public interface IRuleSetChangePublisher
{
    // Never throws and returns at once. Losing a hint is allowed.
    void Publish(string ruleSetId);
}
```

- `PublishService` and `VersionService` call it **after** a successful commit.
- The implementation puts the hint in a bounded in-memory queue (100, oldest dropped). A background service sends it,
  so a slow broker never delays the HTTP answer. **[proposed]**
- Adapters: `PostgresNotify` (`pg_notify('rules_changed', id)`), `Broker`, and none for `Polling`.

### 6.3 Engine: reading and listening

In `RulesEngine.Infrastructure`, public so that adapter projects can implement them:

```csharp
public interface IPublishedRuleSetReader
{
    Task<long> ReadChangeStampAsync(CancellationToken ct);
    Task<IReadOnlyList<PublishedRuleSetRow>> ReadPublishedAsync(CancellationToken ct);
}

public interface IRuleSetChangeSubscriber
{
    // Runs until cancelled or until the connection fails.
    // Calls onChange once when it starts listening, then once per hint.
    Task ListenAsync(Action onChange, CancellationToken ct);
}
```

`PublishedRuleSetRow` is today's `PostgresRuleSetRow`. The loop of `PostgresRuleSetListener` becomes a generic
`RuleSetReloader`:

1. Wait for a hint or for `CheckIntervalSeconds`.
2. Read the change stamp. **Read it before the rule sets**, so that a change made during a load is seen next time.
3. If it **differs** from the stamp of the last successful load, or `PollSeconds` have passed, load everything.
4. Remember the stamp only after a successful load. A load with an invalid version counts as successful (D8).

Compare for inequality, not "greater": a restored backup can move the stamp backwards. The full reload every
`PollSeconds` also covers data changed by hand, which does not move the stamp. Readiness rules do not change.

### 6.4 Broker adapter

- The first broker is **Redis pub/sub**. **[proposed]** Channel `rules_changed`, payload = rule set id.
- Every engine instance receives every message (publish/subscribe). A shared work queue, where one consumer gets each
  message, is wrong here.
- A later RabbitMQ adapter uses a fanout exchange with one exclusive, auto-delete queue per instance.
- Delivery is at most once. That is enough: the change stamp catches what is lost.

### 6.5 Projects

| Project | Holds |
|---|---|
| `RuleStudio.Infrastructure` | Context, stores, portable queries, the contracts a provider implements |
| `RuleStudio.Infrastructure.{Postgres,Sqlite,SqlServer}` | Provider setup, migrations, locks, error classification |
| `RuleStudio.Infrastructure.Redis` | Broker publisher |
| `RulesEngine.Infrastructure` | Reloader, validation of loaded rows, the two interfaces |
| `RulesEngine.Infrastructure.{Postgres,Sqlite,SqlServer}` | Reader (and, for PostgreSQL, subscriber) |
| `RulesEngine.Infrastructure.Redis` | Broker subscriber |

`DependencyTests` and the Dockerfiles list projects and must be updated. The channel name stays duplicated on both
sides, with a test that the two are equal.

## 7. Database portability

| Today | Change |
|---|---|
| `for update` | Provider lock. SQL Server: `with (xlock, rowlock)`. `updlock` is not enough: it is compatible with shared locks |
| `for share` | Provider lock. SQL Server: `with (holdlock, rowlock)` |
| Row locks on SQLite | None exist. A write transaction (`begin immediate`) locks the whole database. Use WAL and a busy timeout |
| `any(...)` | Provider lock query. Keep the order by id, which avoids deadlocks |
| `jsonb_array_elements` | Load the graphs and count in C# (section 7.1) |
| `xmin` | Column `row_version` (UUID), new value on every write, used as concurrency token (section 7.2) |
| `ILike` | Column `search_text`, lower-cased by .NET, searched with `Like` and escaped wildcards. SQLite's `lower()` handles ASCII only |
| `jsonb` columns | `text` on SQLite, `nvarchar(max)` on SQL Server. The converters already produce strings |
| `DateTimeOffset` | SQLite cannot order or compare it: store UTC ticks as an integer. SQL Server: `datetimeoffset(6)` |
| `text` keys | SQL Server needs lengths: ids 100, names 200, descriptions and comments 2000, actor 256 **[proposed]** |
| Text comparison | SQL Server: binary collation on ids, names in unique keys and actors, so that case matters as in PostgreSQL |
| Identity "always" | The provider's identity column |
| Regular-expression checks | Kept on PostgreSQL. Elsewhere the existing `Slug.IsValid` is the only check |
| Schema `rules` | SQLite has no schemas: same table names without it |
| `PostgresException` | Provider error classifier: unique, foreign key, busy or deadlock |

- `UnexpectedErrorHandler` may only know the Application layer for this: add a port
  `IDatabaseErrorDescriber` that returns the error type, code and constraint name. It never returns the message, which
  can quote row values.
- Each provider has its own migrations, history table and design-time factory. The application still never migrates at
  startup; a script per provider applies them.
- Order by name can differ between providers. Tests must not rely on a language-specific order.

### 7.1 Usage queries

`CodeRuleUsage`, `GetUsagesAsync` and `CountUsageAsync` must keep their exact results:

- Counts: drafts and published versions of rule sets that are not archived.
- Usage list of a condition: drafts and **all** versions, retired and archived ones included.

Counting in C# reads every graph. **[proposed]** Accept it at first and measure with 1,000 versions. If it is too slow,
add a usage table that is written in the same transaction as the graph.

### 7.2 Draft concurrency token

A counter starting at 1 is **not** safe: a publish deletes the draft, a new draft would start at 1 again, and an old
entity tag would match it. Hence a random UUID. The ETag stays an opaque string. Tags read before the upgrade no
longer match, so an open editor gets one conflict and reloads.

## 8. Resilience

### 8.1 Idempotency

- A hint carries no state. The engine reads the current state, so duplicates and wrong order do no harm.
- A duplicate hint finds an unchanged stamp and loads nothing.
- One reload runs at a time; hints that arrive meanwhile are merged into one (as today).
- Publish, retire and archive are **not** retried automatically by Studio (see section 4 for repeated requests).

### 8.2 Retry

| Where | Policy |
|---|---|
| Publisher | 3 retries, exponential from 200 ms, jitter, 2 s per attempt, then give up and count it |
| Subscriber reconnection | Unlimited, 1 s doubling to 30 s, jitter |
| Stamp check and load | Same as today, plus jitter |

Jitter keeps many instances from reconnecting at the same moment.

### 8.3 Circuit breaker

Only around the **broker publisher**, outside the retry and the timeout: opens at a failure ratio of 0.5 with at least
2 publications in 1 minute, stays open for 30 s. **[proposed]** While it is open, hints are dropped and counted.

Be aware of its limited value: publications are rare and already sent in the background, so it mostly avoids useless
attempts during an outage. The subscriber needs no breaker: its reconnection delay does the same job.

Use `Microsoft.Extensions.Resilience` (Polly), with the version in `Directory.Packages.props`.

## 9. Several instances

- PostgreSQL and SQL Server: any number of Studio and engine instances. SQLite: one of each, on the same machine.
- `NOTIFY` reaches every listening engine. Each engine holds one direct connection to listen; a pooler in transaction
  mode (PgBouncer) breaks `LISTEN`.
- Studio instances must share the Data Protection keys (`RuleStudio:DataProtection:KeysPath`).
- Studio keeps engine tokens in memory (`AddInMemoryTokenCaches`). Several instances need sticky sessions or a
  distributed token cache. **Not part of this design**, but to be solved before scaling Studio.

## 10. Database rights

| Role | New rights |
|---|---|
| `rules_studio` | `select, update` on `change_stamp`; no `insert`, no `delete` |
| `rules_engine` | `select` on `change_stamp` |

`deploy/db/roles.sql` grants Studio everything on all tables, so it must revoke `insert` and `delete` on
`change_stamp`. SQL Server gets an equivalent script. SQLite has no roles: the engine opens the file read-only.

## 11. Observability

Keep `rules.ruleset.reload.failures` and `rules.ruleset.invalid`. Add:

| Metric | Service |
|---|---|
| `rules.changes.publish.failures` | Studio |
| `rules.changes.subscriber.reconnects` | Engine |
| `rules.changes.check.failures` | Engine |
| `rules.changes.seconds_since_last_check` | Engine |

Log each change of the circuit breaker's state. Without these, a broken broker is hidden by the polling.

## 12. Upgrade of an existing PostgreSQL installation

1. Stop **all** Studio instances. Old and new Studio must not run together: they use different concurrency tokens.
2. Run the migration bundle: it adds `change_stamp`, `row_version` and `search_text`, and fills `search_text`.
3. Run `roles.sql` again.
4. Deploy the engines. The old ones keep their snapshot and keep working until replaced.
5. Start the new Studio.

## 13. Tests

- One set of store tests, run against every provider. SQLite runs without Docker; PostgreSQL and SQL Server use
  Testcontainers, which needs Docker. **[proposed]** Add a CI workflow that runs all three (the repository has none),
  so that a developer without Docker still gets them checked.
- Concurrency, on every provider: two publishes of one rule set; a draft save during a publish; a condition archived
  during a publish that uses it; an old entity tag after publish and new draft.
- Propagation: a change reaches two engines within 5 s; with a lost hint; with duplicate hints; with the broker down;
  with a dropped listening connection; with a change made during a load.
- Configuration: every invalid combination of section 5 stops startup.

## 14. Milestones

Each one leaves all tests green.

| # | Content |
|---|---|
| M1 | Change stamp, publisher and subscriber interfaces, `PostgresNotify`, reloader. PostgreSQL only |
| M2 | Portability on PostgreSQL only: provider projects, `row_version`, `search_text`, usage queries, error port |
| M3 | SQLite |
| M4 | Redis broker with retry and circuit breaker |
| M5 | SQL Server |

M1 and M2 change no behaviour that a user sees, except the one-time conflict of section 7.2.

## 15. Acceptance criteria

- Changing only the configuration and running that provider's migrations switches the database.
- On every supported provider, the store and concurrency tests pass.
- With two engines, a publish is served by both within 5 s, with `Polling`, `PostgresNotify` and `Broker`.
- With the broker stopped, publishing still succeeds and engines catch up within the check interval.
- An existing PostgreSQL installation upgrades with the steps of section 12 and no data loss.

## 16. Open questions

1. Should SQLite really be refused in `Production`?
2. Is Redis the right first broker, or does the target environment already have another one?
3. Is SQL Server needed now? Without it, M5 can wait until someone asks.
4. Is a delay of 2 s acceptable without an accelerator?
