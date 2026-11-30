# SPEC 2 — Rule Studio: web editor for the Business Rules Engine

> Draft v1 · 2026-11-28 · Audience: Claude Code (implementer) and the dev team.
> Builds on **SPEC 1** (`SPEC.md`, the engine). Where SPEC 2 contradicts SPEC 1, **SPEC 2 wins**. Section 3 lists every change to SPEC 1.

---

## 0. Instructions for the implementer

- SPEC 1 milestones M1–M5 must be done first. SPEC 2 continues with M6–M12 (section 14), **one milestone at a time**: build, run all tests, summarise, stop for review.
- Follow this spec literally. If something is ambiguous or contradictory, **ask**. Open questions (section 15) use their stated default until answered.
- No packages beyond section 12 without asking. SPEC 1 conventions (section 10 of SPEC 1) apply to all C# code.
- A milestone is done only when `dotnet build` (warnings as errors), `dotnet test`, `npm run lint`, `npm run typecheck` and `npm test` are all green.

---

## 1. Objective and scope

Build **Rule Studio**, a web application where analysts and developers build rule sets visually: drag rules onto a canvas, wire them into **AND / OR / XOR / NOT** gates that end in one **Decision**, create simple **no-code conditions**, test a draft against a sample context, then **publish** a version that the engine serves.

**C# rules** written by developers appear in the palette with a lock. Users can place them and set their **parameters**, but their **logic is read-only** in the UI.

### In scope

- Rule-set list, create, edit (canvas), version history, retire (rollback), restore, archive.
- Visual logic-tree editor: palette, drag and drop, connect with lines, AND / OR / XOR / NOT, run order on each input, auto layout, undo/redo.
- No-code **condition** library: field / operator / value clauses, versioned, reusable across rule sets.
- C# rule catalog, read-only, with parameter forms generated from their JSON schema.
- Test runs on a draft with results drawn on the canvas; saved test cases; publish gated by validation and tests.
- Draft → publish lifecycle in **PostgreSQL**, audit trail, roles.
- Export / import in the SPEC 1 JSON format.

### Out of scope (v2)

- Branching decision flows ("if true go to B else C"), multiple outcomes. The canvas builds **one boolean logic tree**.
- Editing C# rule logic in the UI.
- Conditions comparing two fields, arithmetic, or "any item in a list" (Q-S6).
- Real-time co-editing (optimistic locking only).
- Business applications calling Rule Studio: they keep calling the engine.

---

## 2. Architecture overview

```mermaid
graph LR
  Browser["Browser<br/>React SPA"] -->|"cookie, same origin"| Studio["RuleStudio.Api<br/>BFF + management API"]
  Studio -->|"EF Core, read/write"| PG[("PostgreSQL 18<br/>schema rules")]
  Studio -->|"HTTPS + Entra token<br/>catalog, validate, inline evaluate"| Engine["RulesEngine.Api<br/>(SPEC 1)"]
  Engine -->|"read-only role<br/>LISTEN rules_changed"| PG
  Apps["Business applications"] -->|"POST /api/v1/evaluations"| Engine
```

- **Rule Studio** = one deployable: ASP.NET Core API that also serves the built React SPA (same origin, no CORS). It owns the database schema.
- **Engine** stays the only component that evaluates rules. Studio never re-implements evaluation: test runs call the engine with an inline expression.
- **Engine reads** published rule-set versions from PostgreSQL with a read-only role and reloads on `NOTIFY`.
- The engine remains the **source of truth for C# rules and context schemas**: Studio reads them from the engine API.

---

## 3. Changes to SPEC 1 (engine)

