# M5 — Production Readiness Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The service can be deployed and operated: health probes, OpenTelemetry, JSON logs without personal data, a non-root container image, a measured performance result and a README.

**Architecture:** Everything operational stays in `Api`, the composition root. Metrics use the existing `RulesEngine` meter with BCL instruments; OpenTelemetry only collects and exports them. Benchmarks live in their own project.

**Tech Stack:** .NET 10, built-in health checks, OpenTelemetry 1.21.0, BenchmarkDotNet 0.15.8, Docker.

**Spec:** `docs/SPEC.md`. Sections 6, 8, 9, 11 and 12 govern this milestone.

## Global Constraints

- The Global Constraints of the M1–M4 plans still apply.
- Health: `GET /health/live` is liveness; `GET /health/ready` is ready when a valid rule-set snapshot is loaded.
- Metrics, exact names and tags: `rules.evaluations` (counter; `ruleset`, `version`, `decision`), `rules.evaluation.duration` (histogram, ms; `ruleset`), `rules.errors` (counter; rule id, existing tag `rule`), `rules.ruleset.reload.failures` (counter).
- OpenTelemetry traces and metrics with the OTLP exporter; structured JSON console logs; W3C trace context propagated; `evaluationId` on the span.
- Never log or export the context, the trace or rule reasons at Information level or above.
- Container: official .NET 10 ASP.NET runtime image, chiseled variant, non-root user. The rule-set folder can be mounted or baked in.
- Performance target: p95 evaluation under 5 ms in-process for a rule set of 50 rules, excluding network.
- Packages: the three OpenTelemetry packages of §10 at 1.21.0, plus what D1 approves. A package with a known vulnerability fails the build; stop and report it.
- Stage files by path. `src/RulesEngine.Api/Properties/` stays uncommitted.

## Decisions to confirm before execution

- **D1, benchmarks.** M5 requires BenchmarkDotNet, but §10 does not allow it and §9 has no project for it. **Proposed:** allow `BenchmarkDotNet` and add `benchmarks/RulesEngine.Benchmarks`. BenchmarkDotNet's percentiles describe averages over batches of calls, not single calls, so the project also times 100,000 single evaluations and reports their p95. That figure is the one compared with the target.
- **D2, OTLP and "no outbound calls" (spec tension).** §8 requires an OTLP exporter, which sends data out; §0 forbids outbound calls in v1; and the exporter sends to `localhost:4317` by default. **Proposed:** export only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set. Without it, nothing is sent.
- **D3, HTTPS.** §8 says "internal service behind the API gateway, HTTPS only". **Proposed:** the gateway or ingress terminates TLS; the container serves HTTP on port 8080, and the README says it must not be reachable except through the gateway. Alternative: the service serves HTTPS itself, which needs certificate settings.
- **D4, Docker.** Building needs `mcr.microsoft.com/dotnet` images downloaded, and Docker Desktop must be running (it was not when this plan was written). **Proposed:** start no application myself; if Docker is running during Task 4, download the images, build, run the container and run the tests on Linux, which includes the two ConfigMap tests. Otherwise the Dockerfile is delivered and reported as **not verified**.

## Design choices made by this plan

- For an inline expression, the `ruleset` and `version` tags are both `(inline)`. Only completed decisions count in `rules.evaluations` and the duration histogram.
- The duration histogram gets explicit buckets (0.05 to 500 ms), because the default buckets cannot show a 5 ms target.
- Health responses are plain `Healthy` or `Unhealthy`, outside `/api/v1`, without authentication. A failed reload leaves the service ready, since the previous snapshot is valid.
- Traces use ASP.NET Core instrumentation. Exceptions are not recorded on spans, because their messages can quote request data. Health probes are not traced.
- `Microsoft.AspNetCore` logs at `Warning` by default, to keep request lines and query strings out of the logs.
- The image has no `HEALTHCHECK`: a chiseled image has no shell or HTTP client. The README documents the probe URLs. No orchestrator manifests are added.
- The benchmark evaluates, through `EvaluateDecision` in `Full` mode, an inline expression and a loaded rule set of 50 rule nodes built from the four sample rules, with the trace built. It is run by hand, not by `dotnet test`.
- Two deferred M4 issues are fixed first: a rule input type rejecting a value gives `context-invalid`; a server `BadHttpRequestException` keeps its status.

