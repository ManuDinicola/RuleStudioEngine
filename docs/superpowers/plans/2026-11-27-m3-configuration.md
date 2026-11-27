# M3 — Configuration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Rule sets load from JSON files, every error is reported together, invalid files stop startup, and file changes apply without a restart while the last valid snapshot survives a bad change.

**Architecture:** `Infrastructure` reads JSON into a format-neutral expression definition, collecting format errors. `Application` validates the definition (§4.5) and builds the `Domain` tree, so inline expressions can reuse it in M4. A store in `Infrastructure` holds one immutable snapshot, swapped atomically, behind `IRuleSetProvider`.

**Tech Stack:** .NET 10, System.Text.Json, options pattern, `PhysicalFileProvider`/`IChangeToken`, `System.Diagnostics.Metrics`, xunit.v3, `Microsoft.AspNetCore.Mvc.Testing`.

**Spec:** "SPEC — Business Rules Engine Microservice (.NET 10)", Draft v1, 2026-11-27. It was pasted into the chat and is not in the repo, so the values this plan needs are copied below.

## Global Constraints

- The Global Constraints of the M1 and M2 plans still apply.
- Files live in `RulesEngine:RuleSetsPath` (default `rulesets/`), one rule-set version per file. File names are free; `id` and `version` inside the file are authoritative. A duplicate `(id, version)` is an error.
- File shape (§5.1): `{ "id", "version", "description", "evaluationMode", "expression" }`. A node is `{ "kind": "rule", "order", "rule", "parameters" }` or `{ "kind": "and"|"or"|"xor"|"not", "order", "children" }`.
- §4.5 errors, all reported together: unknown rule id; invalid or missing parameters; wrong child count (`and`/`or`/`xor` at least 2, `not` exactly 1); missing or duplicate sibling `order`; depth over `MaxDepth` (10); node count over `MaxNodes` (200).
- Several versions may be loaded. No version requested means the highest.
- Any invalid file at startup: the service does not start, and the log names the file and every error.
- Reload: watch with `PhysicalFileProvider`/`IChangeToken`, debounce 500 ms, reload the whole folder as one snapshot, swap atomically. An invalid snapshot keeps the previous one, logs an error and increments `rules.ruleset.reload.failures`. A change applies within 5 seconds.
- Settings, bound with the options pattern and `ValidateOnStart()`: `RuleSetsPath` `rulesets`, `AllowInlineExpressions` `true`, `MaxDepth` `10`, `MaxNodes` `200`, `MaxRequestBodyBytes` `262144`.
- Never log context, trace or rule reasons.
- The only new package is `Microsoft.AspNetCore.Mvc.Testing` 10.0.15, listed in §10.
- Stage files by path. `src/RulesEngine.Api/Properties/` is not ours and stays uncommitted.

## Decisions to confirm before execution

- **D1, how files are read.** §5.1 says `kind` is a System.Text.Json polymorphic discriminator (`[JsonPolymorphic]`/`[JsonDerivedType]`). Plain deserialization stops at the first error, which breaks "all errors at once". **Proposed:** read the JSON node by node with a tolerant reader that continues after each error, using the same `kind` values. Add the attributed DTOs in M4, only if returning a definition needs them. Alternative: add the DTOs now and keep them beside the reader, which means two descriptions of the format.
- **D2, unknown fields.** **Proposed:** any unknown field is an error (`"oder"`, `children` on a rule, `parameters` on a group), like rule parameters.
- **D3, missing or empty folder.** **Proposed:** a missing folder, or one with no `*.json` file, is invalid. At startup the service does not start; on reload the previous snapshot stays. This stops an accidental delete from removing every rule set. Cost: you cannot run with inline expressions only.
- **D4, counting and the root.** **Proposed:** the root is depth 1, every node counts toward `MaxNodes`, and an `order` on the root is accepted and ignored.
- **D5, header fields.** **Proposed:** `id` is required, non-blank and case-sensitive; `version` is a required whole number of at least 1; `description` is optional; `evaluationMode` is optional (default `ShortCircuit`, §4.4) and must be `ShortCircuit` or `Full`.

## Design choices made by this plan

