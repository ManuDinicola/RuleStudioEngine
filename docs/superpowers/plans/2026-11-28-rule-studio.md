# Rule Studio (SPEC 2) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build Rule Studio, the web editor for the rules engine, as specified in `docs/SPEC-2.md` (milestones M6–M12).

**Architecture:** The engine (`RulesEngine.*`) gains conditions, context schemas, node ids, a PostgreSQL source and auth. A new `RuleStudio.*` ports-and-adapters back-end owns the database, serves a React SPA and calls the engine for every evaluation and rule-level validation.

**Tech Stack:** .NET 10, Minimal APIs, EF Core 10 + Npgsql, PostgreSQL 18, Testcontainers, Microsoft.Identity.Web, React 19, TypeScript strict, Vite, @xyflow/react 12, zustand 5, TanStack Query 5, react-router 7, Tailwind + shadcn/ui, rjsf 6, Monaco, openapi-typescript + openapi-fetch, Vitest, Playwright, axe.

**Spec:** `docs/SPEC-2.md` (wins over `docs/SPEC.md`). The spec is the binding authority. Read the sections named in your task.

**Approval:** auto-approved by the user's instruction ("plan before starting and auto approved the plan", "never ask me question").

## Global Constraints

- Branch per task `spec2/tNN-short-name` from `main`; the controller merges to `main` (`--no-ff`) after review. Never push. Never touch or commit `src/RulesEngine.Api/Properties/` (user's untracked file). Stage explicit paths only.
- Commit messages: conventional (`feat:`, `fix:`, `test:`, `docs:`, `chore:`), ending with `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`.
- Never ask the user questions. If the spec is ambiguous, take the simplest reading that satisfies it and report the ruling under "Concerns".
- Done means: `dotnet build` (warnings as errors) and `dotnet test` green for the whole solution; from Task 18 also `npm run lint`, `npm run typecheck`, `npm test` and `npm run build` green in `src/RuleStudio.Web`.
- TDD: every behaviour has a test. Real PostgreSQL 18 (`postgres:18` via Testcontainers); never an in-memory provider. Docker is available.
- SPEC 1 conventions: `sealed` by default, records for data, file-scoped namespaces, one public type per file, async with `CancellationToken`, no static mutable state, XML docs on public types of Domain and Application, central package management in `Directory.Packages.props`, xUnit asserts only.
- Allowed new packages: those in SPEC 2 section 12, plus what they strictly require: `Microsoft.EntityFrameworkCore.Design` and the `dotnet-ef` local tool; OpenTelemetry packages already in the repo (and Npgsql's own ActivitySource, no extra package); npm: `@vitejs/plugin-react`, `@tailwindcss/vite`, `jsdom`, `@testing-library/jest-dom`, `@testing-library/user-event`, `@types/*`, `globals`, `eslint-plugin-react-hooks`, `monaco-editor`, and shadcn/ui's dependencies (`radix-ui`, `class-variance-authority`, `clsx`, `tailwind-merge`). Nothing from the "Not allowed" lists (Newtonsoft, MediatR, AutoMapper, FluentAssertions, Redux, MobX, MUI, other diagram/layout libraries, Moment, Bootstrap).
- npm versions are exact (`save-exact=true` in `.npmrc`), `package-lock.json` committed.
- Never log or audit context data (test contexts, evaluation contexts, rule reasons).
- All UI strings live in `src/RuleStudio.Web/src/strings.ts` (English; structured so fr/nl can be added). No hand-written API DTO types in the SPA.
- Slug regex for rule-set and condition ids: `^[a-z0-9]+([.-][a-z0-9]+)*$`.

## Rulings (decided up front)

| # | Ruling | Why / cost if wrong |
|---|---|---|
| R1 | Spec's "stop for review" after each milestone is skipped; the user asked for unattended work. A milestone summary goes in the ledger. | User instruction. |
| R2 | Inline evaluation requests (`expression`) require a `contextSchema` field; it is rejected with `ruleSetId`. Rule-set definitions (files, validate body) require `contextSchema`. | D3 and D1 need a schema to check inline conditions. Small API change if wrong. |
| R3 | Engine auth: Entra JWT bearer when the `AzureAd` section has a `ClientId`. A `DevAuth` scheme (header `Authorization: DevAuth <role>[,<role>]`) is registered only when the environment is Development and `RulesEngine:Authentication:DevAuth` is true (set in `appsettings.Development.json`). With neither, protected operations answer 401. Evaluations by `ruleSetId`, catalog and health endpoints stay anonymous. | Entra cannot be exercised here; secure by default. |
| R4 | Engine validation errors become `{ location, message, code, nodeId? }`. Codes of SPEC 2 6.8 where they apply, plus `node-id-duplicate` and `definition-invalid` for everything else. The `rule-failed` problem also carries `nodeId`. | Studio must map problems to nodes. |
| R5 | Studio problem `type`s: `request-invalid` 400, `context-invalid` 400, `forbidden` 403, `four-eyes-required` 403, `not-found` 404, `conflict` 409, `draft-conflict` 409, `payload-too-large` 413, `graph-invalid` 422, `tests-failed` 422, `tests-required` 422, `import-invalid` 422, `precondition-required` 428, `engine-unavailable` 502. | Stable codes for the UI. |
| R6 | `GET .../draft` with no stored draft returns the active version's graph (or a graph with only the Decision) with `exists: false` and `ETag: "new-<highest version>-<active version, or 0>"`, retired versions counting for the highest. `PUT` (and restore) with that `If-Match` creates the draft; 409 `draft-conflict` if a draft appeared or the tag no longer matches the versions, which are read under the rule set's lock. Publishing requires a stored draft. (Amended after the final review: the plain tag `"new"` allowed a save to silently undo a publish or retirement made in between.) | Implements "editing without a draft creates one" and keeps SPEC 2 section 8's "stale ETag → 409". |
| R7 | Import: the server builds the graph with all positions `(0,0)`; the SPA auto-lays out any graph whose positions are all `(0,0)`. Auto layout exists only in TypeScript. | One layout implementation. |
| R8 | A published version is "broken" when the engine's validate endpoint rejects its expression; computed for the rule-set detail endpoint (cached 60 s). | Acceptance criterion; no extra engine endpoint. |
| R9 | Formula text and formula diff are computed in TypeScript only. | UI-only feature. |
| R10 | Retire body is `{ "comment": "≥5 chars" }`. Archive and restore need no comment. | Q-S10 default. |
| R11 | The conditions quick test builds a context from the schema example overlaid with the entered values, because the engine binds the whole context schema. | D3. |
| R12 | Local dev and docker compose run engine and Studio in Development with DevAuth. Production Entra settings are documented, not exercised. | No tenant available. |

## Review Focus

1. A half-built or hostile graph (gate with no inputs, edge to a missing node, duplicate node ids, unknown node type, 10 000 nodes) saved, validated or imported: a clean 400/problem list, never a 500 or a hang. → Tasks 9, 13.
2. Condition values at the edges (huge decimals, `between` with min > max, `date-time` with different offsets, mixed-case strings, `null` versus absent field, null parent object in a dot path): defined result, never an exception. → Task 5.
3. Engine unreachable or slow during validate, test run or publish: 502 `engine-unavailable`, nothing published. → Tasks 12, 16.
4. Two publishes of the same draft at once: exactly one version, the other gets 409. → Task 16.
5. PostgreSQL connection drops under a running engine: the snapshot stays, LISTEN reconnects, changes made meanwhile are picked up. → Task 6.

## How each task runs

Every task: write failing tests → run them (fail) → implement → run the full verification of Global Constraints → commit. The "Tests prove" list is the minimum.

---

# M6 — Engine for Studio

### Task 1: Node ids and error codes (D2, R4)  — model: sonnet

**Spec:** SPEC-2 §3 D2, §6.8.
**Files:** `src/RulesEngine.Domain/{Node,RuleNode,GroupNode,TraceEntry,ExpressionEvaluator,RuleFailedException}.cs`, `src/RulesEngine.Application/{NodeDefinition,ExpressionValidator,ValidationError}.cs`, `src/RulesEngine.Infrastructure/JsonExpressionReader.cs`, `src/RulesEngine.Api` (trace, problem and validation responses, OpenAPI documents).
**Interfaces produced:** `Node.Id : string?`; `TraceEntry.NodeId : string?`; `ValidationError(string Location, string Message)` gains `Code : string` (default `definition-invalid`) and `NodeId : string?`; public constants class `ValidationCodes`. JSON: node member `id`; trace member `nodeId` (omitted when null); validation error members `code`, `nodeId`.
**Rules:** `id` optional, non-empty string ≤ 64 chars, unique within the expression (`node-id-duplicate`). Codes: unknown rule `rule-unknown`, bad/missing parameters `parameters-invalid`, depth/node limits `limits-exceeded`, `gate-min-inputs` / `not-single-input` for child counts.
**Tests prove:** id round-trips into trace including Skipped nodes; no `nodeId` member when absent (SPEC 1 §6.2 example unchanged); duplicate id error; each code with its `nodeId`; `rule-failed` problem carries `nodeId`.

### Task 2: Context schemas and rule metadata (D4, D5) — model: sonnet

**Spec:** SPEC-2 §3 D4, D5 and the C# example.
**Files:** Create `src/RulesEngine.Domain/ContextSchemaAttribute.cs`; Application port `IContextSchemaRegistry` + `ContextSchemaDescriptor(string Id, string Name, Type ClrType)`; Infrastructure scan + JSON schema export; Api `GET /api/v1/context-schemas`, new `GET /api/v1/rules` shape; annotate `LoanApplication` and the four sample rules.
**Interfaces produced:** `[ContextSchema(id, name)]`; `RuleAttribute.DisplayName : string?`, `RuleAttribute.Deprecated : bool`; `RuleDescriptor` gains `DisplayName` (falls back to id), `Deprecated`, `ContextSchemaId`. `GET /context-schemas` → `[{ id, name, jsonSchema }]`. `GET /rules` → `[{ id, displayName, description, contextSchema, parameterSchema, deprecated }]` (replaces `inputSchema`; update README and tests).
**Rules:** startup fails when a rule's input type has no `[ContextSchema]`, or two types share a schema id. The exported JSON schema must express: nested objects with `required`, nullable (type includes `"null"`), `DateOnly` → `type string, format date`, `DateTimeOffset` → `format date-time`, C# enums → `type string` with `enum` (rules context serialisation uses string enums), numbers as `integer`/`number` only (no string alternative).
**Tests prove:** the above shapes with fake input records covering every field type; both endpoints; startup failures.

### Task 3: Rule sets bound to a context schema (D3, R2) — model: sonnet

**Spec:** SPEC-2 §3 D3.
**Files:** rule-set document reader, `RuleSet` (add `ContextSchema`), definition validator, `ExpressionValidator.Validate` (takes the schema), `EvaluateDecision`, request parser, `rulesets/loan-eligibility.v3.json`, all test fixtures and `tests/scenarios/*`, benchmarks, README.
**Interfaces produced:** `RuleSet.ContextSchema : string`; request field `contextSchema`; error code `rule-input-mismatch`; unknown schema id → error `definition-invalid` at `contextSchema`.
**Rules:** the context is bound to the schema record first, even when no rule needs it (400 `context-invalid`; errors list the rule ids that need the field, possibly empty).
**Tests prove:** missing `contextSchema` in a file blocks startup; mismatch error; schema-first binding with a rule-less-field missing; inline request without/with misplaced `contextSchema` → 400.

### Task 4: No-code conditions in the engine (D1, D10) — model: opus

**Spec:** SPEC-2 §5.1, §5.2, §5.4, D1, D10. Review Focus 2.
**Files:** Domain `ConditionNode` (Domain must not reference System.Text.Json; the node holds a compiled condition behind a Domain interface); Application condition definition model + validator against the schema; Application or Infrastructure evaluator on the context JSON; `JsonExpressionReader` (`kind: condition`); evaluator trace; OpenAPI.
**Interfaces produced:** JSON of §5.4 exactly; trace node name `"<id>@<version>"`; codes `condition-field-unknown`, `condition-operator-invalid`, `condition-value-invalid`.
**Rules:** every row of the §5.2 table; `OrdinalIgnoreCase` strings; numbers as `decimal` (a number outside decimal range in a definition is `condition-value-invalid`; in a context it makes the clause false); null/absent (including a null parent object) → `isNull` true, `isNotNull` false, all else false; `isNull`/`isNotNull` allowed only on nullable or optional fields; arrays not addressable (`condition-field-unknown`); field path segments are camelCase, matched case-insensitively like the binder; 1–20 clauses; `match` `all`|`any`; reason like `applicant.age = 16, expected >= 18` (document the wording per operator in tests; `any` lists every clause; `all` lists the failing clauses when false); `id` matches the slug, `version` ≥ 1. Context values are never logged. `Full` mode returns every node with `nodeId`, `result`, `reason`.
**Tests prove:** a theory per operator per type (true, false, null, absent); each validation code; `applicant.country-in`-style mixed expression through the API with trace.

### Task 5: Engine authentication and the Studio role (D9, D12, R3) — model: sonnet

**Spec:** SPEC-2 D9, D12; R3.
**Files:** Api auth registration, `DevAuth` handler, authorization on inline evaluation and `POST /rulesets/validate`, `appsettings.Development.json`, test helpers (existing inline/validate tests send the DevAuth header), architecture test, README.
**Interfaces produced:** role `RulesEngine.Studio`; header format `Authorization: DevAuth RulesEngine.Studio`; problem types `unauthorized` 401 and `forbidden` 403. Package `Microsoft.Identity.Web`.
**Tests prove:** 401 without a token, 403 with another role, 200 with the role, for both operations; ruleSetId evaluation stays anonymous; Production environment with `DevAuth: true` does not register the scheme (header → 401); a locally signed JWT with `roles` claim is accepted when the test replaces JwtBearer validation parameters. Auth is checked before the body is validated.

Note: plan tasks 4 and 5 come before the Postgres source so that it is built on the final expression format.

### Task 6: PostgreSQL rule-set source (D6, D7, D8, D12) — model: opus

**Spec:** SPEC-2 D6–D8, §9 (tables and engine query), §13 Propagation, Q-S7. Review Focus 5.
**Files:** `RulesEngineOptions.RuleSetSource` (`Files` default | `Postgres`), Infrastructure `Postgres/` (loader, listener hosted service, snapshot with unavailable versions), `IRuleSetProvider` extension, API 503 `ruleset-unavailable`, health check, metric `rules.ruleset.invalid`; test fixture that creates the §9 `rule_set` and `rule_set_version` tables.
**Interfaces produced:** connection string `ConnectionStrings:RulesEngine`; channel `rules_changed`; setting `RulesEngine:PollSeconds` (default 60). The expression column holds the engine expression only; id, version, context schema, evaluation mode, description come from columns.
**Rules:** readiness false until the first successful load; startup does not crash when the database is down (retries, not ready); running instances keep the snapshot on failures; LISTEN reconnects with backoff and reloads after reconnect; an invalid published version is isolated (503 for that id/version; when it is the active (highest) version, requests without version also get 503 — never silently fall back); retired versions and archived rule sets are not loaded (404).
**Tests prove (Testcontainers postgres:18):** publish by insert+NOTIFY is served within 5 s; retire falls back within 5 s; archived → 404; broken version → 503 while another works and the metric increments; poll picks up a change without NOTIFY (short poll setting); kill the backend connections (`pg_terminate_backend`) and a later NOTIFY still works; database down at startup → live but not ready, then ready.

---

# M7 — Studio back-end

### Task 7: Studio solution skeleton and domain model — model: sonnet

**Spec:** SPEC-2 §4, §9, §10, §12 solution structure.
**Files:** `src/RuleStudio.{Domain,Application,Infrastructure,Api}`, `tests/RuleStudio.{Domain,Application,Api}.Tests`, `RulesEngine.slnx`, architecture tests extended (Domain references nothing; Application → Domain; Infrastructure → Application, Domain; Api → Application, Infrastructure; no RuleStudio project references a RulesEngine project).
**Interfaces produced:** `CanvasGraph(int SchemaVersion, string ContextSchema, string EvaluationMode, IReadOnlyList<GraphNode> Nodes, IReadOnlyList<GraphEdge> Edges)`; `GraphNode(string Id, string Type, GraphPosition Position, string? Operator, ConditionRef? Condition, string? Rule, JsonElement? Parameters)` (Type `decision|gate|condition|codeRule`); `GraphEdge(string Id, string Source, string Target, int? Order)`; entities `RuleSet`, `RuleSetDraft`, `RuleSetVersion`, `Condition`, `ConditionVersion`, `TestCase`, `AuditEvent` with §9 fields; a slug value check; `CanvasGraph.Empty(contextSchema)` (only `decision`).
**Tests prove:** the §10 JSON example round-trips (camelCase, null members omitted); architecture rules.

### Task 8: Graph validation, graph → expression, import (R7) — model: opus

**Spec:** SPEC-2 §6.3, §6.8, §10, §5.3. Review Focus 1.
**Files:** `src/RuleStudio.Application/Graphs/`.
**Interfaces produced:** `Problem(string Code, string Severity, string? NodeId, string Message)`; `GraphShapeCheck.Check(CanvasGraph)` → malformed errors that make a graph unsaveable (null members, unknown node type/operator, duplicate node or edge ids, edge to a missing node, missing/extra `decision`, > 1000 nodes or edges); `StructuralValidator.Validate(CanvasGraph)` → the Studio structural error codes of §6.8 (an edge into a rule or condition, or out of the Decision, is reported as `definition-invalid`); `ExpressionBuilder.Build(CanvasGraph, Func<ConditionRef, ConditionDefinition?>)` → engine expression `JsonNode` (children sorted by edge order, orders rewritten 10,20,30, ids copied, detached nodes skipped, missing condition version → problem); `ExpressionImporter.Import(JsonElement definition, ...)` → `CanvasGraph` with generated ids `n-` + 8 random chars, positions 0,0, condition nodes keep `{id, version}` refs and return the inline definitions found.
**Tests prove:** each structural code; §10 example → expression equal to the SPEC 1 §5.1 shape with §5.4 condition; import then build gives the same expression; deep and cyclic graphs terminate without stack overflow.

### Task 9: EF Core persistence, migrations, DB roles — model: sonnet

**Spec:** SPEC-2 §9.
**Files:** `src/RuleStudio.Infrastructure/Persistence/` (DbContext, configurations, initial migration), `.config/dotnet-tools.json` (dotnet-ef), `deploy/db/roles.sql`, `deploy/db/build-migration-bundle.sh` and `.ps1`, Testcontainers fixture in Api tests.
**Interfaces produced:** `RuleStudioDbContext`; `RuleSetDraft.Version : uint` mapped to `xmin` as row version; ports in Application for persistence as needed (keep them small; one port per aggregate area).
**Rules:** schema, names, column types, checks, primary keys and the audit index exactly as §9 (snake_case configured explicitly, no naming package); never migrate at app startup; `rules_migrator` owns the schema, `rules_studio` CRUD, `rules_engine` select on `rule_set`, `rule_set_version` only.
**Tests prove:** migrated schema matches §9 (query `information_schema`/`pg_catalog`); roles script grants as specified (`rules_engine` cannot select `rule_set_draft`); xmin concurrency throws on stale update; the engine's Postgres loader (Task 6) reads a version written through EF (add this cross test in `RuleStudio.Api.Tests`, which may reference the engine host for tests).

### Task 10: Studio host, authentication, security — model: opus

**Spec:** SPEC-2 §11 preamble, §13 (Authentication, Authorisation, Local development, Security headers), R5.
**Files:** `src/RuleStudio.Api` (Program, Auth/, Security/, problem details, OpenAPI at `/openapi/v1.json`, health `/health/live` `/health/ready`, SPA static files with fallback to `index.html` excluding `/api`, `/openapi`, `/health`, `/auth`), test factory with DevAuth user/roles per client.
**Interfaces produced:** policies `Viewer`, `Editor`, `Publisher` (each role includes the lower ones; role values `RuleStudio.Viewer|Editor|Publisher`); `ICurrentUser { string Name; }`; `StudioProblems` factory with R5 types; every endpoint group under `/api/v1` requires `Viewer` by default (fallback policy); `GET /api/v1/me` → `{ name, roles[], canEdit, canPublish, fourEyes, antiforgeryToken }`; antiforgery header `X-XSRF-TOKEN` required on every non-GET/HEAD/OPTIONS `/api` call (400 `request-invalid` when missing); `/auth/login`, `/auth/logout`. DevAuth settings `RuleStudio:DevAuth:{User,Roles}`; in Development a test/E2E request may override with headers `X-Dev-User` and `X-Dev-Roles` or cookie `dev-user` (`name|role,role`).
**Rules:** Entra: OpenID Connect + cookie (`HttpOnly`, `Secure`, `SameSite=Strict`) via Microsoft.Identity.Web; API requests get 401/403, never a redirect; outside Development without `AzureAd` config the app fails to start. CSP without inline scripts, `worker-src 'self' blob:`; `X-Content-Type-Options`, `Referrer-Policy`, HSTS.
**Tests prove:** 401/403 matrix; role inclusion; antiforgery; headers; DevAuth is registered only in Development (the test the spec asks for: builds the host in Production and asserts no DevAuth scheme).

### Task 11: Engine client and catalog — model: sonnet

**Spec:** SPEC-2 §2, §11 catalog rows, §13 Studio → engine. Review Focus 3.
**Files:** Application port `IEngineClient`; Infrastructure `Engine/` HTTP client + token handler; Api catalog endpoints.
**Interfaces produced:** `IEngineClient` with `GetCodeRulesAsync`, `GetContextSchemasAsync`, `ValidateAsync(definition)` → `Problem`s (severity error, engine code, nodeId), `EvaluateAsync(contextSchema, expression, context)` → result (decision + per-node results | rule failure with nodeId | context invalid with errors), always `Full` + trace; `EngineUnavailableException` → 502 `engine-unavailable`. Settings `RuleStudio:Engine:{BaseUrl,Scope,TimeoutSeconds=10,DevAuth}`; client-credentials token via Microsoft.Identity.Web, or the DevAuth header in Development only. Catalog cached 60 s (`TimeProvider`-driven). `GET /catalog/code-rules` adds `usedBy` count (0 until Task 12 provides usage; wire the query there).
**Tests prove:** against the real engine in memory (WebApplicationFactory for `RulesEngine.Api` wired as the HttpClient handler) for catalog, validate, evaluate; cache; timeout/refused → 502; the token never appears in any response.

### Task 12: Rule sets, drafts and audit writer (R6) — model: sonnet

**Spec:** SPEC-2 §4, §7 Rule sets row, §8 (draft, save, delete), §11. Review Focus 1.
**Files:** Application `RuleSets/`, `Audit/`; Api endpoints list, create, get, delete, draft get/put/delete.
**Interfaces produced:** `IAuditWriter.Add(action, entityType, entityId, version?, details?)` in the same SaveChanges/transaction as the change; list item `{ id, name, description, contextSchema, activeVersion?, hasDraft, draftUpdatedBy?, draftUpdatedAt?, lastPublishedBy?, lastPublishedAt?, archived }` with query `?search=&contextSchema=&includeArchived=`; detail adds `versions[] { version, status, publishedBy, publishedAt, comment, broken }` (`broken` false until Task 15); draft `{ graph, basedOnVersion?, updatedAt?, updatedBy?, exists }` + `ETag`. Actions `RuleSetCreated`, `DraftSaved`, `DraftDiscarded`; deleting a never-published rule set also removes its draft and test cases and is audited as `Archived` with details `{ "deleted": true }`.
**Rules:** 428 without `If-Match`, 409 `draft-conflict` stale; graph shape check on save (400); drafts with structural errors save fine; graph contextSchema must equal the rule set's; body limit 1 MB; unknown context schema on create → 400; list is one or two queries (no N+1).
**Tests prove:** each endpoint and role; ETag flow including two concurrent saves; list < 1 s for 500 rule sets; audit rows.

### Task 13: Conditions — model: sonnet

**Spec:** SPEC-2 §5.1, §5.3, §6.5, §7 Conditions row, §11.
**Files:** Application `Conditions/`; Api condition endpoints.
**Interfaces produced:** `GET /conditions` items `{ id, name, description, contextSchema, latestVersion, match, clauses, usedBy, archived }`; `GET /conditions/{id}` with `versions[] { version, match, clauses, comment, createdBy, createdAt }`; create body = §5.1 JSON; new version body `{ name, description, match, clauses, comment }` (name/description update the header, contextSchema and id immutable); usages `[{ ruleSetId, ruleSetName, version (rule set version or null for draft), conditionVersion, status }]`; evaluate body `{ contextSchema, match, clauses, context }` → `{ result, reason }`.
**Rules:** id unique across conditions and code rules (409 `conflict`); definitions validated through the engine (inline validate) before saving (422 `graph-invalid` with problems); concurrent new versions never collide (409 or serialised); archive refused (409) while any `Published` rule-set version uses it; audit `ConditionCreated`, `ConditionVersionCreated`, `ConditionArchived`.
**Tests prove:** the above, including value `abc` for `applicant.age` rejected.

### Task 14: Validate, test run, test cases — model: sonnet

**Spec:** SPEC-2 §6.6, §6.8, §7 Test cases row, §11 test-run response, §13 Privacy.
**Files:** Application `Validation/`, `TestRuns/`, `TestCases/`; Api endpoints.
**Interfaces produced:** `GraphValidationService.ValidateAsync(ruleSet, graph)` → `IReadOnlyList<Problem>` = structural + engine (`/rulesets/validate` on the built expression, only the parts that can be built; for graphs with structural errors, validate each buildable leaf so rule-level problems still show) + warnings `rule-deprecated`, `condition-outdated`, `no-test-cases`. Validate response `{ problems }`. Test-run request `{ graph, context }`, response of §11 including `decision` entry; rule failure → 200 with `decision: null` and that node `Error`. Test case `{ id, name, context, expectedDecision, updatedAt, updatedBy }`; run-all response `{ passed, failed, results[] { caseId, name, expected, actual?, passed, error? } }`, `?version=` for a published version.
**Rules:** UUID v7 ids; unique name per rule set (409); graph with errors cannot be test-run (422 `graph-invalid`); contexts never logged or audited (add a log-capture test); audit `TestCaseCreated/Updated/Deleted`; metric `studio.validation.duration`.
**Tests prove:** acceptance criterion "SPEC 1 §6.1 context shows TRUE with n-country and n-blacklisted not satisfied, reason `FR is not in [BE, LU, NL]`"; privacy; engine down → 502.

### Task 15: Publish, retire, restore, archive, versions — model: opus

**Spec:** SPEC-2 §8 (follow the numbered order exactly), §11, §13 Propagation, D8. Review Focus 3, 4.
**Files:** Application `Publishing/`; Infrastructure transaction + NOTIFY; Api endpoints.
**Interfaces produced:** publish `{ draftEtag, comment }` → 201 `{ version }`; settings `RuleStudio:RequireFourEyes` (unset → true in Production, false otherwise), `RuleStudio:RequireTestCasesToPublish` (true); `GET versions/{v}` → `{ version, status, contextSchema, evaluationMode, graph, expression, comment, publishedBy, publishedAt, retiredBy?, retiredAt? }`; retire `{ comment }` → `{ activeVersion? }`; restore → new draft + ETag; archive. `broken` on rule-set detail (R8). Metrics `studio.publishes`, `studio.publish.rejections` (tag `reason`). Audit `Published`, `Retired` (details: comment), `Restored`, `Archived`.
**Rules:** no HTTP call inside the transaction; `SELECT … FOR UPDATE` on the rule_set row; re-check draft ETag inside; version numbers never reused; NOTIFY inside the transaction; archived rule sets refuse publish/save (409).
**Tests prove:** each rejection (stale 409, problems 422, failing test 422, no test 422, four-eyes 403, short comment 400, Viewer/Editor 403); two parallel publishes → one version; engine down → 502 and nothing written; end to end with the real engine on the same Testcontainers database: v4 served within 5 s, retire → v3 within 5 s; removed rule → engine 503 for that set, `broken: true`.

### Task 16: Export, import, audit query, OpenAPI contract — model: sonnet

**Spec:** SPEC-2 §11 export/import/audit rows, §7 Audit log.
**Files:** Application `ImportExport/`; Api endpoints; `src/RuleStudio.Web/openapi.json` snapshot.
**Interfaces produced:** export → SPEC 1 JSON `{ id, version, description, contextSchema, evaluationMode, expression }` (active version when omitted; 404 when none); import body `{ id, name, description?, definition }` → 201; audit `GET /audit?entityType=&entityId=&actor=&from=&to=&page=&pageSize=` → `{ items[], total, page, pageSize }`, newest first, pageSize ≤ 200. Import of condition nodes: reuse an existing condition version with identical definition; if the id exists with a different definition, create a new version; otherwise create the condition (name = id). Every endpoint declares typed responses (success and problems) with stable `operationId`s so that the generated client is fully typed; a test compares the served OpenAPI with the committed `openapi.json` and prints how to update it (env `UPDATE_OPENAPI=1` rewrites it).
**Tests prove:** export → import round trip builds the same expression and same test results; audit filters; every action of §9's list that exists appears with actor and time and no context data (one scenario test over all write endpoints, which also asserts every non-GET endpoint returns 403 for a Viewer by enumerating the endpoint data source).

---

# M8 — Front-end shell

### Task 17: Web app scaffold, generated client, served by the API — model: sonnet

**Spec:** SPEC-2 §12 front-end, §13.
**Files:** `src/RuleStudio.Web/` (package.json, tsconfig strict, vite config with dev proxy to the Studio API and build output to `../RuleStudio.Api/wwwroot` (gitignored), ESLint typescript-eslint strict, Prettier, Vitest + jsdom + RTL, Tailwind, shadcn components `button, input, textarea, label, dialog, table, tabs, select, badge, checkbox, tooltip, dropdown-menu, alert`), `src/api/` (generated `schema.d.ts`, client with antiforgery header middleware and problem-details error type), `src/strings.ts`, README section, `.gitignore`, `.dockerignore`.
**Interfaces produced:** scripts `dev`, `build`, `lint`, `typecheck`, `test`, `gen:api` (from committed `openapi.json`); `api` client, `ApiError { status, type, title, problems?, body }`; `strings` object.
**Rules:** no inline scripts in the built `index.html` (CSP); all assets local (no CDN).
**Tests prove:** antiforgery middleware and error mapping; all npm scripts green; the built SPA is served by the API (manual check with a built wwwroot, recorded in report).

### Task 18: Shell, routing, roles, rule-set list — model: sonnet

**Spec:** SPEC-2 §7 Rule sets row, §13 Authorisation/Accessibility.
**Interfaces produced:** routes `/` (rule sets), `/rule-sets/:id` (editor, later), `/rule-sets/:id/history`, `/rule-sets/:id/versions/:version`, `/conditions`, `/code-rules`, `/audit`; `useMe()`; layout with nav and skip link; shared `ProblemAlert`, `ConfirmDialog` components; query client setup with 401 → `/auth/login`.
**Features:** table with search and schema filter, new rule set dialog (id validated by slug), import dialog (JSON textarea; Monaco arrives in Task 26), delete (never published) and archive actions, role-aware hiding.
**Tests prove:** Viewer sees no write controls; create flow calls the API and navigates; filter.

### Task 19: Read-only canvas, auto layout, history and catalog pages (R7, R9) — model: sonnet

**Spec:** SPEC-2 §6.1, §6.2, §6.3 auto layout, §7 history and C# rules rows.
**Files:** `src/canvas/` (graph types derived from the generated schema, `layout.ts`, `formula.ts`, node components, `GraphView`), pages.
**Interfaces produced:** `autoLayout(graph): Graph` (deterministic; left to right; inputs top to bottom by order; detached nodes in a far-left column; no library); `needsLayout(graph)`; `toFormula(graph, catalog): string` (§6.7 example exactly: `applicant.is-adult AND (country-in(BE, LU, NL) OR has-guarantor) AND NOT is-blacklisted` — conditions use their id, code rules the id's last dot segment, parameter values in parentheses; XOR/AND/OR parenthesised when nested in another operator; missing inputs shown as `?`); `<GraphView graph readOnly overlay? />`; node components with type colours, IF and C#+lock badges, edge rank badges.
**Features:** version history table (view; compare/restore/retire arrive in Task 28), read-only version page, C# rules catalog page.
**Tests prove:** layout determinism and ordering; formula for the §10 example and edge cases; catalog page renders lock and deprecation.

---

# M9 — Canvas editing

### Task 20: Editor state: operations, connection rules, history — model: opus

**Spec:** SPEC-2 §6.2, §6.3, §6.7.
**Files:** `src/canvas/editor/` (zustand store + pure functions).
**Interfaces produced:** `canConnect(graph, source, target): boolean` (no cycles, no edge into a leaf, none out of Decision, one output per node, `not`/Decision one input); `addNode`, `removeNodes` (never `decision`), `connect` (order = max+10), `disconnect`, `setOutput(nodeId, targetId|null)`, `reorderInput(gateId, edgeId, delta)` (rewrite 10,20,30), `setOperator`, `setParameters`, `setConditionVersion`, `moveNodes`, `copy`/`paste` (new ids, internal edges kept), `undo`/`redo` (100 snapshots; a drag is one entry; selection is not history), `dirty` relative to the last saved graph, `newNodeId()`.
**Tests prove:** every rule and operation; history limit; redo cleared on new change.

### Task 21: Editor page: palette, drag and drop, toolbar — model: sonnet

**Spec:** SPEC-2 §6.1, §6.3, §6.7.
**Features:** `/rule-sets/:id` editor: palette (search; gates, conditions of the schema, C# rules with lock) with drag and drop and Enter-to-add; React Flow wired to the store; `isValidConnection` with invalid targets greyed while dragging; delete, multi-select, Ctrl+Z/Y/C/V, zoom, fit view, minimap, auto layout button; header with draft status, Undo, Redo; read-only for Viewers. Shortcuts must not fire while typing in inputs.
**Tests prove:** palette add and search; Viewer has no palette actions; shortcut handling.

### Task 22: Properties panel and keyboard operation — model: sonnet

**Spec:** SPEC-2 §6.4, §6.7 keyboard.
**Features:** panel per node type; rjsf parameter form (`@rjsf/core`, `@rjsf/shadcn`, `validator-ajv8`; tag input for string arrays; AJV must work under the CSP — ajv8 compiles with `Function`; if CSP blocks it, use a precompiled or custom non-eval validator, do not add `unsafe-inline`; if `unsafe-eval` is the only way, document the ruling in the report); deprecated warning; "Logic is defined in C# and cannot be edited here."; gate operator switch and input reordering (↑ ↓ buttons and drag handles); "Output connects to" select (only valid targets); delete; nodes are Tab-focusable, Enter opens properties and moves focus to the panel.
**Tests prove:** add gate, connect, reorder with keyboard events only; parameters update the graph.

### Task 23: Problems, Formula, JSON tabs and saving — model: sonnet

**Spec:** SPEC-2 §6.1, §6.7, §6.8, §8 Save.
**Features:** bottom tabs; Problems validated 500 ms after the last change (stale responses ignored), count in the tab title, click selects and centres the node, error markers on nodes; Formula tab; JSON tab (read-only, Export downloads the graph, Import replaces the graph from a graph JSON or a SPEC 1 definition, undoable); Save button + Ctrl+S with `If-Match`; 409 → dialog offering "Export my graph" then "Reload"; unsaved-changes warning (beforeunload and in-app navigation); discard draft; auto layout when `needsLayout`.
**Tests prove:** debounce; conflict dialog; navigation guard; acceptance "two code rules + AND → zero problems, formula `A AND B`" at component level.

---

# M10 — Conditions

### Task 24: Conditions library and condition editor — model: sonnet

**Spec:** SPEC-2 §5, §6.5, §7 Conditions row, R11.
**Files:** `src/conditions/`.
**Interfaces produced:** `schemaFields(jsonSchema)` → field tree with kind (`integer|number|string|enum|date|date-time|boolean`) and nullable; `operatorsFor(field)` (§5.2); `valueError(field, operator, value)`; `clauseSentence`; `exampleContext(jsonSchema)`; `<ConditionEditorDialog mode conditionId? contextSchema? onSaved(id, version)>`.
**Features:** all of §6.5; library table with create, edit, archive; usages.
**Tests prove:** only number operators for `applicant.age`; `abc` rejected before saving; nullable hint; quick test.

### Task 25: Conditions on the canvas — model: sonnet

**Spec:** SPEC-2 §5.3, §6.2, §6.4.
**Features:** condition node card shows name, version, clause summary of the pinned version; "vN available" badge and Update action; Edit condition opens the dialog and moves that node to the new version; "[+]" in the palette creates a condition.
**Tests prove:** badge appears when a newer version exists; update changes only that node; save from the node pins the new version.

---

# M11 — Test and publish

### Task 26: Test run panel and canvas overlay — model: sonnet

**Spec:** SPEC-2 §6.6, §13 Privacy.
**Features:** Monaco bundled locally (`loader.config({ monaco })`, workers via Vite `?worker`, no CDN, CSP-compatible), JSON schema diagnostics and completion from the context schema, prefilled example, "Use fictitious data only"; Run sends the current graph; overlay green/red/grey dashed/amber with an icon or text besides colour; Decision TRUE/FALSE; hover and focus show reason; overlay cleared on graph change; Save as test case. Use Monaco for the import dialog too. Lazy-load Monaco.
**Tests prove:** overlay mapping; example generation; error display (Monaco mocked in unit tests).

### Task 27: Test cases tab — model: sonnet

**Spec:** SPEC-2 §7 Test cases row.
**Features:** table (name, expected, last result), add, edit, delete, Run all against the draft or a chosen version; count in the tab title.
**Tests prove:** CRUD calls; run-all results rendering.

### Task 28: Publish, retire, restore, compare, archive — model: sonnet

**Spec:** SPEC-2 §7 history row, §8.
**Features:** publish dialog (requires saved graph: saves first if dirty after confirmation; comment ≥ 5; shows 422 problems / test results, 403 four-eyes, 409 stale); history actions compare (formula diff with active or draft; own small word diff), restore as draft (confirm when replacing a draft), retire (comment; dialog names the version that becomes active or "no active version"); broken marker; export a version.
**Tests prove:** each rejection is shown; retire dialog names the right version; diff.

### Task 29: Audit log page — model: haiku

**Spec:** SPEC-2 §7 Audit log row.
**Features:** table newest first (time, user, action, entity, version, details), filters entity type, entity id, user, date range; paging.
**Tests prove:** filters become query parameters; paging.

---

# M12 — Hardening

### Task 30: Containers and docker compose — model: sonnet

**Spec:** SPEC-2 §12, §13 Deployment, R12.
**Files:** `Dockerfile` (engine, updated for new projects), `Dockerfile.studio` (node build + dotnet publish, chiseled, non-root), `Dockerfile.migrate` (migration bundle), `docker-compose.yml` (postgres:18, role init, migrate job, engine with Postgres source, studio; ports bound to 127.0.0.1), `.dockerignore`, README.
**Rules:** engine connects as `rules_engine`, studio as `rules_studio`; dev passwords only, clearly marked.
**Tests prove:** `docker compose up --build` from clean: create → publish → engine evaluates the published version within 5 s (script `deploy/smoke-test.sh`, output in the report); `docker compose down -v` afterwards.

### Task 31: Studio observability and performance — model: sonnet

**Spec:** SPEC-2 §13 Observability, Performance.
**Features:** OpenTelemetry traces/metrics/JSON logs as the engine does; meters `studio.publishes`, `studio.publish.rejections`, `studio.validation.duration` exported; validate p95 < 300 ms and list < 1 s measured in tests (generous CI margin, record actual numbers).
**Tests prove:** metrics emitted; no context data in logs or spans.

### Task 32: Playwright acceptance tests — model: opus

**Spec:** SPEC-2 §14 acceptance criteria.
**Files:** `tests/RuleStudio.Web.E2E/` (own package.json, exact versions), runner script that starts the docker compose stack (or hosts against a Testcontainers/compose postgres), README.
**Rules:** one test per acceptance criterion, named after it; the broken-rule criterion may rely on a published expression referencing a rule the engine no longer has (insert via SQL); a 200-node canvas smoke test (pan/zoom/drag responsive); run with Chromium (and Edge channel if installed). Fix product bugs the tests find, with unit tests.
**Tests prove:** all 15 criteria pass.

### Task 33: Accessibility pass — model: sonnet

**Spec:** SPEC-2 §13 Accessibility, §6.7.
**Features:** `@axe-core/playwright` over every page and dialog (canvas surface excluded); fix every serious or critical issue; keyboard-only run of the last acceptance criterion re-verified.
**Tests prove:** axe reports zero serious/critical.

### Task 34: User guide and documentation — model: sonnet

**Spec:** SPEC-2 §14 M12, D11.
**Files:** `docs/rule-studio.md` with screenshots in `docs/images/rule-studio/` taken by a Playwright script against the compose stack (fictitious data); README (both services, configuration, Entra app roles, DB roles, migration bundle); SPEC.md note pointing to SPEC-2 for D1–D12.
**Tests prove:** screenshot script runs; every link resolves.

---

## Final review

Whole-branch review by the most capable model over `1bf5aae..main` against SPEC-2, one fix wave, then a last full verification (dotnet, npm, E2E, compose smoke) and a summary for the user including every ruling.

### Task 35: Demo video (user request) — model: sonnet

**Do after:** Task 34.
**Files:** a Playwright walkthrough script beside the E2E tests, `docs/demo/rule-studio-demo.webm` (1920x1080, `recordVideo`, on-screen captions, no audio), `docs/demo/README.md` (narration script and how to re-record). No new packages. Runs against the docker compose stack with fictitious data. About 3-5 minutes.
**Storyline:** rule set list and create "loan eligibility"; create condition "applicant is an adult"; drag rules and AND/OR/NOT gates, connect them, set the country list; fix a problem and show the formula; test run with colours and save a test case; publish and call the engine; change, republish, compare, retire to roll back; locked C# rules, version history, audit log.
**Check:** the video file plays, shows every storyline step, and contains no real data.