## Review Focus

1. Telemetry carries personal data: span attributes, span events, metric tags or JSON log scopes hold a context value, reason or exception message. (Task 3)
2. No collector is configured, or the configured one is unreachable: the service starts, serves requests and stops promptly. (Task 3)
3. Probes during a broken reload: the service stays ready; before the first load it never reports ready. (Task 2)
4. The container's rule-set folder is mounted over the baked-in one, empty or invalid: startup fails with a log naming the problem. (Task 4)
5. A reader follows the README to add a rule: the steps work exactly as written, with no change outside `Rules`, its tests and a rule-set file. (Task 6)

---

### Task 1: Two deferred API fixes

**Files:**
- Modify: `JsonShape.cs`, `UnexpectedErrorHandler.cs`, `ApiProblems.cs`
- Test: `ContextBinderTests.cs`, `tests/RulesEngine.Api.Tests/UnexpectedErrorHandlerTests.cs`

- [ ] **Step 1: Write the failing tests:** an input type whose `init` throws `ArgumentOutOfRangeException` quoting the value gives a context error without it; a `BadHttpRequestException` with status 408 keeps 408, type `request-invalid`, one error entry without the exception message.
- [ ] **Step 2:** Run. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `dotnet build` and `dotnet test`. Expected: PASS.
- [ ] **Step 5:** Commit: `fix: report rejected input values and keep server error statuses`

### Task 2: Health checks

**Files:**
- Create: `src/RulesEngine.Api/RuleSetHealthCheck.cs`
- Modify: `Program.cs`
- Test: `HealthTests.cs`

**Interfaces:**
- Consumes: `IRuleSetProvider.RuleSets`; a loaded snapshot always holds at least one rule set.
- Produces: `GET /health/live` and `GET /health/ready`.