- Only top-level `*.json` files are read. Comments and trailing commas are errors. A UTF-8 byte order mark is accepted. A field repeated in one object is an error.
- Error locations point into the file, for example `expression.children[1].order`, because a node without a valid `order` has no trace path.
- A relative `RuleSetsPath` is resolved against the content root.
- `MaxDepth` accepts 1 to 100 so that recursion stays safe. `MaxNodes` and `MaxRequestBodyBytes` must be at least 1.
- Past the depth limit the validator reports one error and does not descend further.
- Settings are read once at startup. Only rule-set files reload.
- `PhysicalFileProvider` honours `DOTNET_USE_POLLING_FILE_WATCHER=true`, which mounted volumes may need. Polling runs every 4 s, close to the 5 s target; M5 documents this.
- The reload metric uses a `Meter` named `RulesEngine`. M5 exports it.
- The `EvaluateDecision` use case and the endpoints are M4.

## Review Focus

1. A file is locked or only half written when the reload runs: the previous snapshot stays, nothing crashes, and the next change loads. (Task 5)
2. A file changes while a reload is running: that change is not lost. (Task 5)
3. A bad edit is followed by a fix: the fix applies without a restart. (Task 5)
4. A file is empty, not JSON, an array, or saved with a byte order mark: a clear error naming the file, or a successful load for the byte order mark. (Tasks 3, 4)
5. Editor temporary files and subfolders sit in the folder: they are ignored. (Task 4)

---

### Task 1: Settings and the parameter-validation crash

**Files:**
- Create: `src/RulesEngine.Infrastructure/RulesEngineOptions.cs`, `RuleSetServiceCollectionExtensions.cs`
- Modify: `JsonParameterBinder.cs`
- Test: `tests/RulesEngine.Infrastructure.Tests/OptionsTests.cs`, `ParameterBinderTests.cs`

**Interfaces:**
- Produces: `sealed record RulesEngineOptions` with the five §5.4 properties and defaults, section name `RulesEngine`.
- Produces: `IServiceCollection AddRuleSets(this IServiceCollection services, IConfiguration configuration)`, which binds the options, validates DataAnnotations and calls `ValidateOnStart()`.

- [ ] **Step 1: Write the failing tests**
  - `Defaults_match_the_spec`.
  - `Invalid_settings_stop_the_host_from_starting` (theory): blank `RuleSetsPath`; `MaxDepth` 0 and 101; `MaxNodes` 0; `MaxRequestBodyBytes` 0. `host.StartAsync()` throws `OptionsValidationException`.
  - `A_validation_attribute_that_cannot_check_the_type_is_a_binding_error`: `[MinLength(1)] int` gives an error naming the field instead of throwing, both with and without a shape error elsewhere.
- [ ] **Step 2:** Run the tests. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `dotnet build` and `dotnet test`. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(infrastructure): add validated settings and contain validator failures`

### Task 2: Expression validation

**Files:**
- Create in `src/RulesEngine.Application/`: `NodeDefinition.cs`, `RuleDefinition.cs`, `GroupDefinition.cs`, `UnreadableDefinition.cs`, `ValidationError.cs`, `ExpressionLimits.cs`, `ExpressionValidation.cs`, `ExpressionValidator.cs`
- Test: `tests/RulesEngine.Infrastructure.Tests/ExpressionValidatorTests.cs`

**Interfaces:**
- Consumes: `IRuleRegistry`, `IParameterBinder`.
- Produces:
  - `abstract record NodeDefinition(string Location, int? Order)` with `bool OrderIsUnreadable { get; init; }`, so a wrong-typed `order` is not also reported as missing.
  - `RuleDefinition(..., string? RuleId, JsonElement? Parameters)`; a null id was already reported by the reader.
  - `GroupDefinition(..., LogicalOperator Operator, IReadOnlyList<NodeDefinition>? Children)`; null children were already reported.
  - `UnreadableDefinition` for a node the reader could not understand. It counts as a child and a node.
  - `sealed record ValidationError(string Location, string Message)`
  - `sealed record ExpressionLimits(int MaxDepth, int MaxNodes)`
  - `sealed record ExpressionValidation(Node? Root, IReadOnlyList<ValidationError> Errors)`; `Root` is null when there are errors or an unreadable node.
  - `sealed class ExpressionValidator(IRuleRegistry registry, IParameterBinder binder) { ExpressionValidation Validate(NodeDefinition root, ExpressionLimits limits); }`, registered as a singleton by `AddRuleSets`.

- [ ] **Step 1: Write the failing tests**
  - A valid definition of the §4.2 tree builds the `Domain` tree with bound parameters and sorted children.
  - One test for each §4.5 error, with its location.
  - `Child_count_errors` (theory): the same rows as `GroupNodeTests.Wrong_child_count_is_rejected`.
  - Each parameter error from the binder is reported at `<location>.parameters`.
  - `All_errors_are_reported_together`: one tree with every error kind yields all of them.
  - Limits: depth 10 passes and 11 fails; 200 nodes pass and 201 fail; each limit is reported once; custom limits apply; an `order` on the root is ignored.
- [ ] **Step 2:** Add shells and run. Expected: FAIL.
- [ ] **Step 3:** Implement. Never call the `GroupNode` constructor unless its invariants hold.
- [ ] **Step 4:** Run. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(application): add expression validation`

