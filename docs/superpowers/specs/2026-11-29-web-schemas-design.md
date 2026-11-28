# Design: context schemas created on the web

Status: **draft, waiting for approval**. Nothing described here is built.
It extends SPEC 2 (`docs/SPEC-2.md`). It does not depend on the separate sign-in draft, which is set aside.

Marks: **[agreed]** = the proposal the product owner asked to have written up. **[proposed]** = a detail I chose,
please check it.

## Delivery rule

**Never merge to `main`.** This covers this spec, its plan and its code. All work stays on branches: task branches
may be merged into this feature's branch, never into `main`, and nothing is pushed. Only the product owner merges
to `main`. The implementation plan must repeat this rule in its global constraints, and every task instruction to
an agent must include it.

## 1. Intent

A user defines the data of a decision on a web page, without a developer or an engine restart. **[agreed]**
Developer schemas in C# keep working. **[agreed]**

| Kind | Made by | A rule set on it can use |
|---|---|---|
| Code schema (today) | Developer, in C# | Conditions, C# rules, gates |
| Web schema (new) | User, in Rule Studio | Conditions and gates only **[agreed]** |

## 2. Goals and non-goals

Goals: create, version and publish a web schema; build conditions, rule sets, test cases on it; the engine checks
callers' data against it and decides; a schema change never changes a published decision by itself.

Non-goals (first version): C# rules or any user code on web schemas; lists (arrays); calculated fields; reusable or
recursive types; free JSON Schema editing or import; turning a code schema into a web schema; web schemas when the
engine loads rule sets from files. All **[proposed]**.

Anti-goals: data accepted without checking; a published rule set changing behaviour because a schema was edited;
any change in how code schemas behave.

## 3. Approaches

| Approach | Good | Trade-off |
|---|---|---|
| **1. Store the schema as data; the engine checks JSON against it (chosen [agreed])** | No restart; conditions already work this way | A second data checker that must stay consistent with the C# one |
| 2. Generate C# types while the engine runs | Reuses today's binding | Runtime code generation: harder security, memory that isn't freed, hard to debug |
| 3. Generate C# source for a developer to commit | Simple engine | Not self-service: still a developer and a deployment |

## 4. What exists today (checked in the code)

- A condition is **compiled** against a JSON Schema description of the context (`ContextFields`) and **evaluated on
  the raw JSON** (`ContextCondition`). Neither needs a C# type once it has the description.
- The description is produced from a C# type (`IRuleSchemaProvider.DescribeContext`).
- Before a decision, the data is checked by **binding it to the C# type** (`JsonContextBinder`).
- `ContextSchemaDescriptor` requires a C# type. This is the main engine change.
- The engine reads only `rule_set` and `rule_set_version` from the database.
- Studio gets the list of schemas from the engine. Rule sets, versions and conditions store a schema id.

So the new work in the engine is: a schema kind without a C# type, a checker for JSON data, loading schemas from the
database, and keeping C# rules off web schemas.

## 5. What a web schema contains

- `id`: slug as for rule sets, unchangeable; unique across web schemas and, when created, code schemas.
  Name (1 to 100 characters) and optional description.
- Fields: `name`, `type`, `required`, `nullable`, optional description.
- Types **[proposed]**: text, whole number, decimal number, yes/no, date, date-time, choice (a list of text values),
  group (named sub-fields).
- Field names: `^[a-z][A-Za-z0-9]*$`, at most 64 characters. No two names in a group may differ only by case,
  because conditions match names without regard to case.
- Limits **[proposed]**: 200 fields in total, 5 levels, 100 values per choice, 20 clauses per condition as today.
- Optional rules such as minimum, maximum or text pattern are **not** included: conditions decide.

Studio stores this field model. The engine derives from it the same JSON Schema shape it exports for code schemas,
so that `ContextFields`, the condition editor and the example-data builder work unchanged.

## 6. Checking data

For the same field types and the same data, a web schema must accept and reject what an equivalent C# record does,
and report problems in the same shape (`context-invalid`, field path and message). This includes missing and null
fields, wrong types, number ranges, date formats, choice values, name case, duplicate names and unknown extra fields.

The builder must first write down today's C# behaviour for each of these, as tests, and run the same table against
both checkers. Error text may differ only where it names a C# type. Number ranges **[proposed]**: whole number =
64-bit integer, decimal number = .NET `decimal`.

Existing limits on request size and depth stay. Data is never logged, audited or stored, as today.

## 7. Versions

- A web schema has one **draft** and numbered **published versions**, which never change. Version numbers are not
  reused.
- A rule set on a web schema stores the schema id **and version** in its draft and in every published version. For
  code schemas the version is empty. This also tells the two kinds apart.