- [ ] **Step 1: Write the failing tests:** both return 200 `Healthy`; the check is `Unhealthy` for an empty provider while liveness stays healthy; both stay 200 after an invalid reload (Review Focus 3); neither appears in the OpenAPI paths.
- [ ] **Step 2:** Run. Expected: FAIL.
- [ ] **Step 3:** Implement. Liveness runs no checks.
- [ ] **Step 4:** Run. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(api): add liveness and readiness checks`

### Task 3: Metrics, traces and JSON logs

**Files:**
- Create: `src/RulesEngine.Api/EvaluationMetrics.cs` (replaces `RuleErrorMetrics.cs`), `Telemetry.cs`
- Modify: `EvaluationEndpoints.cs`, `Program.cs`, `appsettings.json`, `Directory.Packages.props`, `RulesEngine.Api.csproj`
- Test: `MetricsTests.cs`, `TracingTests.cs`, `LoggingTests.cs`, `PrivacyTests.cs`

**Interfaces:**
- Produces: `EvaluationMetrics { void Decided(string ruleSet, string version, bool decision, double durationMs); void RuleFailed(string ruleId); }`; `static IServiceCollection AddTelemetry(this IServiceCollection services, IConfiguration configuration)`.

- [ ] **Step 1: Write the failing tests**
  - Metrics (`MeterListener`): one decision records the counter and histogram with the exact tags; inline uses `(inline)`; errors, 4xx and cancellations record neither.
  - Tracing (a test span processor): a request with a `traceparent` header gives a server span with that trace id and the `rules.evaluation.id` tag equal to the response's `evaluationId`; health requests give no span.
  - The OpenTelemetry pipeline collects the `RulesEngine` meter, with the histogram buckets set.
  - D2: without the endpoint setting no exporter is registered; with it, a local listener on `127.0.0.1` receives a connection.
  - Review Focus 2: an unreachable endpoint does not stop startup, requests or a prompt shutdown.
  - Logging: the console formatter is JSON with scopes; the default level of `Microsoft.AspNetCore` is `Warning`.
  - Review Focus 1: extend the privacy test to every span attribute and event, every metric tag and every log scope value.
- [ ] **Step 2:** Run. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `dotnet build` and `dotnet test`. Expected: PASS. Start the Api, send the §6.1 request and a bad one, and confirm that every console line is JSON and holds no context value.
- [ ] **Step 5:** Commit: `feat(api): add OpenTelemetry and structured logging`

### Task 4: Container image

**Files:**
- Create: `Dockerfile`, `.dockerignore`

- [ ] **Step 1:** Write a multi-stage build: `sdk:10.0` to publish, `aspnet:10.0-noble-chiseled` to run, as the image's non-root user, on port 8080. `.dockerignore` excludes `bin`, `obj`, `.git`, `.claude` and the launch profile.
- [ ] **Step 2 (needs D4 and a running Docker):** Build. Run the container and confirm: both probes return 200; the §6.1 request returns the expected decision; the configured user is not root; console output is JSON.
- [ ] **Step 3:** Review Focus 4: mount an empty folder, then an invalid one, over `rulesets/`. Expected: a non-zero exit and a log naming the problem. Mount a valid folder, edit it and confirm the reload.
- [ ] **Step 4:** Run the whole test suite in an `sdk:10.0` container on a copy of the repository. Expected: all pass, including both ConfigMap tests. A failure here is a defect: use superpowers:systematic-debugging.
- [ ] **Step 5:** Remove the containers and images this task created, except downloaded base images.
- [ ] **Step 6:** Commit: `feat: add a non-root chiseled container image`

### Task 5: Performance benchmark

**Files:**
- Create: `benchmarks/RulesEngine.Benchmarks/` (project, `Program.cs`, `EvaluationBenchmarks.cs`, `LatencySample.cs`, `FiftyRules.cs`)
- Modify: `RulesEngine.slnx`, `Directory.Packages.props`
- Test: none in the test projects; the benchmark checks its own input at startup

**Interfaces:**
- Consumes: `EvaluateDecision`.
- Produces: `dotnet run -c Release --project benchmarks/RulesEngine.Benchmarks -- latency` prints p50, p95, p99 and PASS or FAIL against 5 ms; without `latency` it runs BenchmarkDotNet.

- [ ] **Step 1:** Add the project. At setup it asserts that the expression has exactly 50 rule nodes, is within the limits, invokes all 50 rules and returns a decision; it exits non-zero otherwise.
- [ ] **Step 2:** Prove that the check fails with 49 rules, then restore it.
- [ ] **Step 3:** Run both modes in `Release`. Record the machine, runtime and results for the README. A p95 of 5 ms or more is reported to the user; do not tune without approval.
- [ ] **Step 4:** Run `dotnet build` and `dotnet test`. Expected: PASS.
- [ ] **Step 5:** Commit: `test: add the performance benchmark`

### Task 6: README and final verification

**Files:**
- Create: `README.md`

- [ ] **Step 1:** Write: how to run, test and containerise; how to add a rule (§3.5) with a complete example; rule-set files, versions and reload, including `DOTNET_USE_POLLING_FILE_WATCHER`, the 2 s backup check and replacing several files at once; settings; the API and error codes, including the approved departures (100-error limit, node limit, no exception messages in logs); telemetry; probes; deployment behind the gateway; the benchmark result; known limitations.
- [ ] **Step 2:** Review Focus 5: follow "how to add a rule" literally with a temporary rule, run the tests, call it through the API, confirm with `git status` that only `Rules`, its tests and a rule-set file changed, then remove it.
- [ ] **Step 3:** Run every command the README shows.
- [ ] **Step 4:** Run `dotnet build`, then `dotnet test --collect:"XPlat Code Coverage"`. Expected: 0 warnings, all pass, coverage at least 90% on Domain and Rules. Check `dotnet list package --vulnerable --include-transitive`.
- [ ] **Step 5:** Commit: `docs: add the README`

After Task 6, report every §11.2 criterion and every §8 requirement with how it was verified, then stop for review (§0).
