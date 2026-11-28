# SPEC — Business Rules Engine Microservice (.NET 10)

> Draft v1 · 2026-11-27 · Audience: Claude Code (implementer) and the dev team.

> **Changed by SPEC 2.** [SPEC 2, section 3](SPEC-2.md#3-changes-to-spec-1-engine) changes this specification in points
> D1 to D12 (conditions, node ids, context schemas, rule sets from PostgreSQL, authentication and more). Where the two
> differ, SPEC 2 applies. For example, "no database" and "no UI" below no longer hold.

---

## 0. Instructions for the implementer

- Implement **one milestone at a time** (section 12). After each milestone: build, run all tests, summarise what changed, then stop and wait for review.
- Follow this spec literally. If something is ambiguous or contradictory, **ask** — do not invent behaviour. Open questions (section 13) use the default stated there until answered.
- Do not add NuGet packages beyond those listed in section 10 without asking.
- No database, no `HttpClient`, no outbound calls anywhere in the solution (v1).
- Every behaviour described here has a test. A milestone is done only when `dotnet build` (warnings as errors) and `dotnet test` are both green.

---

## 1. Objective and scope

Build a stateless .NET 10 microservice that evaluates a **context** against an **ordered set of business rules** combined with **AND / OR / XOR / NOT**, and returns a **decision** with its trace. Adding a rule = writing **one class + one configuration entry**, with no change to the engine.

### In scope (v1)

- Evaluate a JSON context against a rule set referenced by id, or against an inline expression sent by the caller.
- Nested logical groups: AND, OR, XOR, NOT.
- An explicit running order on every node.
- Rule sets defined in configuration files, validated at startup, reloadable without restart.
- A decision trace: what each node returned, which nodes were skipped.

### Out of scope (v1)

- Any database or external API access, from the engine or from a rule.
- A UI or business-user authoring of rules.
- Rules written as scripts or expressions in config: **rules are code; config only combines and parameterises them.**
- Actions or side effects triggered by a decision.
- Batch evaluation and decision caching.

### Principles

- **Pure rules**: the same context + the same rule set version always gives the same decision.
- **Fail fast**: invalid configuration stops the service from starting; invalid input returns 400 before any rule runs.
- **Isolated core**: the domain has no dependency on ASP.NET, configuration, JSON or I/O, so a database-backed rule-set store can be added later as a new adapter only.

---

## 2. Glossary

| Term | Meaning |
|---|---|
| Context | The JSON object the caller sends: the facts the rules evaluate (applicant, loan, amounts…). |
| Rule | A C# class that checks one condition against the context and returns *satisfied* / *not satisfied*. Identified by a stable id, e.g. `applicant.minimum-age`. |
| Rule parameters | Values from configuration that tune a rule (e.g. `minimumAge: 18`), so one class serves many rule sets. |
| Expression | A tree of nodes: **rule nodes** (leaves) and **group nodes** (`and`, `or`, `xor`, `not`). |
| Rule set | A named, versioned expression stored in configuration, e.g. `loan-eligibility` v3. |
| Order | Integer on each node giving its running order among its siblings. |
| Decision | The evaluation result: `true` / `false`. |
| Trace | Per-node outcome: `Satisfied`, `NotSatisfied` or `Skipped` (short-circuited), with an optional reason. |

---

## 3. Rule model

A rule is **one sealed class** implementing `IRule<TInput, TParameters>` and marked with `[Rule]`. Nothing else is needed to make it available.

### 3.1 Contract (in `RulesEngine.Domain`)

```csharp
public interface IRule<in TInput, in TParameters>
    where TInput : class
    where TParameters : class
{
    ValueTask<RuleOutcome> EvaluateAsync(TInput input, TParameters parameters, CancellationToken ct);
}

public readonly record struct RuleOutcome(bool IsSatisfied, string? Reason = null)
{
    public static RuleOutcome Satisfied(string? reason = null) => new(true, reason);
    public static RuleOutcome NotSatisfied(string? reason = null) => new(false, reason);
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class RuleAttribute(string id, string description) : Attribute
{
    public string Id { get; } = id;
    public string Description { get; } = description;
}

/// Used by rules that take no parameters.
public sealed record NoParameters;
```

`ValueTask` keeps the signature stable if a rule later needs I/O; v1 rules complete synchronously.

### 3.2 Example

```csharp
// Input records describe the context shape. Rules of the same domain share them.
public sealed record LoanApplication
{
    public required Applicant Applicant { get; init; }
    public required decimal Amount { get; init; }
    public bool HasGuarantor { get; init; }
}

public sealed record Applicant
{
    public required int Age { get; init; }
    public required string CountryCode { get; init; }
    public bool IsBlacklisted { get; init; }
}

public sealed record MinimumAgeParameters
{
    [Range(0, 150)]
    public required int MinimumAge { get; init; }
}

[Rule("applicant.minimum-age", "Applicant is at least the configured age")]
public sealed class MinimumAgeRule : IRule<LoanApplication, MinimumAgeParameters>
{
    public ValueTask<RuleOutcome> EvaluateAsync(
        LoanApplication input, MinimumAgeParameters parameters, CancellationToken ct) =>
        ValueTask.FromResult(input.Applicant.Age >= parameters.MinimumAge
            ? RuleOutcome.Satisfied()
            : RuleOutcome.NotSatisfied($"Age {input.Applicant.Age} is below {parameters.MinimumAge}"));
}
```

### 3.3 Binding

- **Input**: the request `context` is deserialized into each rule's `TInput` with System.Text.Json (camelCase, case-insensitive, unknown fields ignored). Missing `required` members or wrong types → **400 before any rule runs**, listing every field and the rule ids that need it.
- Each distinct `TInput` type is bound **once per evaluation** and shared by every rule that uses it.
- **Parameters**: deserialized into `TParameters` and validated with DataAnnotations **when the rule set is loaded** (startup or reload). For inline expressions, at request time.
- A rule node without `parameters` binds to `NoParameters`. A rule that expects parameters but receives none → validation error.

### 3.4 Registration

- At startup the engine scans the `RulesEngine.Rules` assembly for `[Rule]` classes, registers them in DI as **singletons**, and builds a registry `id → (rule type, TInput, TParameters, invoker)`.
- The invoker is a non-generic delegate compiled once at startup. **No reflection on the evaluation path.**
- Startup fails on: duplicate rule ids, a `[Rule]` class that does not implement `IRule<,>`, an `IRule<,>` class without `[Rule]`.
- Rules must be **stateless and thread-safe**. Constructor injection is allowed (e.g. `TimeProvider`). Never use `DateTime.Now`, `Random` or static mutable state.

### 3.5 Adding a new rule — definition of done

1. Add one class (plus its input/parameter records if new) in `RulesEngine.Rules`.
2. Add its unit tests in `RulesEngine.Rules.Tests` (satisfied, not satisfied, boundary values).
3. Reference its id in a rule-set file.

**No change** to Domain, Application, Infrastructure or Api.

### 3.6 Sample rules to ship in v1

| Id | Input | Parameters | Satisfied when |
|---|---|---|---|
| `applicant.minimum-age` | `LoanApplication` | `MinimumAge` (int, 0–150) | `Applicant.Age >= MinimumAge` |
| `applicant.country-in` | `LoanApplication` | `Countries` (string list, ≥ 1, ISO 3166-1 alpha-2) | `Applicant.CountryCode` is in `Countries` (case-insensitive) |
| `loan.has-guarantor` | `LoanApplication` | none | `HasGuarantor == true` |
| `applicant.is-blacklisted` | `LoanApplication` | none | `Applicant.IsBlacklisted == true` |

---

## 4. Composition and evaluation

An expression is a **tree**. Rule nodes are leaves; group nodes combine their children; **siblings run in ascending `order`**.

> The original draft described "a list of rules with or / xor / and between each of them". A flat list such as `A AND B OR C` has ambiguous precedence, so this spec replaces it with explicit groups.

### 4.1 Operators

| Operator | Children | True when | Short-circuit |
|---|---|---|---|
| `and` | ≥ 2 | all children are true | stops at the first false |
| `or` | ≥ 2 | at least one child is true | stops at the first true |
| `xor` | ≥ 2 | **exactly one** child is true | stops at the second true (result false) |
| `not` | exactly 1 | its child is false | — |

**XOR = "exactly one"**, not odd parity. Both agree for 2 children; for 3+ they differ (true, true, true is true under parity, false here). See open question Q1.

### 4.2 Example tree — rule set `loan-eligibility` v3

```text
AND (root)
├── 10  rule applicant.minimum-age        { minimumAge: 18 }
├── 20  OR
│   ├── 10  rule applicant.country-in     { countries: [BE, LU, NL] }
│   └── 20  rule loan.has-guarantor
└── 30  NOT
    └── 10  rule applicant.is-blacklisted
```

Reads as: *age ≥ 18* **and** (*country in BE/LU/NL* **or** *has a guarantor*) **and not** *blacklisted*.

### 4.3 Ordering

- `order` is a required integer on every node except the root, **unique among siblings**. Duplicates → validation error.
- Gaps are allowed and recommended (10, 20, 30) so a node can be inserted without renumbering.
- Evaluation is depth-first, children in ascending `order`.

### 4.4 Evaluation modes

Set per rule set, overridable per request.

- `ShortCircuit` (default): stop as soon as a group's result is known. Skipped nodes are **never invoked** and appear as `Skipped` in the trace.
- `Full`: evaluate every node (audit, debugging). Always gives the same decision as `ShortCircuit`, because rules are pure.

### 4.5 Validation

Applied when a rule set is loaded and when an inline expression is received. **All errors are collected and reported together**, not just the first.

- Unknown rule id.
- Invalid or missing parameters.
- Wrong number of children for the operator.
- Missing or duplicate sibling `order`.
- Depth > `MaxDepth` (default 10) or node count > `MaxNodes` (default 200).

### 4.6 Domain model (sketch)

The domain model is independent of JSON. Infrastructure maps the JSON DTOs to it.

```csharp
public abstract record Node(int Order);
public sealed record RuleNode(int Order, string RuleId, object Parameters) : Node(Order);
public sealed record GroupNode(int Order, LogicalOperator Operator, IReadOnlyList<Node> Children) : Node(Order);
public enum LogicalOperator { And, Or, Xor, Not }

public sealed record RuleSet(string Id, int Version, string? Description, EvaluationMode Mode, Node Root);
public enum EvaluationMode { ShortCircuit, Full }
```

Children are stored **already sorted** by `Order` after validation.

---

## 5. Rule-set configuration

Rule sets are JSON files in the folder `RulesEngine:RuleSetsPath` (default `rulesets/`), one rule set version per file.

### 5.1 Format

```json
{
  "id": "loan-eligibility",
  "version": 3,
  "description": "Can the applicant get a consumer loan?",
  "evaluationMode": "ShortCircuit",
  "expression": {
    "kind": "and",
    "children": [
      {
        "kind": "rule", "order": 10, "rule": "applicant.minimum-age",
        "parameters": { "minimumAge": 18 }
      },
      {
        "kind": "or", "order": 20,
        "children": [
          {
            "kind": "rule", "order": 10, "rule": "applicant.country-in",
            "parameters": { "countries": ["BE", "LU", "NL"] }
          },
          { "kind": "rule", "order": 20, "rule": "loan.has-guarantor" }
        ]
      },
      {
        "kind": "not", "order": 30,
        "children": [
          { "kind": "rule", "order": 10, "rule": "applicant.is-blacklisted" }
        ]
      }
    ]
  }
}
```

- `kind` is the System.Text.Json polymorphic discriminator (`[JsonPolymorphic]` / `[JsonDerivedType]`): `rule`, `and`, `or`, `xor`, `not`.
- `not` uses a `children` array with exactly one element, to keep one shape for all groups.
- File names are free (convention: `loan-eligibility.v3.json`). The `id` and `version` **inside** the file are authoritative. A duplicate `(id, version)` across files → validation error.

### 5.2 Versioning

- Several versions of the same rule set can be loaded at once.
- A request without `ruleSetVersion` uses the **highest** loaded version.
- The response always echoes the version actually used.

### 5.3 Loading and hot reload

- At startup, all files are loaded and validated. **Any invalid file → the service does not start** (clear log message naming the file and every error).
- The folder is watched (`PhysicalFileProvider` / `IChangeToken`, debounced 500 ms). On change, the **whole folder** is reloaded and validated as one snapshot:
  - valid → the new snapshot replaces the old one atomically; in-flight evaluations finish on the snapshot they started with;
  - invalid → the previous snapshot stays active, an error is logged, metric `rules.ruleset.reload.failures` is incremented.
- The rule-set store sits behind the port `IRuleSetProvider`, so a database store later is a new adapter only.

### 5.4 Service settings (`appsettings.json`)

```json
{
  "RulesEngine": {
    "RuleSetsPath": "rulesets",
    "AllowInlineExpressions": true,
    "MaxDepth": 10,
    "MaxNodes": 200,
    "MaxRequestBodyBytes": 262144
  }
}
```

Bound with the options pattern and `ValidateOnStart()`.

---

## 6. API

REST, JSON, Minimal APIs, versioned under `/api/v1`. OpenAPI document at `/openapi/v1.json` (built-in `Microsoft.AspNetCore.OpenApi`).

| Method | Path | Purpose |
|---|---|---|
| POST | `/api/v1/evaluations` | Evaluate a context against a rule set or an inline expression |
| GET | `/api/v1/rules` | List registered rules: id, description, input and parameter JSON schemas (`JsonSchemaExporter`) |
| GET | `/api/v1/rulesets` | List loaded rule sets and their versions |
| GET | `/api/v1/rulesets/{id}?version=` | Get one rule-set definition (highest version if omitted) |
| POST | `/api/v1/rulesets/validate` | Validate a rule-set definition without evaluating; returns all errors |
| GET | `/health/live` | Liveness |
| GET | `/health/ready` | Readiness: a valid rule-set snapshot is loaded |

### 6.1 Evaluate — request

```json
{
  "ruleSetId": "loan-eligibility",
  "ruleSetVersion": 3,
  "context": {
    "applicant": { "age": 34, "countryCode": "FR", "isBlacklisted": false },
    "amount": 25000,
    "hasGuarantor": true
  },
  "options": { "evaluationMode": "ShortCircuit", "includeTrace": true }
}
```

- Exactly one of `ruleSetId` or `expression` is required. `expression` uses the same format as `expression` in section 5.1 and is accepted only when `AllowInlineExpressions` is `true`.
- `ruleSetVersion` is optional (highest version if omitted).
- `options` is optional. Defaults: the rule set's `evaluationMode`, `includeTrace: false`.

### 6.2 Evaluate — response 200

```json
{
  "decision": true,
  "ruleSetId": "loan-eligibility",
  "ruleSetVersion": 3,
  "evaluationId": "0193f0c2-7d4e-7a1b-9c21-5f6a8b90d3e4",
  "durationMs": 0.42,
  "trace": [
    { "path": "/",      "node": "and",                      "result": "Satisfied" },
    { "path": "/10",    "node": "applicant.minimum-age",    "result": "Satisfied" },
    { "path": "/20",    "node": "or",                       "result": "Satisfied" },
    { "path": "/20/10", "node": "applicant.country-in",     "result": "NotSatisfied", "reason": "FR is not in [BE, LU, NL]" },
    { "path": "/20/20", "node": "loan.has-guarantor",       "result": "Satisfied" },
    { "path": "/30",    "node": "not",                      "result": "Satisfied" },
    { "path": "/30/10", "node": "applicant.is-blacklisted", "result": "NotSatisfied" }
  ]
}
```

- `path` = the chain of sibling `order` values from the root; `/` is the root.
- `trace` is listed in evaluation order (depth-first) and is present only when `includeTrace` is `true`.
- `evaluationId` is a UUID v7 (`Guid.CreateVersion7()`), also written to logs and to the OpenTelemetry span.

---

## 7. Error handling

All errors use **Problem Details (RFC 9457)** via `AddProblemDetails()`. The `type` field carries a stable error code that clients can switch on.

| Case | Status | `type` | Body details |
|---|---|---|---|
| Malformed JSON; neither or both of `ruleSetId` / `expression` | 400 | `request-invalid` | `errors` |
| Inline expression sent while `AllowInlineExpressions` is `false` | 400 | `inline-disabled` | — |
| Context missing a required field, or wrong type | 400 | `context-invalid` | `errors`: each field path + the rule ids that need it |
| Unknown `ruleSetId` or version | 404 | `ruleset-not-found` | — |
| Invalid inline expression (unknown rule, bad parameters, child count, order, limits) | 422 | `expression-invalid` | `errors`: every validation error |
| Request body > `MaxRequestBodyBytes` | 413 | `payload-too-large` | — |
| A rule throws | 500 | `rule-failed` | `ruleId`, `path`, `evaluationId` |

Rules:

- **Never return a partial decision.** If anything fails, there is no `decision` in the response.
- Inputs are validated up front, so a rule that throws is a **bug**: 500, logged at Error level with the exception, counted in `rules.errors`.
- Exception details and context values are never returned to the client.

---

## 8. Non-functional requirements

| Area | Requirement |
|---|---|
| Performance | p95 evaluation time < 5 ms in-process for a rule set of 50 rules (excluding network). Benchmark in M5. *Target to confirm (Q6).* |
| Scalability | Stateless; any instance can serve any request; scale horizontally only. |
| Isolation | No database, no outbound HTTP, no file writes from rules. Enforced by architecture tests (section 11.1). |
| Determinism | Same context + same rule-set version → same decision. "Today" comes from the context (e.g. `evaluationDate`) or an injected `TimeProvider`, never `DateTime.Now`. |
| Limits | Body ≤ 256 KB, expression depth ≤ 10, ≤ 200 nodes — all configurable. |
| Security | Internal service behind the API gateway, HTTPS only. Authentication scheme to confirm (Q7); keep the endpoint group ready for `RequireAuthorization()`. |
| Privacy (GDPR) | The context may contain personal data. **Never log the context, the trace or rule reasons** at Information level or above. Logs carry `evaluationId`, rule set id, version, decision, duration. |
| Observability | OpenTelemetry traces and metrics, OTLP exporter. Metrics: `rules.evaluations` (counter; tags: ruleset, version, decision), `rules.evaluation.duration` (histogram, ms; tag: ruleset), `rules.errors` (counter; tag: rule id), `rules.ruleset.reload.failures` (counter). Structured JSON console logs. W3C trace context propagated. |
| Deployment | Container image on the official .NET 10 ASP.NET runtime image (chiseled variant), non-root user. Health endpoints wired for the orchestrator. Rule-set folder mounted or baked into the image. |

---

## 9. Architecture and solution structure

Ports-and-adapters: the domain core references nothing; everything else points inward.

```mermaid
graph TD
  Api[RulesEngine.Api<br/>composition root] --> Application[RulesEngine.Application]
  Api --> Infrastructure[RulesEngine.Infrastructure]
  Api --> Rules[RulesEngine.Rules]
  Infrastructure --> Application
  Infrastructure --> Domain
  Application --> Domain[RulesEngine.Domain]
  Rules --> Domain
```

| Project | Contains | May reference |
|---|---|---|
| `RulesEngine.Domain` | Expression model, operators, evaluator (ordering, short-circuit, trace), `IRule<,>`, `RuleOutcome`, `[Rule]`, `NoParameters` | nothing (BCL only) |
| `RulesEngine.Application` | `EvaluateDecision` use case; ports `IRuleSetProvider`, `IRuleRegistry`, `IContextBinder`; validation of expressions | Domain |
| `RulesEngine.Rules` | One class per rule + its input/parameter records | Domain |
| `RulesEngine.Infrastructure` | JSON rule-set DTOs, loader + file watcher, rule registry (assembly scan, compiled invokers), context/parameter binding (System.Text.Json) | Application, Domain |
| `RulesEngine.Api` | Endpoints, Problem Details mapping, OpenAPI, health checks, OpenTelemetry, DI composition | Application, Infrastructure, Rules |

```text
RulesEngine.slnx
Directory.Build.props          # net10.0, Nullable, ImplicitUsings, TreatWarningsAsErrors, AnalysisLevel latest-recommended
Directory.Packages.props       # central package management
.editorconfig
src/
  RulesEngine.Domain/
  RulesEngine.Application/
  RulesEngine.Rules/
  RulesEngine.Infrastructure/
  RulesEngine.Api/
    rulesets/loan-eligibility.v3.json
tests/
  RulesEngine.Domain.Tests/
  RulesEngine.Rules.Tests/
  RulesEngine.Api.Tests/           # WebApplicationFactory + golden scenarios
  RulesEngine.ArchitectureTests/
  scenarios/                       # golden files: rule set + context + expected decision
Dockerfile
README.md                          # how to run, how to add a rule
```

---

## 10. Tech stack and conventions

**Allowed packages** (anything else: ask first)

- .NET 10 SDK (LTS), C# 14, ASP.NET Core Minimal APIs.
- `Microsoft.AspNetCore.OpenApi` (built-in OpenAPI).
- `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Instrumentation.AspNetCore`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`.
- Tests: `xunit.v3`, `Microsoft.AspNetCore.Mvc.Testing`, `NetArchTest.Rules`, `coverlet.collector`.

**Not allowed**

- Newtonsoft.Json (System.Text.Json only).
- MediatR, AutoMapper or other mediator/mapping libraries — plain classes and explicit mapping.
- Third-party rules engines (NRules, Microsoft RulesEngine): the point of this service is a small engine we own, where a rule is a class.
- Libraries under commercial licences (e.g. FluentAssertions 8+): use xUnit asserts.

**Conventions**

- `sealed` by default; records for data; file-scoped namespaces; one public type per file.
- `async` all the way, `CancellationToken` on every async method.
- No `static` mutable state; no service locator.
- XML doc comments on every public type of Domain and Application.

---

## 11. Testing and acceptance criteria

### 11.1 Tests to write

- **Rules** (unit, per rule): satisfied, not satisfied, boundary values, reason text.
- **Engine** (unit): truth table of every operator; `xor` with 3 children; sibling ordering; short-circuit — skipped nodes are never invoked (spy rule); `Full` gives the same decision as `ShortCircuit`; every validation error of section 4.5, reported together.
- **Golden scenarios**: each file in `tests/scenarios/*.json` holds a rule set (or reference), a context and the expected decision. Analysts can add cases without writing C#.
- **API** (`WebApplicationFactory`): every row of the error table in section 7; the 200 example of section 6.2.
- **Configuration**: invalid file blocks startup; hot reload applies a valid change; an invalid change keeps the previous snapshot.
- **Architecture** (`NetArchTest`): Domain references no other project and no `Microsoft.AspNetCore.*` / `System.Text.Json`; Rules references only Domain; no type in Rules depends on `System.Net.Http`, `System.Data`, `Microsoft.EntityFrameworkCore` or `Dapper`; every `IRule<,>` implementation is `sealed` and has `[Rule]`.
- **Coverage**: ≥ 90 % line coverage on Domain and Rules.

### 11.2 Acceptance criteria

- [ ] With rule set `loan-eligibility` v3 and the context of section 6.1, `POST /api/v1/evaluations` returns 200, `decision: true` and exactly the trace of section 6.2.
- [ ] Adding a new rule touches only one new class, its tests and a rule-set file; the diff shows no change in Domain, Application, Infrastructure or Api.
- [ ] A context without `applicant.age` returns 400 `context-invalid`, naming `applicant.age` and `applicant.minimum-age`; no rule is invoked.
- [ ] A rule set with an unknown rule id or a duplicate sibling `order` prevents startup with a log message naming the file and the error.
- [ ] Editing a rule-set file applies the change within 5 seconds without restart; an invalid edit keeps the previous version active and increments `rules.ruleset.reload.failures`.
- [ ] `xor` over (true, true, false) returns false; over (false, true, false) returns true.
- [ ] In `ShortCircuit` mode, an `and` whose first child is false never invokes its second child.
- [ ] At default log level, logs contain no context values, trace or rule reasons.
- [ ] `GET /api/v1/rules` lists the 4 sample rules with their input and parameter JSON schemas.

---

## 12. Milestones

Each milestone ends green: build with warnings as errors, all tests passing. Stop after each one for review.

1. **M1 — Domain core**: solution skeleton (section 9), `Directory.Build.props`, expression model, operators, evaluator, ordering, short-circuit, trace; engine unit tests and architecture tests.
2. **M2 — Rules and registry**: `IRule<,>` contract, `[Rule]` scan, compiled invokers, context and parameter binding, the 4 sample rules with tests.
3. **M3 — Configuration**: rule-set JSON loader, validation (all errors at once), versioning, hot reload with last-known-good snapshot, options with `ValidateOnStart`.
4. **M4 — API**: endpoints, Problem Details mapping, OpenAPI, request limits, API tests, golden scenarios.
5. **M5 — Production readiness**: OpenTelemetry, health checks, JSON logging without personal data, Dockerfile, a BenchmarkDotNet run against the p95 target, README ("how to add a rule").

---

## 13. Open questions

Until answered, implement the default.

| # | Question | Default in this spec |
|---|---|---|
| Q1 | `xor` with 3+ children: exactly one true, or an odd number true? | Exactly one |
| Q2 | May callers send inline expressions in production, or only reference rule sets? | Allowed; can be disabled with `AllowInlineExpressions` |
| Q3 | Is a true/false decision enough, or do callers need reason codes or output values (e.g. a maximum amount)? | Boolean + optional trace |
| Q4 | When a rule fails at runtime: fail the request, or treat it as false for some rule sets? | Fail (500) |
| Q5 | Who edits rule sets: developers through pull requests, or business users? | Developers, files in Git, reviewed by PR |
| Q6 | Expected volume and latency target? | p95 < 5 ms in-process for 50 rules |
| Q7 | How do callers authenticate (JWT bearer, mTLS, gateway only)? | Gateway only in v1; endpoints ready for `RequireAuthorization()` |
| Q8 | Will future rules need data the caller does not send (DB, APIs)? If so, does the caller or the engine fetch it? | Caller sends all data in v1 |