- A new schema version changes nothing by itself. An editor moves a rule set's draft to it with "Update schema".
  Studio then rechecks the graph and test cases and shows the problems. Publishing needs them to pass, as today.
- **Publishing that rule set changes what callers must send.** The publish dialog lists the schema differences and
  marks breaking ones. **[proposed]**
- Breaking: remove or rename a field, change its type, add a required field, make a field required, forbid null,
  remove a choice value. Others are compatible for callers. Studio computes this; breaking changes are allowed but
  need an explicit confirmation when the schema version is published. **[proposed]**
- Rolling back (retire) restores the earlier rule set version **with its earlier schema version**.
- A caller may pin a rule set version, as today, and then keeps that schema version.
- A condition belongs to a schema id. It can be used in a rule set only if it compiles against that rule set's
  schema version; otherwise it is a problem on its node.
- A schema version in use by a published rule set version stays available to the engine. A schema can be archived
  (no new rule sets or versions) only when no rule set that isn't archived has it in a draft or published version.
  Nothing used by history is deleted. **[proposed]**

## 8. Engine

- Reads published web schema versions from new database tables (read-only access added to `rules_engine` in
  `roles.sql`).
- A publish of a schema notifies the engine like a rule set publish, and is usable within 5 seconds.
- Schemas and the rule sets that use them are loaded as **one consistent snapshot**. One bad schema makes only the
  rule sets that use it unavailable (503, as for a broken rule set today); it does not stop the load.
- `GET /api/v1/context-schemas` returns both kinds, with `kind` (`code` or `web`) and, for web, `version`. Without
  parameters it lists the latest published version of each; one older version can be requested.
- Inline expression checks and evaluation (Studio-only) accept an optional `contextSchemaVersion`.
- A C# rule in an expression on a web schema is a validation error with its own code, even if the ids match.
- If a developer later adds a code schema with the id of a web schema, rule sets keep their own kind (version set or
  empty). Studio shows the conflict, and no new rule set can be created on the web one. **[proposed]**
- Compiled data kept per schema version must be released when the snapshot no longer holds it.
- With rule sets loaded from files, only code schemas exist.

## 9. Rule Studio

- New **Schemas** page: list (both kinds; code schemas read-only), editor with a field tree, a live example of the
  data, version history, compare, publish, archive, and "used by".
- The editor works by keyboard and passes the same accessibility checks as other pages.
- Draft saving uses the same conflict protection as rule set drafts (a stale save gets a 409; the "no draft yet"
  case must not allow a lost update).
- Choosing a schema for a new rule set or condition shows the kind. On a web schema, the palette has no C# rules.
- A condition needs a published schema version.
- Export of a rule set includes the schema id and version, not the schema itself. Import requires that version to
  exist. Schema export and import are not included. **[proposed]**
- API: the same error shapes, antiforgery rules and OpenAPI contract test as today.

## 10. Permissions and audit

- Viewer: read. Editor: create and edit schema drafts. Publisher: publish and archive. **[proposed]** (No new role.)
- Where two-person publishing is on, it also applies to schema versions. **[proposed]**
- A comment of at least 5 characters is required to publish.
- Audit: schema created, draft saved, draft discarded, published, archived, and a rule set's schema update. Field
  names and types may be recorded; data never.

## 11. Existing data

A database migration adds the schema tables and an empty schema-version column. Everything that exists today is on a
code schema and keeps working, with no change to callers.

## 12. Acceptance

1. Create "Insurance claim" with `claimAmount`, `claimType` and `hasPoliceReport`, publish it, create a condition
   and a rule set, test, publish, and get a decision from the engine, without restarting anything.
2. The comparison table of section 6 passes for both checkers.
3. Invalid data returns `context-invalid` naming the field.
4. A C# rule can't be added on a web schema, in the UI or through the API.
5. Publishing schema version 2 changes no decision and no accepted data.
6. After "Update schema" and publish, callers need the new shape; retiring that version restores the old one.
7. A breaking change is shown and needs confirmation.
8. A condition that no longer fits is a problem on its node, and publishing is refused.
9. A bad schema makes only its rule sets unavailable.
10. Concurrent draft saves and publishes can't lose a change or reuse a version number.
11. All existing tests and browser tests pass; the new pages pass the accessibility checks.
12. No data from a request appears in logs, traces or the audit log.

## 13. Size and order

A large feature. Suggested order, each part testable alone: (1) behaviour table and the engine's schema kind and data
checker; (2) database, versions and engine loading; (3) Studio API; (4) schema pages; (5) rule set and condition
screens; (6) browser tests and user guide.

## 14. Left to the builder

Table layout, class names, how the field model is stored, how differences are computed and shown, API route names,
and the task breakdown.