### Task 3: JSON rule-set reader

**Files:**
- Create: `src/RulesEngine.Application/IExpressionReader.cs`, `ExpressionRead.cs`
- Create: `src/RulesEngine.Infrastructure/JsonExpressionReader.cs`, `RuleSetDocument.cs`, `RuleSetDocumentReader.cs`
- Test: `ExpressionReaderTests.cs`, `RuleSetDocumentReaderTests.cs`

**Interfaces:**
- Produces:
  - `interface IExpressionReader { ExpressionRead Read(JsonElement expression, string location); }`
  - `sealed record ExpressionRead(NodeDefinition Root, IReadOnlyList<ValidationError> Errors)`
  - `internal sealed record RuleSetDocument(string? Id, int? Version, string? Description, EvaluationMode Mode, NodeDefinition? Expression)`
  - `internal static RuleSetDocument? RuleSetDocumentReader.Read(ReadOnlyMemory<byte> utf8, IExpressionReader reader, List<ValidationError> errors)`
- `JsonElement` values kept in definitions are clones, so they outlive the parsed document.

- [ ] **Step 1: Write the failing tests**
  - The §5.1 sample reads with no errors and the expected values.
  - Expression format errors (theory, each with its location): node not an object; `kind` missing, unknown, wrong-cased or not a string; `order` not a whole number; `rule` missing or not a string; `children` missing or not an array; unknown and repeated fields (D2).
  - `Reading_continues_after_an_error`: three bad sibling nodes give three errors.
  - Header errors (D5): each bad field; several together are all reported.
  - Review Focus 4: empty input, invalid JSON, an array root, comments and trailing commas each give one error; a byte order mark is accepted. A JSON syntax error reports its line and position.
  - A document nested beyond the parser limit gives an error and no exception.