| # | Change | SPEC 1 section |
|---|---|---|
| D1 | New expression node kind `condition` (no-code clauses), evaluated by a built-in evaluator. Format and semantics in section 5. | 4, 5 |
| D2 | Every node may carry an `id` (string, unique within the expression). The trace returns it as `nodeId`; validation errors carry `nodeId`. Studio always sends ids. | 4, 6 |
| D3 | A rule set has a required `contextSchema`. The context is bound to that schema first (400 `context-invalid` on missing required fields). Every code rule in the rule set must use that schema's record as `TInput`, otherwise validation error `rule-input-mismatch`. | 3, 5 |
| D4 | New attribute `[ContextSchema("loan-application", "Loan application")]` on root input records. New endpoint `GET /api/v1/context-schemas` → `[{ id, name, jsonSchema }]` (via `JsonSchemaExporter`). | 3, 6 |
| D5 | `[Rule]` gains `DisplayName` and `Deprecated` (bool). `GET /api/v1/rules` returns `id, displayName, description, contextSchema, parameterSchema, deprecated`. | 3, 6 |
| D6 | Rule-set source is configurable: `RulesEngine:RuleSetSource` = `Files` (SPEC 1 behaviour, kept for local dev and tests) or `Postgres`. | 5 |
| D7 | Postgres source: loads every `Published` version of non-archived rule sets; listens on channel `rules_changed`, plus a 60 s poll as fallback; swaps the snapshot atomically (SPEC 1 last-known-good rules apply). | 5 |
| D8 | **Per-version isolation** (Postgres source only): a published version that fails validation (e.g. a C# rule was removed) is logged, counted in `rules.ruleset.invalid`, and answers 503 `ruleset-unavailable`. Other rule sets keep working. At startup, readiness is false until the first successful load. | 5, 7 |
| D9 | Authentication: the engine accepts Microsoft Entra ID bearer tokens. Requests with an inline `expression`, and `POST /api/v1/rulesets/validate`, require app role `RulesEngine.Studio` (resolves SPEC 1 Q2 and Q7). | 6, 8 |
| D10 | Evaluation in `Full` mode with `includeTrace: true` returns every node (rules, conditions, gates) with `nodeId`, `result` and `reason`. | 6 |
| D11 | Principle "no database" becomes: **rules have no I/O; the engine reads published rule sets from PostgreSQL.** "UI" is no longer out of scope. | 1 |
| D12 | New error rows: 401 / 403 (auth), 503 `ruleset-unavailable`. | 7 |

Engine example after D3/D4:

```csharp
[ContextSchema("loan-application", "Loan application")]
public sealed record LoanApplication { /* unchanged from SPEC 1 */ }

[Rule("applicant.country-in", "Applicant country is in the list",
      DisplayName = "Country in list")]
public sealed class CountryInRule : IRule<LoanApplication, CountryInParameters> { /* … */ }
```

---

## 4. Concepts

| Term | Meaning |
|---|---|
| Code rule | A C# rule from SPEC 1. Shown with a lock. Parameters editable, logic read-only. |
| Condition | A no-code rule built in Studio: one or more clauses `field operator value`, combined with `all` or `any`. Versioned, reusable. |
| Context schema | The shape of the context for a rule set (e.g. `loan-application`), from a C# record. Drives the field picker and type checks. |
| Canvas graph | What the editor stores for a draft: nodes, edges, positions. May be incomplete. |
| Expression | What the engine runs: the SPEC 1 tree, produced from the graph at publish time, with conditions inlined. |
| Draft | The one working copy of a rule set. Saved any time, even with errors. |
| Version | An immutable published snapshot: expression + graph + who/when/why. Status `Published` or `Retired`. |
| Active version | The highest `Published` version of a rule set. The engine uses it when no version is requested. |

---

## 5. No-code conditions

### 5.1 Definition

```json
{
  "id": "applicant.is-adult",
  "name": "Applicant is an adult",
  "description": "Legal age in Belgium",
  "contextSchema": "loan-application",
  "match": "all",
  "clauses": [
    { "field": "applicant.age", "operator": "gte", "value": 18 }
  ]
}
```

- `id`: slug `^[a-z0-9]+([.-][a-z0-9]+)*$`, immutable, unique across conditions **and** code rules.
- `contextSchema`: immutable after creation.
- `match`: `all` (every clause true) or `any` (at least one). Anything more complex is built on the canvas with gates.
- 1 to 20 clauses.
- `field`: dot path into the context schema (`applicant.age`). Arrays are not addressable in v1.

### 5.2 Operators by field type

The type comes from the context schema (`JsonSchemaExporter` output).

| Field type (JSON schema) | Operators | Value |
|---|---|---|
| `integer`, `number` | `eq`, `neq`, `lt`, `lte`, `gt`, `gte` | number |
| | `between` (inclusive) | `[min, max]`, min ≤ max |
| | `in`, `notIn` | non-empty array of numbers |
| `string` | `eq`, `neq`, `startsWith`, `endsWith`, `contains` | string |
| | `in`, `notIn` | non-empty array of strings |
| `string` with `enum` | `eq`, `neq`, `in`, `notIn` | values from the enum only |
| `string`, format `date` | `before`, `after`, `onOrBefore`, `onOrAfter` | `YYYY-MM-DD` |
| | `between` (inclusive) | `[from, to]` |
| `string`, format `date-time` | same as `date` | ISO 8601 with offset |
| `boolean` | `isTrue`, `isFalse` | none |
| any nullable or optional field | `isNull`, `isNotNull` | none |

- String comparisons are **case-insensitive, ordinal** (`StringComparison.OrdinalIgnoreCase`).
- Numbers compare as `decimal`.
- **Null / absent values**: `isNull` is true, `isNotNull` is false, every other operator returns **false** (never an error). The editor shows this hint under nullable fields.
- No regular expressions in v1.
- Reason text is generated, e.g. `applicant.age = 16, expected >= 18`. With `match: any`, the reason lists every clause.

### 5.3 Versioning

- Saving a condition creates a **new immutable version** (1, 2, 3…), with an optional comment.
- A canvas node pins `{ id, version }`. When a newer version exists, the node shows **"v3 available"** with an **Update** action. Other rule sets are not affected until they update.
- At publish, the pinned version is **inlined** into the expression, so a published rule-set version never changes.
- A condition used by any non-retired published version cannot be archived.

### 5.4 Engine format (D1)

```json
{
  "id": "n-adult",
  "kind": "condition",
  "order": 10,
  "condition": {
    "id": "applicant.is-adult",
    "version": 2,
    "match": "all",
    "clauses": [
      { "field": "applicant.age", "operator": "gte", "value": 18 }
    ]
  }
}
```

The engine validates fields against the rule set's context schema (`condition-field-unknown`, `condition-operator-invalid`, `condition-value-invalid`) and evaluates the clauses on the context JSON. In the trace, the node name is `applicant.is-adult@2`.

---

## 6. The canvas editor

### 6.1 Screen layout

```text
+--------------------------------------------------------------------------------------------------+
| Rule Studio > loan-eligibility   Draft (from v3) saved 14:02   [Undo][Redo] [Save] [Publish]     |
+------------------+--------------------------------------------------------+----------------------+
| PALETTE          | CANVAS (React Flow)                                    | PROPERTIES           |
| [search........] |                                                        |                      |
|                  | [IF is-adult v2]----------------1--+                   | applicant.country-in |
| Gates            |                                    |                   | C# rule, logic locked|
|   AND   OR       | [C# country-in]---1--+             v                   |                      |
|   XOR   NOT      |                      +->(OR)-2->(AND)--->[DECISION]    | Parameters           |
|                  | [C# has-guarantor]-2-+             ^                   |  countries:          |
| Conditions   [+] |                                    |                   |  [BE] [LU] [NL] [+]  |
|   is-adult  v2   | [C# is-blacklisted]-1->(NOT)-----3-+                   |                      |
|                  |                                                        | Output connects to:  |
| C# rules (locked)|                                              [minimap] |  [ OR           v ]  |
|   country-in     |                                                        |                      |
|   has-guarantor  |                                                        | [Delete]             |
|   is-blacklisted |                                                        |                      |
+------------------+--------------------------------------------------------+----------------------+
| Formula: is-adult AND (country-in(BE, LU, NL) OR has-guarantor) AND NOT is-blacklisted           |
| Tabs: [Formula] [Problems (0)] [Test run] [Test cases (3)] [JSON]                                |
+--------------------------------------------------------------------------------------------------+
```

The same rule set as a graph (left to right; the number on each line is its run order):

```mermaid
graph LR
  A["IF applicant.is-adult v2<br/>applicant.age >= 18"] -- 1 --> AND((AND))
  C["C# applicant.country-in<br/>countries: BE, LU, NL"] -- 1 --> OR((OR))
  G["C# loan.has-guarantor"] -- 2 --> OR
  OR -- 2 --> AND
  B["C# applicant.is-blacklisted"] -- 1 --> NOT((NOT))
  NOT -- 3 --> AND
  AND --> D[["Decision"]]
```

### 6.2 Node types

| Node | Look | Inputs | Output | Editable in the UI |
|---|---|---|---|---|
| Decision | Large card on the right, rule-set name. Exactly one per canvas, cannot be deleted. | exactly 1 | — | nothing |
| Gate `and` / `or` / `xor` | Round pill with the operator. | ≥ 2 | 1 | operator can be switched between AND / OR / XOR, inputs kept |
| Gate `not` | Round pill. | exactly 1 | 1 | nothing |
| Condition | Card with an **IF** badge, name, version, clause summary. | none | 1 | opens the condition editor (saving = new version); version update |
| Code rule | Card with a **C#** badge and a **lock** icon, display name, parameter summary. | none | 1 | **parameters only** |

- Each node has **one output edge** at most. To use the same rule twice, place it twice (the expression is a tree).
- Node colour carries type only (gate / condition / code rule / decision). Test results use a separate overlay (6.6).

### 6.3 Connecting and ordering

Enforced **while dragging** with React Flow `isValidConnection`. Invalid targets are greyed out.

- No cycles. No edge into a rule or condition. Max 1 output edge per node. `not` and Decision accept 1 input.
- A new input on a gate gets `order = max + 10`. Edges show the rank (1, 2, 3) as a badge; stored values are 10, 20, 30.
- Reorder inputs from the gate's properties panel (drag handles or ↑ ↓). Orders are rewritten as 10, 20, 30…
- **Auto layout** (button + after import): deterministic tree layout written in-house, left to right, a gate's inputs top to bottom in run order, nodes not attached to the tree in a column on the far left. No layout library.

### 6.4 Properties panel (right)

- **Code rule**: display name, id, description, context schema, **parameters form** generated from its parameter JSON schema (`@rjsf`), "Logic is defined in C# and cannot be edited here." Deprecated rules show a warning.
- **Condition**: name, version, clauses (read-only summary), **Edit condition** (opens the editor, 6.5), **Update to vN** when available.
- **Gate**: operator switch, **Inputs (run order)** list with reordering.
- **Every node**: **Output connects to** dropdown (keyboard alternative to drawing a line), **Delete**.

### 6.5 Condition editor (dialog, also used from the Conditions library)

- Name, id (create only), description, context schema (create only), match `All` / `Any`.
- One row per clause: **field picker** (tree of the context schema with each field's type) → **operator** (only those valid for the type, 5.2) → **value** input typed to the field: number box, text box, tag input for `in`, date picker, enum dropdown, nothing for `isTrue` / `isNull`.
- Live sentence preview: `applicant.age >= 18`.
- **Quick test**: enter field values, see true/false.
- **Usages**: which rule sets use which version.
- Save → new version; the canvas node that opened the editor moves to it.

### 6.6 Test run (bottom panel)

- Context editor (Monaco, JSON, validated and auto-completed against the context schema), pre-filled with an example generated from the schema.
- **Run** sends the current canvas (saved or not) to Studio → engine (inline, `Full` mode, trace on).
- Result overlay on the canvas: **green** satisfied, **red** not satisfied, **grey dashed** skipped, **amber** error. Decision shows **TRUE** / **FALSE**. Hovering a node shows its `reason`.
- **Save as test case**: name + current context + expected decision.

### 6.7 Other editor features

- **Formula** tab: the tree as one line of text, e.g. `applicant.is-adult AND (country-in(BE, LU, NL) OR has-guarantor) AND NOT is-blacklisted`. Also used for version diffs.
- **Problems** tab: server validation (6.8), re-run 500 ms after the last change. Clicking a problem selects and centres its node.
- **JSON** tab: read-only view of the canvas graph; Export / Import buttons.
- Undo / redo (Ctrl+Z / Ctrl+Y, history of 100 graph snapshots), copy / paste (Ctrl+C / Ctrl+V), Delete key, multi-select, zoom, fit view, minimap.
- Save (Ctrl+S). Warning on leaving the page with unsaved changes.
- **Keyboard only** must work: Tab through nodes, Enter opens properties, palette items added with Enter, connections via "Output connects to".

### 6.8 Validation codes

Structural checks run in Studio; rule-level checks come from the engine (`POST /api/v1/rulesets/validate`). Each problem carries `code`, `severity`, `nodeId`, `message`. Drafts can be **saved** with errors; **publish** needs zero errors.

| Code | Severity | Raised by | Meaning |
|---|---|---|---|
| `decision-no-input` | error | Studio | Decision has no input |
| `gate-min-inputs` | error | Studio | AND / OR / XOR has fewer than 2 inputs |
| `not-single-input` | error | Studio | NOT does not have exactly 1 input |
| `node-detached` | error | Studio | Node is not connected to the Decision |
| `graph-cycle` | error | Studio | Cycle (only possible through import) |
| `node-multiple-outputs` | error | Studio | More than one output edge (only possible through import) |
| `rule-unknown` | error | Engine | Code rule id not in the engine catalog |
| `rule-input-mismatch` | error | Engine | Code rule uses another context schema |
| `parameters-invalid` | error | Engine | Parameters missing or invalid |
| `condition-field-unknown` | error | Engine | Field not in the context schema |
| `condition-operator-invalid` | error | Engine | Operator not allowed for the field type |
| `condition-value-invalid` | error | Engine | Value missing or wrong type |
| `limits-exceeded` | error | Engine | Depth > 10 or more than 200 nodes |
| `rule-deprecated` | warning | Studio | Code rule is marked `Deprecated` |
| `condition-outdated` | warning | Studio | A newer condition version exists |
| `no-test-cases` | warning | Studio | Rule set has no test cases |

---

## 7. Other screens

| Screen | Content |
|---|---|
| Rule sets | Table: name, id, context schema, active version, draft status (none / edited by X at T), last published by / at. Search, filter by schema. **New rule set** (id, name, description, context schema) opens an empty canvas with only the Decision. **Import**. |
| Version history (rule set) | Table: version, status, published by / at, comment. Actions: view (read-only canvas), **compare** (formula diff with the active version or the draft), **restore as draft**, **retire**. |
| Conditions | Table: name, id, schema, latest version, used by N rule sets. Create / edit (6.5). Archive when unused. |
| C# rules | Read-only catalog from the engine: display name, id, description, schema, parameter schema, deprecated, used by N rule sets. |
| Test cases (tab in the editor) | Table: name, expected, last result. Add, edit context, delete, **Run all** (against the draft or a chosen version). |
| Audit log | Table, newest first: time, user, action, entity, version, details. Filters: entity, user, date range. |

---

## 8. Lifecycle

```mermaid
stateDiagram-v2
  [*] --> Draft: create / restore / edit active
  Draft --> Draft: save (optimistic lock)
  Draft --> Published: publish vN+1
  Draft --> [*]: discard
  Published --> Retired: retire (previous version becomes active)
  Retired --> Draft: restore as draft
  Published --> Draft: restore as draft
```

- **One draft per rule set.** Editing a rule set without a draft creates one from the active version (`based_on_version`).
- **Save**: `PUT` with `If-Match: <etag>`. A stale ETag → 409; the UI offers **Reload** and keeps the local graph exportable as JSON first.
- **Publish** (Publisher role), in this order:
  1. The request carries the draft ETag: Studio publishes exactly what the user saw.
  2. Full validation (Studio + engine): any error → 422 with problems.
  3. Run every test case through the engine: any failure → 422 with results. At least one test case is required (`RequireTestCasesToPublish`, default `true`).
  4. Four-eyes (`RequireFourEyes`, default `true` in Production): the publisher must not be the last editor of the draft → 403 `four-eyes-required`.
  5. **Only then** open a transaction: lock the `rule_set` row (`SELECT … FOR UPDATE`), re-check the draft ETag, convert graph → expression (conditions inlined), insert version N+1 `Published`, delete the draft, write the audit event, `NOTIFY rules_changed, '<rule set id>'`, commit. No HTTP call inside the transaction.
  6. A comment (≥ 5 characters) is required.
- **Retire** (Publisher): version status → `Retired`; the highest remaining `Published` version becomes active (instant rollback). Retiring the only published version leaves the rule set with no active version (engine 404). Confirmation dialog states which version becomes active.
- **Restore as draft** (Editor): copies a version's graph into the draft (replacing the current draft after confirmation). Publishing it gives a new number; versions are never reused.
- **Archive** (Publisher): retires all versions, hides the rule set from the default list. Never-published rule sets can be **deleted** instead.

---

## 9. Data model (PostgreSQL 18)

Schema `rules`. EF Core 10 migrations in `RuleStudio.Infrastructure`, applied by a **migration bundle** in the deployment pipeline, never at app startup.

```sql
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

create table rules.rule_set_draft (
  rule_set_id       text primary key references rules.rule_set(id),
  graph             jsonb not null,           -- canvas graph, section 10
  based_on_version  int,
  updated_at        timestamptz not null,
  updated_by        text not null
  -- concurrency: PostgreSQL xmin, mapped in EF Core as [Timestamp] uint Version, exposed as the ETag
);

create table rules.rule_set_version (
  rule_set_id      text not null references rules.rule_set(id),
  version          int  not null check (version > 0),
  context_schema   text not null,
  evaluation_mode  text not null check (evaluation_mode in ('ShortCircuit', 'Full')),
  expression       jsonb not null,           -- engine format, conditions inlined
  graph            jsonb not null,           -- for display, diff and restore
  status           text not null check (status in ('Published', 'Retired')),
  comment          text not null,
  published_at     timestamptz not null,
  published_by     text not null,
  retired_at       timestamptz,
  retired_by       text,
  primary key (rule_set_id, version)
);

create table rules.condition (
  id              text primary key check (id ~ '^[a-z0-9]+([.-][a-z0-9]+)*$'),
  name            text not null,
  description     text,
  context_schema  text not null,
  created_at      timestamptz not null,
  created_by      text not null,
  archived_at     timestamptz,
  archived_by     text
);

create table rules.condition_version (
  condition_id  text not null references rules.condition(id),
  version       int  not null check (version > 0),
  definition    jsonb not null,               -- { match, clauses }
  comment       text,
  created_at    timestamptz not null,
  created_by    text not null,
  primary key (condition_id, version)
);

create table rules.test_case (
  id                 uuid primary key,          -- UUID v7
  rule_set_id        text not null references rules.rule_set(id),
  name               text not null,
  context            jsonb not null,
  expected_decision  boolean not null,
  updated_at         timestamptz not null,
  updated_by         text not null,
  unique (rule_set_id, name)
);

create table rules.audit_event (
  id              bigint generated always as identity primary key,
  occurred_at     timestamptz not null,
  actor           text not null,
  action          text not null,   -- RuleSetCreated, DraftSaved, DraftDiscarded, Published, Retired, Restored,
                                   -- Archived, Imported, ConditionCreated, ConditionVersionCreated, ConditionArchived,
                                   -- TestCaseCreated, TestCaseUpdated, TestCaseDeleted
  entity_type     text not null,   -- RuleSet, Condition, TestCase
  entity_id       text not null,
  entity_version  int,
  details         jsonb            -- never contains context data
);
create index audit_event_entity_idx on rules.audit_event (entity_type, entity_id, occurred_at desc);
```

Database roles:

| Role | Rights |
|---|---|
| `rules_migrator` | Owner of schema `rules`; used only by the migration bundle |
| `rules_studio` | `select, insert, update, delete` on all tables of `rules`; only `select, insert` on `audit_event` |
| `rules_engine` | `select` on `rule_set` and `rule_set_version` only |

The engine query: every `Published` version whose rule set has `archived_at is null`.

---

## 10. Canvas graph format (draft and version `graph` column)

```json
{
  "schemaVersion": 1,
  "contextSchema": "loan-application",
  "evaluationMode": "ShortCircuit",
  "nodes": [
    { "id": "decision", "type": "decision", "position": { "x": 980, "y": 200 } },
    { "id": "n-and", "type": "gate", "operator": "and", "position": { "x": 780, "y": 200 } },
    { "id": "n-adult", "type": "condition", "condition": { "id": "applicant.is-adult", "version": 2 }, "position": { "x": 60, "y": 40 } },
    { "id": "n-or", "type": "gate", "operator": "or", "position": { "x": 540, "y": 200 } },
    { "id": "n-country", "type": "codeRule", "rule": "applicant.country-in", "parameters": { "countries": ["BE", "LU", "NL"] }, "position": { "x": 60, "y": 160 } },
    { "id": "n-guarantor", "type": "codeRule", "rule": "loan.has-guarantor", "position": { "x": 60, "y": 260 } },
    { "id": "n-not", "type": "gate", "operator": "not", "position": { "x": 540, "y": 360 } },
    { "id": "n-blacklisted", "type": "codeRule", "rule": "applicant.is-blacklisted", "position": { "x": 60, "y": 360 } }
  ],
  "edges": [
    { "id": "e1", "source": "n-and", "target": "decision" },
    { "id": "e2", "source": "n-adult", "target": "n-and", "order": 10 },
    { "id": "e3", "source": "n-or", "target": "n-and", "order": 20 },
    { "id": "e4", "source": "n-not", "target": "n-and", "order": 30 },
    { "id": "e5", "source": "n-country", "target": "n-or", "order": 10 },
    { "id": "e6", "source": "n-guarantor", "target": "n-or", "order": 20 },
    { "id": "e7", "source": "n-blacklisted", "target": "n-not", "order": 10 }
  ]
}
```

- `order` lives on the edge, because it is the position of an input among its gate's inputs. The edge into the Decision has no order.
- Node ids: `decision` is fixed; others are generated (`n-` + short random id), stable for the life of the graph, and become the expression `id` (D2) so trace results map back to canvas nodes.
- **Graph → expression** (C#, in `RuleStudio.Application`): start at the Decision's input, recurse through edges sorted by `order`, inline each condition's pinned version, copy node ids. Detached nodes are not converted (and block publish with `node-detached`).
- **Import** of a SPEC 1 expression: build the graph (missing ids generated), run auto layout.

---

## 11. Rule Studio API (Studio host)

REST, JSON, Minimal APIs, `/api/v1`, OpenAPI at `/openapi/v1.json`. Problem Details (RFC 9457) as in SPEC 1. Roles are checked **server-side**; the UI only hides what the user cannot do.

| Method | Path | Min. role | Purpose |
|---|---|---|---|
| GET | `/api/v1/me` | Viewer | User name and roles |
| GET | `/api/v1/catalog/code-rules` | Viewer | C# rules from the engine (cached 60 s) + usage counts |
| GET | `/api/v1/catalog/context-schemas` | Viewer | Context schemas from the engine (cached 60 s) |
| GET | `/api/v1/rule-sets` | Viewer | List with status |
| POST | `/api/v1/rule-sets` | Editor | Create rule set + empty draft |
| POST | `/api/v1/rule-sets/import` | Editor | Create rule set + draft from SPEC 1 JSON |
| GET | `/api/v1/rule-sets/{id}` | Viewer | Header + versions summary |
| DELETE | `/api/v1/rule-sets/{id}` | Editor | Delete a never-published rule set |
| POST | `/api/v1/rule-sets/{id}/archive` | Publisher | Archive |
| GET | `/api/v1/rule-sets/{id}/draft` | Viewer | Draft graph, `ETag` header |
| PUT | `/api/v1/rule-sets/{id}/draft` | Editor | Save draft; `If-Match` required (428 without it, 409 if stale) |
| DELETE | `/api/v1/rule-sets/{id}/draft` | Editor | Discard draft |
| POST | `/api/v1/rule-sets/{id}/draft/validate` | Viewer | Validate a graph (body) → problems |
| POST | `/api/v1/rule-sets/{id}/draft/test-run` | Viewer | Evaluate a graph (body) against a context → decision + per-node results |
| POST | `/api/v1/rule-sets/{id}/publish` | Publisher | Body `{ draftEtag, comment }` → new version |
| GET | `/api/v1/rule-sets/{id}/versions/{version}` | Viewer | Version: graph, expression, metadata |
| POST | `/api/v1/rule-sets/{id}/versions/{version}/retire` | Publisher | Retire |
| POST | `/api/v1/rule-sets/{id}/versions/{version}/restore` | Editor | Copy into the draft |
| GET | `/api/v1/rule-sets/{id}/export?version=` | Viewer | SPEC 1 JSON, conditions inlined (active version if omitted) |
| GET, POST | `/api/v1/rule-sets/{id}/test-cases` | Viewer, Editor | List, create |
| PUT, DELETE | `/api/v1/rule-sets/{id}/test-cases/{caseId}` | Editor | Update, delete |
| POST | `/api/v1/rule-sets/{id}/test-cases/run?version=` | Viewer | Run all against the draft, or a version |
| GET, POST | `/api/v1/conditions` | Viewer, Editor | List, create (version 1) |
| GET | `/api/v1/conditions/{id}` | Viewer | Condition with all versions |
| POST | `/api/v1/conditions/{id}/versions` | Editor | New version |
| GET | `/api/v1/conditions/{id}/usages` | Viewer | Rule sets and versions using it |
| POST | `/api/v1/conditions/{id}/evaluate` | Viewer | Quick test of a definition against a context |
| POST | `/api/v1/conditions/{id}/archive` | Editor | Archive when unused |
| GET | `/api/v1/audit` | Viewer | Filter: `entityType`, `entityId`, `actor`, `from`, `to`; paged |

Test-run response:

```json
{
  "decision": true,
  "durationMs": 0.61,
  "nodes": [
    { "nodeId": "decision",      "result": "Satisfied" },
    { "nodeId": "n-and",         "result": "Satisfied" },
    { "nodeId": "n-adult",       "result": "Satisfied" },
    { "nodeId": "n-or",          "result": "Satisfied" },
    { "nodeId": "n-country",     "result": "NotSatisfied", "reason": "FR is not in [BE, LU, NL]" },
    { "nodeId": "n-guarantor",   "result": "Satisfied" },
    { "nodeId": "n-not",         "result": "Satisfied" },
    { "nodeId": "n-blacklisted", "result": "NotSatisfied" }
  ]
}
```

A graph with errors cannot be test-run: 422 with the problems.

---

## 12. Tech stack

**Front-end** (`src/RuleStudio.Web`)

- Node.js 24 LTS, React 19, TypeScript (`strict: true`), Vite. Pin exact versions in `package-lock.json`.
- `@xyflow/react` 12 (React Flow): canvas, custom node types, handles, minimap.
- `zustand` 5: editor state (graph, selection, history).
- `@tanstack/react-query` 5: server state. `react-router` 7: routing.
- Tailwind CSS + shadcn/ui components, `lucide-react` icons.
- `@rjsf/core` 6 + `@rjsf/shadcn` + `@rjsf/validator-ajv8`: parameter forms from JSON schema.
- `@monaco-editor/react`: JSON editors (test context, import).
- `openapi-typescript` + `openapi-fetch`: API client **generated** from the Studio OpenAPI document (`npm run gen:api`). No hand-written DTO types.
- Tests: Vitest + React Testing Library (unit), Playwright (end-to-end), `@axe-core/playwright` (accessibility).
- ESLint (`typescript-eslint` strict) + Prettier.

**Studio back-end** (.NET 10)

- ASP.NET Core Minimal APIs; serves the SPA from `wwwroot` (Vite build output) with fallback to `index.html`.
- EF Core 10 + `Npgsql.EntityFrameworkCore.PostgreSQL` 10.x.
- `Microsoft.Identity.Web`: OpenID Connect sign-in (BFF cookie) and token acquisition for the engine.
- Tests: SPEC 1 test packages + `Testcontainers.PostgreSql` (real PostgreSQL 18 in tests; no in-memory provider).

**Engine additions** (M6)

- `Npgsql` (plain ADO.NET, read-only queries; no EF Core in the engine). `Microsoft.Identity.Web` (JWT bearer). `Testcontainers.PostgreSql` for tests.

**Not allowed** (in addition to SPEC 1): Redux, MobX, Material UI, other diagram libraries, layout libraries (dagre, elkjs), Moment.js, Bootstrap.

**Solution structure** (same repository and solution as SPEC 1)

```text
src/
  RulesEngine.*                     # SPEC 1, extended in M6
  RuleStudio.Domain/                # RuleSet, Draft, RuleSetVersion, Condition, TestCase, CanvasGraph
  RuleStudio.Application/           # use cases, structural validation, graph -> expression, ports
  RuleStudio.Infrastructure/        # EF Core DbContext, migrations, engine HTTP client, NOTIFY
  RuleStudio.Api/                   # endpoints, BFF auth, serves the SPA
  RuleStudio.Web/                   # React SPA (Vite)
    src/
      api/          # generated client
      canvas/       # React Flow nodes, edges, connection rules, layout, history
      conditions/   # condition editor
      pages/
      components/   # shadcn/ui
tests/
  RuleStudio.Domain.Tests/
  RuleStudio.Application.Tests/
  RuleStudio.Api.Tests/             # WebApplicationFactory + Testcontainers
  RuleStudio.Web.E2E/               # Playwright
docker-compose.yml                  # postgres:18, engine, studio
```

Same ports-and-adapters rules as SPEC 1: `RuleStudio.Domain` references nothing; architecture tests enforce it.

---

## 13. Non-functional requirements

| Area | Requirement |
|---|---|
| Authentication | Microsoft Entra ID, OpenID Connect, **BFF**: the SPA never holds tokens. Auth cookie `HttpOnly`, `Secure`, `SameSite=Strict`. Antiforgery token on every non-GET call. |
| Authorisation | Entra app roles `RuleStudio.Viewer`, `RuleStudio.Editor`, `RuleStudio.Publisher` (each includes the rights of the one before). Enforced on every endpoint. |
| Studio → engine | Client-credentials token (managed identity in Azure, secret in Key Vault otherwise) with app role `RulesEngine.Studio`. Never sent to the browser. |
| Local development | `DevAuth` scheme: user and roles from `appsettings.Development.json`. Registered **only** in Development; a test fails the build if it is registered elsewhere. |
| Privacy (GDPR) | Test contexts may hold personal data: the test panel shows "Use fictitious data only". Contexts are never written to logs or the audit log. |
| Security headers | CSP (no inline scripts; Monaco worker allowed explicitly), `X-Content-Type-Options`, `Referrer-Policy`, HSTS. |
| Performance | Canvas stays smooth (pan, zoom, drag) with 200 nodes on a standard office laptop. Validate round trip p95 < 300 ms. Rule-set list < 1 s for 500 rule sets. |
| Propagation | A publish or retire is served by every engine instance within 5 s. |
| Browsers | Latest Microsoft Edge and Google Chrome. |
| Accessibility | WCAG 2.1 AA on all non-canvas UI (axe: zero serious or critical issues). Canvas operable by keyboard (6.7). |
| Language | English UI in v2; all strings in one resource file so French / Dutch can be added (Q-S5). |
| Observability | OpenTelemetry as in SPEC 1. Studio metrics: `studio.publishes`, `studio.publish.rejections` (tag: reason), `studio.validation.duration`. |
| Deployment | One container for Studio (API + SPA), one for the engine, managed PostgreSQL 18. Migration bundle runs before the Studio rollout. |

---

## 14. Milestones (continue after SPEC 1 M5)

6. **M6 — Engine for Studio**: D1–D12. Context schemas, `condition` nodes + evaluator + all operators, node ids in trace and errors, `Deprecated`, rule-set `contextSchema`, Postgres source with LISTEN/NOTIFY + poll + per-version isolation, Entra auth and the `RulesEngine.Studio` role. Tests with Testcontainers.
7. **M7 — Studio back-end**: projects, EF Core model, migrations + bundle, DB roles script, BFF auth + DevAuth, rule sets / drafts (ETag) / conditions + versions / test cases / audit, engine client, catalog cache, graph → expression, structural validation, publish / retire / restore / archive / import / export. API tests on PostgreSQL.
8. **M8 — Front-end shell**: Vite app inside `RuleStudio.Web`, served by the API, generated client, layout, routing, `/me` and role-aware UI, rule-set list, **read-only canvas** of a version (custom nodes, auto layout), version history, C# rule catalog page.
9. **M9 — Canvas editing**: palette drag and drop, connection rules, edge order badges, properties panel (parameters via rjsf, inputs order, "Output connects to"), undo / redo, copy / paste, keyboard support, Problems tab (debounced validate), Formula tab, save with conflict handling.
10. **M10 — Conditions**: library page, condition editor (field picker, operators by type, typed values, quick test), versions, usages, "update available" on canvas nodes.
11. **M11 — Test and publish**: test panel (Monaco + schema), canvas result overlay, test cases + run all, publish dialog with all checks, four-eyes, retire with confirmation, restore, formula diff, audit page.
12. **M12 — Hardening**: Playwright tests for every acceptance criterion, axe pass, docker compose, OpenTelemetry, user guide in `docs/rule-studio.md` with screenshots.

### Acceptance criteria

- [ ] From an empty canvas, a user drags two code rules and an AND gate, connects them to the Decision, and gets zero problems and the formula `A AND B`.
- [ ] Drawing a second input into NOT, an edge into a rule, or a cycle is refused while dragging.
- [ ] A C# rule card shows a lock; its panel shows description and a parameters form; nothing in the UI or API can change its logic.
- [ ] Creating condition `applicant.is-adult` offers only number operators for `applicant.age`; a value `abc` is rejected before saving.
- [ ] Editing a condition creates version 2; a rule set pinned to version 1 shows "v2 available" and is unchanged until updated.
- [ ] Test run with the context of SPEC 1 section 6.1 shows TRUE and matches section 11: `n-country` and `n-blacklisted` red (not satisfied, `n-country` with reason `FR is not in [BE, LU, NL]`), every other node green.
- [ ] Publish is refused while there is a problem of severity error, a failing test case, or no test case.
- [ ] With four-eyes on, the last editor of a draft cannot publish it (403 `four-eyes-required`).
- [ ] After publishing v4, `POST /api/v1/evaluations` on the engine uses v4 within 5 s without restart; after retiring v4, it uses v3 within 5 s.
- [ ] Removing a C# rule used by a published version: the engine still starts, that rule set answers 503 `ruleset-unavailable`, others work; Studio marks the version as broken.
- [ ] Two users edit the same draft: the second save gets 409 and the UI offers Reload, with export of the local graph first.
- [ ] A Viewer sees everything read-only; write endpoints return 403 for them.
- [ ] Every create, save, publish, retire, restore, archive, import and test-case change appears in the audit log with user and time, and no context data.
- [ ] Export of a version and re-import as a new rule set gives the same formula and the same test results.
- [ ] A user can add a gate, connect it, reorder its inputs and save using only the keyboard.

---

## 15. Open questions

Until answered, implement the default.

| # | Question | Default |
|---|---|---|
| Q-S1 | Can users set **parameters** of C# rules on the canvas (logic stays locked)? | Yes |
| Q-S2 | Four-eyes on publish (publisher ≠ last editor)? | On in Production, off in Development |
| Q-S3 | Require at least one passing test case to publish? | Yes |
| Q-S4 | Identity provider and who gets which role? | Entra ID app roles assigned through Entra groups |
| Q-S5 | UI languages? | English only; strings ready for FR / NL |
| Q-S6 | Conditions comparing two fields (e.g. `amount <= income * 5`) or "any item in a list"? | Not in v2 |
| Q-S7 | Should the engine start without PostgreSQL (local snapshot cache)? | No: not ready until the first load; running instances keep their snapshot |
| Q-S8 | Retention of audit events and retired versions? | Keep forever |
| Q-S9 | Should C# rule cards link to their source code in the repository? | No |
| Q-S10 | Should retiring require a comment and four-eyes like publishing? | Comment yes, four-eyes no |
