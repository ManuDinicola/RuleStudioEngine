# Rules Engine

Two services:

- **The rules engine**, a stateless .NET 10 service that evaluates a JSON context against an ordered set of business
  rules combined with `and`, `or`, `xor` and `not`, and returns a decision with its trace. Rules are code, or no-code
  [conditions](#conditions); rule sets combine and parameterise them. It reads rule sets from files or from
  PostgreSQL. Specification: [docs/SPEC.md](docs/SPEC.md).
- **Rule Studio**, a web app with an API to build, test and publish those rule sets into PostgreSQL. The engine does
  every evaluation. Specification: [docs/SPEC-2.md](docs/SPEC-2.md). User guide:
  [docs/rule-studio.md](docs/rule-studio.md). A narrated
  [demo video](docs/demo/README.md) shows it in use, and a [presentation](docs/presentation/README.md) with a
  narrated video explains how it works.

## Rule Studio with docker compose

The whole stack on this machine: PostgreSQL 18, the engine reading from it, and Rule Studio.

```sh
docker compose up --build        # then open http://127.0.0.1:5000
docker compose down -v           # removes the containers and the data
```

> **Development only.** Both services run as Development with `DevAuth`, so every caller says who it is, with no
> proof, and every password in `docker-compose.yml` is public. Never deploy the file or make its ports reachable from
> another machine. For a real deployment see [Deploying Rule Studio](#deploying-rule-studio).

- You are the user `developer` with the role Publisher.
- Studio is on `127.0.0.1:5000`, the engine on `127.0.0.1:8080`; `STUDIO_PORT` and `ENGINE_PORT` change them. The
  database has no port on this machine (`docker compose exec db psql -U postgres -d rules` opens a shell).
- Requests must use the host name `127.0.0.1` or `localhost` (`AllowedHosts`).
- Before the services start, three one-shot jobs run in turn: `db-roles` (`deploy/db/roles.sql`, then
  `set-passwords.sh`), `migrate` (the migration bundle) and `db-grants` (`roles.sql` again). The engine connects as
  `rules_engine`, Studio as `rules_studio`, the bundle as `rules_migrator`.
- The database and Studio's Data Protection keys are on volumes: `docker compose down` without `-v` keeps them.

The smoke test starts a stack of its own from clean, publishes a rule set and checks that the engine serves it within
5 seconds, replaces the Studio container and publishes again with the old antiforgery token, checks the published
addresses, the container users and the logs for passwords, and removes its stack. It needs `curl`, and on Windows
Git Bash. `STUDIO_PORT` and `ENGINE_PORT` avoid ports in use:

```sh
STUDIO_PORT=15000 ENGINE_PORT=18080 sh deploy/smoke-test.sh
```

## Run, test, measure

You need the .NET 10 SDK (`global.json` selects it).

```sh
dotnet build
dotnet test
dotnet run --project src/RulesEngine.Api --no-launch-profile -- --environment Development --urls http://localhost:8080
```

`--environment Development` turns on the [development sign-in](#authentication). Without it the service runs as
Production.

An evaluation against a loaded rule set needs no sign-in:

```sh
curl -s http://localhost:8080/api/v1/evaluations -H "Content-Type: application/json" -d '{
  "ruleSetId": "loan-eligibility",
  "context": { "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false },
               "amount": 25000, "hasGuarantor": true },
  "options": { "includeTrace": true }
}'
```

An inline expression needs the `RulesEngine.Studio` role. In Development, the caller states it in a header:

```sh
curl -s http://localhost:8080/api/v1/evaluations -H "Content-Type: application/json" \
  -H "Authorization: DevAuth RulesEngine.Studio" -d '{
  "contextSchema": "loan-application",
  "expression": { "kind": "rule", "rule": "loan.has-guarantor" },
  "context": { "applicant": { "age": 34, "countryCode": "FR" }, "amount": 25000, "hasGuarantor": true }
}'
```

Coverage and the golden scenarios (see [tests/scenarios](tests/scenarios/README.md); analysts add cases as JSON files):

```sh
dotnet test --collect:"XPlat Code Coverage"
dotnet test tests/RulesEngine.Api.Tests --filter FullyQualifiedName~ScenarioTests
```

## Add a rule

Adding a rule takes one class, its tests and a rule-set file. Nothing in Domain, Application, Infrastructure or Api
changes. This example checks a maximum loan amount.

**1. The rule**, in `src/RulesEngine.Rules/Rules`, one public type per file. Reuse an input record such as
`LoanApplication` when the rule reads the same context.

`MaximumAmountParameters.cs`

```csharp
using System.ComponentModel.DataAnnotations;

namespace RulesEngine.Rules;

public sealed record MaximumAmountParameters
{
    [Range(1, 1_000_000)]
    public required int MaximumAmount { get; init; }
}
```

`MaximumAmountRule.cs`

```csharp
using System.Globalization;
using RulesEngine.Domain;

namespace RulesEngine.Rules;

[Rule("loan.maximum-amount", "Amount is at most the configured maximum", DisplayName = "Maximum amount")]
public sealed class MaximumAmountRule : IRule<LoanApplication, MaximumAmountParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(
        LoanApplication input, MaximumAmountParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(input.Amount <= parameters.MaximumAmount
            ? RuleOutcome.Satisfied()
            : RuleOutcome.NotSatisfied(string.Create(
                CultureInfo.InvariantCulture,
                $"Amount {input.Amount} is above {parameters.MaximumAmount}")));
}
```

A rule without parameters uses `NoParameters`. Rules are singletons: keep them stateless, never use `DateTime.Now`,
`Random` or static mutable state (inject a `TimeProvider` if you need the date), and do no I/O. An input or parameter
type that JSON cannot bind stops the service at startup. `DisplayName` is optional (the id is shown without it), and
`Deprecated = true` marks a rule that new rule sets should no longer use; it still runs.

The input record of a rule needs a context schema: `[ContextSchema("loan-application", "Loan application")]`, as on
`LoanApplication`. A rule whose input type has none, two types with the same schema id, or a blank id or name stop the
service at startup. See [Context schemas](#context-schemas).

**2. Its tests**, `tests/RulesEngine.Rules.Tests/MaximumAmountRuleTests.cs`: satisfied, not satisfied and the
boundary. `Applications.With()` builds an application with an amount of 25000.

```csharp
using RulesEngine.Domain;

namespace RulesEngine.Rules.Tests;

public sealed class MaximumAmountRuleTests
{
    [Theory]
    [InlineData(25001, true)]
    [InlineData(25000, true)]
    [InlineData(24999, false)]
    public async Task Satisfied_up_to_the_maximum(int maximum, bool expected)
    {
        var outcome = await new MaximumAmountRule().EvaluateAsync(
            Applications.With(),
            new MaximumAmountParameters { MaximumAmount = maximum },
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, outcome.IsSatisfied);
        Assert.Equal(expected ? null : "Amount 25000 is above 24999", outcome.Reason);
    }
}
```

**3. A rule-set file** that uses its id, for example `src/RulesEngine.Api/rulesets/small-loan.v1.json`:

```json
{
  "id": "small-loan",
  "version": 1,
  "contextSchema": "loan-application",
  "expression": {
    "kind": "rule",
    "rule": "loan.maximum-amount",
    "parameters": { "maximumAmount": 50000 }
  }
}
```

Run `dotnet test`. A new version of an existing rule set becomes the default for callers that name no version, so
check the callers and the tests of that rule set before adding one.

## Context schemas

`GET /api/v1/context-schemas` returns `[{ "id", "name", "jsonSchema" }]`, sorted by id. It lists every record with
`[ContextSchema]` in the rules assembly. `jsonSchema` describes the fields a context can set; computed and ignored
members are left out.

| C# type | JSON schema |
|---|---|
| `string` | `"type": "string"` |
| `bool` | `"type": "boolean"` |
| integer types | `"type": "integer"` |
| `decimal`, `double`, `float` | `"type": "number"` |
| `DateOnly` | `"type": "string", "format": "date"` |
| `DateTimeOffset`, `DateTime` | `"type": "string", "format": "date-time"` |
| enum | `"type": "string"` with `enum` (the member names) |
| record | `"type": "object"` with `properties` and, when some are required, `required` |
| list | `"type": "array"` with `items` |
| dictionary | `"type": "object"` with `additionalProperties` |

A nullable field has `null` in its type, such as `["integer", "null"]`, and a nullable enum also lists `null` in
`enum`. A field that is not in `required` may be left out of a context. A recursive type repeats through `$ref`.

In a context, an enum is its name as a string (any case); numbers are rejected, and so are combined names such as
`"Red,Green"` unless the enum has `[Flags]`. An enum type with its own `[JsonConverter]` is read and described by that
converter instead.

To write one step by step, see [Create a context class in C#](docs/rule-studio.md#create-a-context-class-in-c).

Each rule set names one context schema, and so does each inline evaluation request:

```json
{ "contextSchema": "loan-application",
  "expression": { "kind": "rule", "rule": "loan.has-guarantor" },
  "context": { "applicant": { "age": 34, "countryCode": "FR" }, "amount": 25000, "hasGuarantor": true } }
```

`contextSchema` is required with `expression` and rejected with `ruleSetId` (both `request-invalid`). An unknown id is
a `definition-invalid` error at `contextSchema`: in an inline request the answer is `expression-invalid`.

The context is bound to the schema's whole record before any rule runs. A missing required field is `context-invalid`
even when no rule reads it. Each error lists in `ruleIds` the rules of the expression that use the record; the list is
empty when the expression has none.

## Rule sets

One JSON file per rule-set version, directly in the rule-set folder. File names are free; the `id` and `version`
inside the file count. Only `*.json` files are read, and names starting with a dot are ignored.

- A definition is `{ "id", "version", "description"?, "evaluationMode"?, "contextSchema", "expression" }`.
- `contextSchema` is required and names a [context schema](#context-schemas). Every rule of the expression must read
  that schema's record, otherwise the error is `rule-input-mismatch`.
- A node is `{ "kind": "rule", "order", "rule", "parameters" }`, `{ "kind": "condition", "order", "condition" }` or
  `{ "kind": "and" | "or" | "xor" | "not", "order", "children" }`. `xor` means exactly one child is true. See
  [Conditions](#conditions).
- `order` is required on every node except the root and unique among siblings. The root is depth 1.
- Any node may have an `id`: a non-empty string of at most 64 characters, unique within the expression (case matters).
  The trace returns it as `nodeId`, and so do the errors about that node and the `rule-failed` problem. Without an
  `id` there is no `nodeId` member.
- Unknown fields are errors. `evaluationMode` is `ShortCircuit` (default) or `Full`.
- Check a definition without deploying it: `POST /api/v1/rulesets/validate`, which needs the
  [`RulesEngine.Studio` role](#authentication).

### Conditions

A condition is a no-code rule, usually written in Rule Studio and inlined at publish:

```json
{ "kind": "condition", "id": "n-adult", "order": 10, "condition": {
    "id": "applicant.is-adult", "version": 2, "match": "all",
    "clauses": [ { "field": "applicant.age", "operator": "gte", "value": 18 } ] } }
```

- `id` is a slug (`^[a-z0-9]+([.-][a-z0-9]+)*$`), `version` is 1 or more, `match` is `all` or `any`, and there are 1
  to 20 clauses. The trace names the node `applicant.is-adult@2`.
- `field` is a dot path into the context schema; segments match without regard to case. Arrays, dictionaries,
  polymorphic types and objects that are never null are not fields (`condition-field-unknown`).
- Operators by field type (anything else is `condition-operator-invalid`):

| Field (JSON schema) | Operators | Value |
|---|---|---|
| `integer`, `number` | `eq`, `neq`, `lt`, `lte`, `gt`, `gte` / `between` / `in`, `notIn` | number / `[min, max]` / non-empty array |
| `string` | `eq`, `neq`, `startsWith`, `endsWith`, `contains` / `in`, `notIn` | string / non-empty array |
| `string` with `enum` | `eq`, `neq` / `in`, `notIn` | an enum name / non-empty array of them |
| `string`, format `date` | `before`, `after`, `onOrBefore`, `onOrAfter` / `between` | `YYYY-MM-DD` / `[from, to]` |
| `string`, format `date-time` | as `date` | ISO 8601 with an offset |
| `boolean` | `isTrue`, `isFalse` | none |
| nullable or optional, or below such an object | `isNull`, `isNotNull` | none |

- A value that does not fit is `condition-value-invalid`: a number outside the `decimal` range, `min` above `max`,
  a name outside the enum, a value given to an operator that takes none.
- Strings and enum names compare ordinally without regard to case; numbers compare as `decimal`; date-times compare
  as instants. A context date-time without an offset is read as UTC.
- A null or absent value, or a null object above it, makes `isNull` true, `isNotNull` false and every other operator
  false. So does a context number outside the `decimal` range.
- The reason reads `applicant.age = 16, expected >= 18`; a missing value reads `applicant.age is absent`. `any`
  lists every clause and a false `all` lists the failing ones, separated by `; `. Reasons quote the context, like rule
  reasons, and are never logged.

**Startup.** Any invalid file, a missing folder or a folder without rule-set files stops the service. Each problem is
logged with the file name.

**Reload.** Changes apply without a restart, within 5 seconds. The whole folder is validated as one snapshot: if it
is invalid, the previous one stays active, an error is logged and `rules.ruleset.reload.failures` increases.
Evaluations in progress finish on the version they started with.

- Besides file notifications, the service compares the files every 2 seconds. This covers a deleted and recreated
  folder, slow polling and Kubernetes ConfigMap updates (see Known limitations).
- On volumes without file notifications, you may also set `DOTNET_USE_POLLING_FILE_WATCHER=true`.
- Replace several files at once where you can, for example by swapping the folder. Files copied one by one more than
  half a second apart can count a failure, or briefly mix old and new rule sets.

### Rule sets from PostgreSQL

With `RuleSetSource` set to `Postgres`, the engine reads the versions that Rule Studio publishes, instead of the
folder. The connection string is `ConnectionStrings:RulesEngine` (environment variable
`ConnectionStrings__RulesEngine`); without one the service does not start.

- The engine loads every `Published` row of `rules.rule_set_version` whose `rules.rule_set` row has `archived_at` null.
  Retired versions and archived rule sets answer `404`.
- Each row becomes a definition: `id` (`rule_set_id`), `version`, `description` (of the rule set), `evaluationMode`,
  `contextSchema` and `expression`. The `expression` column holds the expression only. `GET /api/v1/rulesets/{id}`
  returns that definition.
- The engine role needs `connect` on the database, `usage` on schema `rules` and `select` on `rules.rule_set` and
  `rules.rule_set_version`, nothing else.
- It reloads everything on each notification on channel `rules_changed` (any payload), after each reconnection of
  that listening connection, and every `PollSeconds` in case a notification was lost. A change is served within 5
  seconds of the `NOTIFY`.
- A TCP connection to PostgreSQL that is dropped silently (for example by a firewall) raises no error at once, and
  notifications sent on it are lost. Until the engine notices, only the poll picks up changes, so a publish can take
  up to `PollSeconds` (60 by default) to be served, not 5 seconds. The listening connection sends a keepalive after
  30 seconds of silence (change it with `Keepalive` in the connection string); in one local test, with a proxy that
  stopped passing data, the engine noticed after about 1 minute and reconnected. The automated tests do not cover this
  case.
- A version that fails validation, for example because a rule it uses was removed, is logged, counted in
  `rules.ruleset.invalid` and answers `503` `ruleset-unavailable`. The rest keeps working. If it is the highest
  version, requests without a version get `503` too: a lower version is never served in its place.
- The service starts without the database: it is alive at once and ready after the first successful load (an empty
  table counts). Until then rule-set requests answer `503`. A failed load keeps the rule sets already loaded, logs an
  error and increases `rules.ruleset.reload.failures`. Loading and listening retry with backoff (1 to 30 seconds).

## Authentication

Two operations need the app role `RulesEngine.Studio`: an evaluation with an inline `expression`, and
`POST /api/v1/rulesets/validate`. Everything else is anonymous: evaluations by `ruleSetId`, the other `GET`
endpoints, health and the OpenAPI document.

Without a valid sign-in the answer is `401` `unauthorized`; signed in without the role, `403` `forbidden`. Both are
checked before the request is validated. For an inline evaluation the body must first be read, so a body that is too
large, not `application/json` or not a JSON object gets that error instead. Role names are case-sensitive.

Callers are authenticated only for those two operations. The others ignore the `Authorization` header, so a bad
token or an unreachable tenant does not affect them. If a caller cannot be checked, the answer is `401`.

**Microsoft Entra ID** is on when `AzureAd:ClientId` is set. The caller sends `Authorization: Bearer <token>`, an
application (client-credentials) token with the role in its `roles` claim. A delegated token, one with a scope claim
(`scp`), is `403` even when the user has the role.

| Setting | Environment variable | Value |
|---|---|---|
| `AzureAd:Instance` | `AzureAd__Instance` | `https://login.microsoftonline.com/` |
| `AzureAd:TenantId` | `AzureAd__TenantId` | The tenant's GUID or a verified domain; `common`, `organizations` and `consumers` stop startup |
| `AzureAd:ClientId` | `AzureAd__ClientId` | The client id of the engine's app registration |

In that app registration, define the app role `RulesEngine.Studio` with applications as its allowed member type, and
set the access token version to 2. Grant the role to the identity of each calling application, which then requests a
client-credentials token for the scope `<engine client id>/.default` (or `<engine App ID URI>/.default`).
`AzureAd:Authority` must not be set: it would replace the tenant's own, so it stops startup. These
steps have not been tried against a tenant: the tests use locally signed tokens. A `ClientId` without the other
settings stops startup.

**Development sign-in (`DevAuth`)** is for local use only. The header `Authorization: DevAuth <role>[,<role>]`
makes the caller whoever it says, with no proof. It is registered only when **both** the environment is Development
(`ASPNETCORE_ENVIRONMENT=Development`) and `RulesEngine:Authentication:DevAuth` is `true`, which
`appsettings.Development.json` sets. **Never run a reachable deployment as Development.** Entra ID and `DevAuth` can
be on together; the header's first word picks one.

With neither, no caller can use the two protected operations.

## Settings

Section `RulesEngine` of `appsettings.json`, or environment variables such as `RulesEngine__MaxDepth`. Invalid
settings stop startup. They are read once.

| Setting | Default | Meaning |
|---|---|---|
| `RuleSetSource` | `Files` | `Files` (the rule-set folder) or `Postgres` ([rule sets from PostgreSQL](#rule-sets-from-postgresql)) |
| `RuleSetsPath` | `rulesets` | Rule-set folder; relative paths start at the content root, which is the working directory |
| `PollSeconds` | `60` | With `Postgres`, how often everything is reloaded besides notifications (1 to 86400) |
| `AllowInlineExpressions` | `true` | Whether callers may send an `expression` |
| `MaxDepth` | `10` | Deepest expression (1 to 100) |
| `MaxNodes` | `200` | Most nodes in one expression; also applies to rule-set files |
| `MaxRequestBodyBytes` | `262144` | Largest request body |
| `Authentication:DevAuth` | `false` (`true` in `appsettings.Development.json`) | Whether the [development sign-in](#authentication) is registered; ignored outside Development |

## API

The OpenAPI document is at `/openapi/v1.json`.

| Method | Path | Purpose |
|---|---|---|
| POST | `/api/v1/evaluations` | Evaluate a context against a rule set or an inline expression |
| GET | `/api/v1/context-schemas` | Context schemas: `id`, `name`, `jsonSchema` |
| GET | `/api/v1/rules` | Registered rules: `id`, `displayName`, `description`, `contextSchema`, `parameterSchema`, `deprecated` |
| GET | `/api/v1/rulesets` | Loaded rule sets and versions |
| GET | `/api/v1/rulesets/{id}?version=` | One definition, as written |
| POST | `/api/v1/rulesets/validate` | `200` with `valid` and `errors` |
| GET | `/health/live`, `/health/ready` | Liveness; readiness once the rule sets are loaded |

Errors are Problem Details; switch on `type`. No response ever holds a partial decision.

| `type` | Status |
|---|---|
| `request-invalid` | 400 (other 4xx statuses when the web server rejects the request, such as 408) |
| `inline-disabled`, `context-invalid` | 400 |
| `unauthorized` | 401 |
| `forbidden` | 403 |
| `ruleset-not-found` | 404 |
| `payload-too-large` | 413 |
| `unsupported-media-type` | 415 |
| `expression-invalid` | 422 |
| `rule-failed` (with `ruleId`, `path`, `nodeId`, `evaluationId`), `internal-error` | 500 |
| `ruleset-unavailable` (PostgreSQL source: the version failed validation, or nothing is loaded yet) | 503 |

The errors of `request-invalid`, `expression-invalid` and the validate endpoint are
`{ "location", "message", "code", "nodeId"? }`. `code` is one of:

| `code` | Meaning |
|---|---|
| `rule-unknown` | The rule is not registered |
| `rule-input-mismatch` | The rule reads another context schema than the rule set or request names |
| `parameters-invalid` | Rule parameters are missing or invalid |
| `limits-exceeded` | The expression is deeper than `MaxDepth` or has more than `MaxNodes` nodes |
| `gate-min-inputs` | `and`, `or` or `xor` has fewer than 2 children |
| `not-single-input` | `not` does not have exactly 1 child |
| `node-id-duplicate` | Two nodes have the same `id` |
| `condition-field-unknown` | A clause names a field the context schema does not have, or one a condition cannot use |
| `condition-operator-invalid` | A clause's operator does not exist or does not fit the field |
| `condition-value-invalid` | A clause's value is missing, not allowed or does not fit the operator |
| `definition-invalid` | Any other problem |

Behaviour beyond the specification, or departing from it:

- Unknown request fields are rejected. Unknown fields inside `context` are ignored. Request JSON is strict: no
  comments, trailing commas or repeated fields.
- Inline responses have no `ruleSetId` or `ruleSetVersion`.
- An error response lists at most 100 errors, then says how many more there are.
- An expression over `MaxNodes` reports only that error.

## Observability and privacy

The context can hold personal data. At the default log level and above, logs and telemetry never contain the
context, the trace or rule reasons. **A failing rule is logged with exception types and stack traces but no exception
messages**, because a message can quote request data. Do not set log levels to `Debug` or `Trace` in production.

- **Logs:** JSON on the console, with trace and span ids. Each decision logs `evaluationId`, rule set, version,
  decision and duration. `Microsoft.AspNetCore` logs from `Warning`.
- **Export:** traces and metrics go over OTLP **only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set**. Without it the
  service makes no outbound call. `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` and `..._METRICS_ENDPOINT` can redirect one
  signal, but only when the general endpoint is also set; alone they export nothing, and startup logs a warning.
  Other standard `OTEL_*` exporter variables, such as headers and protocol, apply when export is on. The service name
  is `rules-engine` unless `OTEL_SERVICE_NAME` is set.
- **Traces:** W3C `traceparent` is honoured. The server span has the tag `rules.evaluation.id`. Health probes are not
  traced.

| Metric | Kind | Tags |
|---|---|---|
| `rules.evaluations` | counter | `ruleset`, `version`, `decision` |
| `rules.evaluation.duration` | histogram (ms) | `ruleset` |
| `rules.errors` | counter | `rule` |
| `rules.ruleset.reload.failures` | counter | |
| `rules.ruleset.invalid` | counter, once per invalid version per load (PostgreSQL source) | `ruleset`, `version` |

Inline expressions are tagged `(inline)`.

## Container and deployment

```sh
docker build -t rules-engine .
docker run --rm -p 8080:8080 rules-engine
```

The image runs as Production: inline expressions and validation need an Entra ID token (see
[Authentication](#authentication)). For local use only, such as docker compose, run it as Development to accept the
`DevAuth` header, and publish the port to this machine only:

```sh
docker run --rm -p 127.0.0.1:8080:8080 -e ASPNETCORE_ENVIRONMENT=Development rules-engine
```

To replace the rule sets baked into the image, mount a folder: `-v /path/to/rulesets:/app/rulesets:ro`. If the
mounted rule sets are invalid, the container exits with a non-zero code and logs each problem. The code is 139 when
the service is the container's first process, and 134 with `docker run --init`; neither means a memory fault here.

All tests also run on Linux; on Windows the two ConfigMap tests are skipped, on Linux the two file-lock tests:

```sh
docker run --rm -v "$PWD:/work" -w /work mcr.microsoft.com/dotnet/sdk:10.0 dotnet test
```

Run it on a clean copy of the repository, so that Windows and Linux build output are not mixed.

- The image is the chiseled ASP.NET runtime and runs as its non-root user. It has no shell, so there is no
  `HEALTHCHECK`: point the orchestrator's HTTP probes at `/health/live` and `/health/ready` on port 8080.
- **The service speaks plain HTTP, and authenticates only the [two protected operations](#authentication).** TLS,
  and access control for everything else, belong to the API gateway. Port 8080 must not be reachable except through
  the gateway.

### Deploying Rule Studio

**Sign-in with Entra ID against a real tenant, a TLS proxy and managed PostgreSQL are untested.** Only the compose
stack above has been run. Tests cover Entra sign-in with local test data, and trusted proxies with a faked caller
address.

| Image | Build | Holds |
|---|---|---|
| Engine | `docker build -t rules-engine .` | The engine, as above; set `RulesEngine__RuleSetSource=Postgres` |
| Studio | `docker build -f Dockerfile.studio -t rule-studio .` | API and SPA; chiseled, non-root, plain HTTP on 8080 |
| Migrations | `docker build -f Dockerfile.migrate -t rule-studio-migrate .` | The EF Core migration bundle |

#### Database roles

One database holds schema `rules`. `deploy/db/roles.sql` creates these roles, without passwords:

| Role | Used by | Rights |
|---|---|---|
| `rules_migrator` | The migration bundle only | Owns schema `rules` |
| `rules_studio` | Studio | `select`, `insert`, `update`, `delete` on the tables of `rules` (not the migration history); only `select`, `insert` on `audit_event` |
| `rules_engine` | The engine | `select` on `rules.rule_set` and `rules.rule_set_version` only |

Each may connect to the database. The engine also needs `RulesEngine__RuleSetSource=Postgres`,
`ConnectionStrings__RulesEngine` and, in Production, [Entra ID](#authentication) so that Studio can call it.

#### Migrations

Studio never changes the database schema at startup. The migration bundle does: one executable that applies the
missing migrations. Use the migrations image above, or build the bundle with the .NET SDK:

```sh
deploy/db/build-migration-bundle.sh linux-x64    # writes artifacts/efbundle
```

`deploy/db/build-migration-bundle.ps1` is the PowerShell version; it has not been run since its last change. The
bundle also accepts `--connection`, but a password given as an argument shows in the process list.

#### Order of a release

For every release, before the new Studio starts:

1. Run `deploy/db/roles.sql` as the database administrator, connected to the Studio database. It creates the roles
   and the schema, and takes away what `PUBLIC` may do on that database and on schema `public`. It stops, changing
   nothing, if one of its three roles has extra role attributes or is a member of another role.
2. Once, give the roles passwords with `deploy/db/set-passwords.sh` or psql's `\password`: both send only a
   hash. A statement that holds the password can end up in the server's log.
3. Run the migrations image with the `rules_migrator` connection string in `ConnectionStrings__RuleStudio`: in the
   environment, from the secret store, never as an argument. On an empty database the bundle logs one
   `Failed executing DbCommand` for the history table that does not exist yet.
4. Run `roles.sql` again: new tables get no rights until it runs.

Studio's settings, as environment variables. Leave `ASPNETCORE_ENVIRONMENT` unset (Production): there is no
`DevAuth` then, publishing needs a second person, and Studio does not start without Entra ID.

| Variable | Meaning |
|---|---|
| `ConnectionStrings__RuleStudio` | The database, as `rules_studio`; with the server's TLS settings, and `GSS Encryption Mode=Disable` (the image has no Kerberos library) |
| `AzureAd__Instance`, `AzureAd__TenantId`, `AzureAd__ClientId` | Studio's app registration, for one tenant. It defines the app roles `RuleStudio.Viewer`, `RuleStudio.Editor` and `RuleStudio.Publisher`, and has the redirect path `/signin-oidc` |
| `AzureAd__ClientCredentials__0__...` | The registration's credential (Microsoft.Identity.Web), for sign-in and for the engine's token |
| `RuleStudio__Engine__BaseUrl`, `RuleStudio__Engine__Scope` | The engine over `https`, and `<engine client id>/.default`; Studio's identity needs the app role `RulesEngine.Studio` |
| `RuleStudio__DataProtection__KeysPath` | The folder of the Data Protection keys, `/keys` in the image: a volume that all instances share. Without it, a replaced container signs everyone out |
| `RuleStudio__TrustedProxies__0`, `__1`, ... | The proxies that end TLS: IP addresses, or networks such as `10.1.0.0/16` |
| `AllowedHosts` | Studio's public host name |
| `RuleStudio__RequireFourEyes` | Whether the last editor of a draft is barred from publishing it. Not set: `true` in Production only |
| `RuleStudio__RequireTestCasesToPublish` | Whether publishing needs at least one test case. Not set: `true` |
| `RuleStudio__Engine__TimeoutSeconds` | How long a call to the engine may take (1 to 600, default 10) |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Turns on export of traces and metrics, as for the [engine](#observability-and-privacy). The service name is `rule-studio` unless `OTEL_SERVICE_NAME` is set |

#### Entra app roles

These steps have not been tried against a tenant.

1. In Studio's app registration (one tenant), add the redirect URI `https://<public host>/signin-oidc` and a client
   credential.
2. Define three app roles for users and groups, with exactly these values (case matters):

   | App role | May |
   |---|---|
   | `RuleStudio.Viewer` | Read, check and test |
   | `RuleStudio.Editor` | Also change rule sets, drafts, test cases and conditions |
   | `RuleStudio.Publisher` | Also publish, retire and archive rule sets |

3. Assign users or groups to the roles. A higher role includes the lower ones. A signed-in user without a role gets
   `403`.
4. In the [engine's registration](#authentication), grant the app role `RulesEngine.Studio` to Studio's identity.

The [user guide](docs/rule-studio.md#roles) says what each role can do on screen.

- **Behind a TLS proxy**, name it in `RuleStudio__TrustedProxies`. Only from those addresses does Studio take
  `X-Forwarded-Proto` and `X-Forwarded-For`; without that it takes requests for plain HTTP, and changes fail. Only
  one hop is read, and the proxy must keep the `Host` header. `ASPNETCORE_FORWARDEDHEADERS_ENABLED` trusts every
  caller, so Studio does not start with it.
- **The key files are not encrypted** (ASP.NET Core logs a warning when it creates one). Whoever reads them can
  forge a sign-in: only Studio may read the volume, and it needs encryption at rest. Encrypting the keys with a key
  vault needs a package that this solution does not include.

## Performance

Target: p95 of an evaluation under 5 ms in-process for 50 rules.

```sh
dotnet run -c Release --project benchmarks/RulesEngine.Benchmarks -- latency   # p95 of single evaluations
dotnet run -c Release --project benchmarks/RulesEngine.Benchmarks              # BenchmarkDotNet
```

Measured on 2026-11-27: AMD Ryzen 7 5700X, Windows 11, .NET 10.0.15, workstation GC, 50 rules in `Full` mode,
one evaluation at a time. HTTP and request parsing are not included, and the container was not measured.

| Case | p95 (100,000 single evaluations) | Mean (BenchmarkDotNet) | Allocated |
|---|---|---|---|
| Loaded rule set | 0.017 ms | 9.1 µs | 16 KB |
| Inline expression | 0.09 to 0.17 ms | 86 µs | 173 KB |

The inline p95 varied between runs on the same machine. The rules measured are the four sample rules, which do trivial work. On Windows, BenchmarkDotNet switches the power
plan to High performance while it runs.

## Rule Studio web app

Browser tests of the whole stack, with a compose project of their own, are in
[tests/RuleStudio.Web.E2E](tests/RuleStudio.Web.E2E/README.md).

The SPA is in `src/RuleStudio.Web` (React, TypeScript, Vite). It needs Node.js 24. The Studio host serves its build
from `src/RuleStudio.Api/wwwroot`, which is not committed:

```sh
cd src/RuleStudio.Web
npm ci
npm run build
cd ../RuleStudio.Api
dotnet run --no-launch-profile -- --environment Development --urls http://localhost:5000 \
  --ConnectionStrings:RuleStudio="<connection string>"
```

Then open http://localhost:5000. The host does not start without a connection string; rule sets and conditions need
that database (see `deploy/db/roles.sql` for its roles), and the catalog and checks need an engine on port 8080.

While working on the SPA, keep the host running and start the dev server with `npm run dev` (http://localhost:5173).
It passes `/api`, `/auth`, `/openapi` and `/health` on to `http://localhost:5000`, or to `STUDIO_API_URL`.

| Script | Does |
|---|---|
| `npm run lint` | ESLint and the Prettier check (`npm run format` fixes the layout) |
| `npm run typecheck` | The TypeScript compiler, strict |
| `npm test` | Vitest with React Testing Library |
| `npm run build` | Type check and production build into the host's `wwwroot` |
| `npm run gen:api` | The API types, `src/api/schema.d.ts`, from `openapi.json` |

`openapi.json` is the committed snapshot of the host's OpenAPI document, and a .NET test fails when the two differ.
After a change to the API, rewrite both files and commit them (PowerShell):

```powershell
$env:UPDATE_OPENAPI = '1'
dotnet test tests/RuleStudio.Api.Tests --filter FullyQualifiedName~OpenApiContractTests
Remove-Item Env:UPDATE_OPENAPI
cd src/RuleStudio.Web; npm run gen:api
```

Calls go through `api` (`src/api/client.ts`): it adds the antiforgery token to changing calls and throws an
`ApiError` for every call that does not succeed. Every text of the UI is in `src/strings.ts`. The components in
`src/components/ui` are from [shadcn/ui](https://ui.shadcn.com). The host's content security policy allows no inline
script and nothing from another origin, so every asset is part of the build.

## Layout

| Project | Holds |
|---|---|
| `RulesEngine.Domain` | Expression tree, evaluator, rule contract and attributes. References nothing. |
| `RulesEngine.Application` | Use case, ports, expression validation |
| `RulesEngine.Rules` | The rules and their records. References only Domain. |
| `RulesEngine.Infrastructure` | JSON reading, binding and schemas, rule and context schema registries, rule-set loading and reload |
| `RulesEngine.Api` | Endpoints, errors, health, telemetry, composition |
| `RuleStudio.Domain` | Studio's model: rule sets, canvas graphs, conditions, test cases |
| `RuleStudio.Application` | Studio's use cases and ports, such as validation and publishing |
| `RuleStudio.Infrastructure` | PostgreSQL (EF Core, migrations) and the engine client |
| `RuleStudio.Api` | Studio's endpoints, sign-in and security; serves the web app |
| `RuleStudio.Web` | The web app (React) |

Both applications are hexagons (ports and adapters): see [architecture](docs/architecture.md) for the folders.
Architecture tests enforce the references, the ports and that rules use no network or database library.

## Known limitations

- **Kubernetes ConfigMap reload has not been tried on a cluster.** It passes on Linux in the tests and with the
  container reading a Docker volume laid out and updated the way a ConfigMap volume is.
- A rule-set file that cannot be read is retried only after another change or file notification.
- `null` inside a list or dictionary in the context is rejected, even if the input type allows it.
- A parameter type with `[JsonExtensionData]` still rejects extra fields.
- Some parameter error messages mix JSON and C# field names.
- The OpenAPI document omits the extra fields of error responses and the allowed `evaluationMode` values.
- When a definition is over the node limit, an unknown top-level field whose name starts with `expression` is left
  out of the errors.