- [ ] **Step 2:** Add shells and run. Expected: FAIL.
- [ ] **Step 3:** Implement per D1. Set the parser's `MaxDepth` to 256, enough for `MaxDepth` 100 (two JSON levels per node).
- [ ] **Step 4:** Run. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(infrastructure): add rule-set JSON reader`

### Task 4: Loading, versions and startup

**Files:**
- Create: `src/RulesEngine.Application/IRuleSetProvider.cs`
- Create in `src/RulesEngine.Infrastructure/`: `RuleSetFileError.cs`, `RuleSetSnapshot.cs`, `RuleSetLoader.cs`, `RuleSetStore.cs`, `RuleSetLoadException.cs`, `RuleSetStartupService.cs`
- Create: `src/RulesEngine.Api/rulesets/loan-eligibility.v3.json` (the §5.1 sample), `src/RulesEngine.Api/appsettings.json` (§5.4)
- Modify: `Program.cs`, `RuleSetServiceCollectionExtensions.cs`, `Directory.Packages.props`, `RulesEngine.Api.Tests.csproj`
- Test: `RuleSetLoaderTests.cs`; `tests/RulesEngine.Api.Tests/StartupTests.cs`

**Interfaces:**
- Produces:
  - `interface IRuleSetProvider { IReadOnlyList<RuleSet> RuleSets { get; } bool TryGet(string id, int? version, [NotNullWhen(true)] out RuleSet? ruleSet); }`; `RuleSets` is sorted by id, then version.
  - `sealed record RuleSetFileError(string File, string Location, string Message)`
  - `sealed class RuleSetLoadException : Exception { IReadOnlyList<RuleSetFileError> Errors }`; its message lists every file and error.
  - `RuleSetStartupService : IHostedLifecycleService` loads in `StartingAsync`, so a failure stops startup before requests are accepted.

- [ ] **Step 1: Write the failing tests**
  - A folder with versions 1 and 3 of one id and one other rule set: `TryGet(id, null)` returns 3, `TryGet(id, 1)` returns 1, an unknown id or version returns false, ids are case-sensitive.
  - A duplicate `(id, version)` gives an error naming both files.
  - Errors from two bad files are all reported, each with its file name.
  - D3: a missing folder and an empty folder fail.
  - Review Focus 5: `loan.json.tmp`, `loan.json~`, `notes.txt` and a subfolder with bad JSON are ignored.
  - Review Focus 4: a locked file is reported as a file error, not thrown.
  - `StartupTests` with `WebApplicationFactory<Program>`: the shipped rule set starts and is provided as version 3; an unknown rule id, and a duplicate sibling `order`, each stop startup, and the captured log holds the file name and the error; a relative path resolves against the content root.
- [ ] **Step 2:** Add shells and run. Expected: FAIL.
- [ ] **Step 3:** Implement. Log each file error at `Critical` before throwing. Make sure `rulesets/` is copied to the build and publish output.
- [ ] **Step 4:** Run `dotnet build` and `dotnet test`. Expected: PASS. Start the Api and confirm it starts.
- [ ] **Step 5:** Commit: `feat: load rule sets at startup`

### Task 5: Hot reload

**Files:**
- Create: `src/RulesEngine.Infrastructure/RuleSetWatcher.cs`, `RuleSetMetrics.cs`
- Modify: `RuleSetStore.cs`, `RuleSetServiceCollectionExtensions.cs`
- Test: `HotReloadTests.cs`

**Interfaces:**
- Consumes: `RuleSetLoader`, `RuleSetStore`.
- Produces: a hosted `RuleSetWatcher`; counter `rules.ruleset.reload.failures` on meter `RulesEngine`, created through `IMeterFactory`.

- [ ] **Step 1: Write the failing tests.** Use a real temporary folder and a started host. Wait by polling with a 5 s limit, never with a fixed sleep. Count the metric with a `MeterListener` limited to this host's meter.
  - A valid edit applies within 5 s; adding a new version makes it the highest.
  - An invalid edit keeps the previous version, adds to the counter and logs an error naming the file.
  - One bad file blocks a good change in another file (whole snapshot).
  - A rule set obtained before a reload is unchanged after it.
  - Deleting every file keeps the previous snapshot (D3).
  - Review Focus 1: a file held open with `FileShare.None`, and a half-written file, keep the previous snapshot; the finished file then loads.
  - Review Focus 2: with a loader that blocks, a change made during a reload triggers another reload.
  - Review Focus 3: bad edit, then fix, applies the fix.
  - Several writes within 500 ms cause one reload.
  - An unexpected exception during a reload counts as a failure and later changes still reload.
  - Stopping the host stops the watcher; later changes are not loaded.
- [ ] **Step 2:** Add shells and run. Expected: FAIL.
- [ ] **Step 3:** Implement. Register the next change token before loading, run one reload at a time, and swap a single `volatile` snapshot reference.
- [ ] **Step 4:** Run `dotnet build`, then `dotnet test --collect:"XPlat Code Coverage"`. Expected: 0 warnings, all pass, coverage at least 90% on Domain and Rules. Run `HotReloadTests` 10 times in a row with no failure.
- [ ] **Step 5:** Commit: `feat(infrastructure): add hot reload with last known good snapshot`

After Task 5, summarise the changes and stop for review (§0).

## Amendment after review: backup check (approved by the user)

The spec's watcher (`PhysicalFileProvider`/`IChangeToken`) is kept. In addition, every 2 s the service compares the name, link target, size and write time of each rule-set file with what it last loaded. A difference goes through the same debounce and reload. This covers a deleted and recreated folder, Kubernetes ConfigMap link swaps and slow polling. A late notification for files already loaded is ignored, unless the last load could not read a file.

The ConfigMap tests need symbolic links. They are skipped where the machine cannot create them.
