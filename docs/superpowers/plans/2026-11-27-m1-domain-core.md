# M1 — Domain Core Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The solution skeleton and a tested, dependency-free evaluator for AND / OR / XOR / NOT expression trees with ordering, short-circuit and trace.

**Architecture:** Ports and adapters (spec §9). The evaluator walks an immutable `Node` tree and calls rules through a Domain port, `IRuleInvoker`, so it knows nothing about DI, input binding or JSON. M2 implements that port with the compiled invokers.

**Tech Stack:** .NET 10, C# 14, xunit.v3, NetArchTest.Rules, coverlet.collector.

**Spec:** "SPEC — Business Rules Engine Microservice (.NET 10)", Draft v1, 2026-11-27. It was pasted into the chat and is not in the repo yet. Section numbers below refer to it.

## Global Constraints

- `net10.0`, `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors`, `AnalysisLevel` `latest-recommended`; central package management.
- Only the packages in §10, plus whatever Decision D1 approves. Use the latest stable versions.
- `RulesEngine.Domain` references nothing (BCL only): no `Microsoft.AspNetCore.*`, no `System.Text.Json`.
- `sealed` by default; records for data; file-scoped namespaces; one public type per file.
- `CancellationToken` on every async method; no static mutable state.
- XML doc comments on every public type of Domain and Application.
- No database, no `HttpClient`, no outbound calls.
- Done means `dotnet build` and `dotnet test` are both green.

## Decisions to confirm before execution

- **D1, test packages (blocks Task 1).** `coverlet.collector` is a VSTest collector. Running `xunit.v3` under VSTest needs `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio`, which §10 does not list. **Proposed:** add those two. Alternative: use Microsoft Testing Platform and replace `coverlet.collector` with another coverage package.
- **D2, skipped subtrees.** When a skipped node is a group, **proposed:** the group and every descendant each get a `Skipped` trace entry. Alternative: only the group gets one.
- **D3, validation timing.** §11.1 lists the §4.5 validation tests under "Engine", but §12 puts validation in M3. **Proposed:** follow §12. In M1, `GroupNode` only guards its own invariants (child count, unique sibling order) by throwing.
- **D4, git.** The folder is not a repository. **Proposed:** `git init`, work on branch `m1-domain-core`, commit after each task. Without approval, skip every commit step.

**Later milestone, no effect on M1:** M5 requires a BenchmarkDotNet run, but §10 does not allow the `BenchmarkDotNet` package and §9 has no benchmark project. This needs an answer before M5.

## Design choices made by this plan

- `global.json` pins the .NET 10 SDK (`10.0.100`, `rollForward: latestFeature`), because an 11.0 SDK is also installed and would otherwise be used.
- The root node has `Order` 0. Its value is ignored and its path is `/`.
- `GroupNode` sorts its children when constructed, so "stored already sorted" (§4.6) holds for every instance.
- The evaluator always builds the trace. M4 decides whether to return it (`includeTrace`).
- The `IRule<,>` contract, `RuleAttribute`, `NoParameters` and the "every rule is sealed and has `[Rule]`" architecture test belong to M2 (§12). `RuleOutcome` is created now because the evaluator needs it.
- `Application`, `Rules` and `Infrastructure` are empty in M1. `Api` has a `Program.cs` that only builds and runs the host. `Rules.Tests` and `Api.Tests` have no tests yet.

## File Structure

```text
global.json, RulesEngine.slnx, Directory.Build.props, Directory.Packages.props, .editorconfig, .gitignore
src/RulesEngine.{Domain,Application,Rules,Infrastructure,Api}/
src/RulesEngine.Domain/
  Node.cs, RuleNode.cs, GroupNode.cs, LogicalOperator.cs, RuleSet.cs, EvaluationMode.cs
  RuleOutcome.cs, IRuleInvoker.cs, ExpressionEvaluator.cs
  EvaluationResult.cs, TraceEntry.cs, TraceResult.cs, RuleFailedException.cs
tests/RulesEngine.{Domain,Rules,Api}.Tests/, tests/RulesEngine.ArchitectureTests/
tests/RulesEngine.Domain.Tests/
  SpyRuleInvoker.cs, Tree.cs, GroupNodeTests.cs, OperatorTests.cs
  OrderingAndTraceTests.cs, ShortCircuitTests.cs, FailureTests.cs
```

## Review Focus

1. The request is cancelled during evaluation: `OperationCanceledException` propagates, it is not reported as a rule failure, and no later rule runs. (Task 4)
2. A nested rule throws: the caller gets its rule id and path, and no decision. (Task 4)
3. Orders are unsorted, negative or of different digit counts (`100`, `9`, `-5`): they run in numeric order. (Task 3)
4. The same rule id appears twice with different parameters: each node is invoked with its own parameters. (Task 3)
5. The whole expression is a single rule: the decision is its outcome and the trace has one entry at `/`. (Task 3)

---

### Task 1: Solution skeleton and architecture tests

**Files:**
- Create: the root files, the five `src` projects and the four test projects listed above
- Test: `tests/RulesEngine.ArchitectureTests/DependencyTests.cs`

**Interfaces:**
- Produces: project references exactly as in the §9 table; `RulesEngine.slnx` containing all nine projects.

- [ ] **Step 1:** Create `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig` (disable CA1707 under `tests/` only), `.gitignore` (`dotnet new gitignore`), the solution and the projects. Add no `ProjectReference` between `src` projects yet.
- [ ] **Step 2: Write the failing test.** Read each `src/*.csproj` as XML. Compiled metadata drops unused references, so it cannot be used for this check.

```csharp
[Theory]
[InlineData("RulesEngine.Domain", "")]
[InlineData("RulesEngine.Application", "RulesEngine.Domain")]
[InlineData("RulesEngine.Rules", "RulesEngine.Domain")]
[InlineData("RulesEngine.Infrastructure", "RulesEngine.Application,RulesEngine.Domain")]
[InlineData("RulesEngine.Api", "RulesEngine.Application,RulesEngine.Infrastructure,RulesEngine.Rules")]
public void Project_references_match_the_spec(string project, string expected)
// Assert.Equal(expected split on ',' and sorted, actual ProjectReference names sorted)
```

Also add these two NetArchTest tests, each asserting `result.IsSuccessful`:
- `Domain_does_not_depend_on_forbidden_namespaces`: `Microsoft.AspNetCore`, `System.Text.Json`, and the four other `RulesEngine.*` namespaces.
- `Rules_do_not_depend_on_io_namespaces`: `System.Net.Http`, `System.Data`, `Microsoft.EntityFrameworkCore`, `Dapper`.

Both are guards that pass while the assemblies are empty. Prove each one can fail by adding a temporary violating type, then delete it.

Add `Domain_has_no_package_references`: the Domain csproj has no `PackageReference` or `FrameworkReference`.

- [ ] **Step 3:** Run `dotnet test`. Expected: the reference theory FAILS for every project except Domain.
- [ ] **Step 4:** Add the `ProjectReference` entries.
- [ ] **Step 5:** Run `dotnet build` and `dotnet test`. Expected: 0 warnings, all tests pass.
- [ ] **Step 6:** Commit: `chore: add solution skeleton and architecture tests`

### Task 2: Expression model

**Files:**
- Create: `Node.cs`, `RuleNode.cs`, `GroupNode.cs`, `LogicalOperator.cs`, `RuleSet.cs`, `EvaluationMode.cs` in `src/RulesEngine.Domain/`
- Test: `tests/RulesEngine.Domain.Tests/GroupNodeTests.cs`, `Tree.cs`

**Interfaces:**
- Produces: the §4.6 records. `GroupNode(int Order, LogicalOperator Operator, IReadOnlyList<Node> Children)` has get-only `Operator` and `Children`, so `with` cannot bypass the guards. `Children` is a read-only copy, sorted by `Order`.
- Produces (test helper): `Tree.Rule(int order, string id, object? parameters = null)`, plus `Tree.And/Or/Xor/Not(int order, params Node[] children)`. The root passes order 0.

- [ ] **Step 1: Write the failing tests**
  - `Children_are_stored_sorted_by_order`: orders `100, 9, -5` give `[-5, 9, 100]`.
  - `Changing_the_source_list_does_not_change_the_node`: mutate the input list, then assert `Children` is unchanged.
  - `Wrong_child_count_is_rejected` (theory): `And`, `Or`, `Xor` with 0 or 1 children, and `Not` with 0 or 2, each give `Assert.Throws<ArgumentException>`.
  - `Duplicate_sibling_order_is_rejected`: `And` with orders `10, 10` throws `ArgumentException`.
- [ ] **Step 2:** Run `dotnet test tests/RulesEngine.Domain.Tests`. Expected: FAIL, types not defined. Add empty shells if needed, so the assertions also fail for the right reason.
- [ ] **Step 3:** Implement the records, with XML docs.
- [ ] **Step 4:** Run the same command. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(domain): add expression model`

### Task 3: Evaluator, `Full` mode: operators, ordering, trace

**Files:**
- Create: `RuleOutcome.cs`, `IRuleInvoker.cs`, `ExpressionEvaluator.cs`, `EvaluationResult.cs`, `TraceEntry.cs`, `TraceResult.cs`
- Test: `SpyRuleInvoker.cs`, `OperatorTests.cs`, `OrderingAndTraceTests.cs`

**Interfaces:**
- Consumes: the Task 2 types.
- Produces:
  - `RuleOutcome` exactly as in §3.1.
  - `interface IRuleInvoker { ValueTask<RuleOutcome> InvokeAsync(RuleNode rule, CancellationToken ct); }`
  - `sealed class ExpressionEvaluator { ValueTask<EvaluationResult> EvaluateAsync(Node root, EvaluationMode mode, IRuleInvoker invoker, CancellationToken ct); }`
  - `sealed record EvaluationResult(bool Decision, IReadOnlyList<TraceEntry> Trace)`
  - `sealed record TraceEntry(string Path, string Node, TraceResult Result, string? Reason = null)`
  - `enum TraceResult { Satisfied, NotSatisfied, Skipped }`
  - `TraceEntry.Node` is `and`, `or`, `xor`, `not` or the rule id. `Reason` is set on rule entries only.
- Produces (test helper): `SpyRuleInvoker(params string[] satisfiedIds)` records `Invoked` (a list of `RuleNode`). It accepts an optional `Func<RuleNode, RuleOutcome>` for reasons and exceptions.

- [ ] **Step 1: Write the failing tests**, all in `Full` mode.
  - `Operator_truth_table` (theory): every 2-input row for `and`, `or`, `xor`; both rows for `not`.
  - `Xor_with_three_children_is_true_only_when_exactly_one_is_true`: all 8 rows, including `(T,T,F)` false, `(F,T,F)` true and `(T,T,T)` false.
  - `Siblings_run_in_numeric_order`: orders `100, 9, -5` invoke `-5, 9, 100`, with paths `/-5`, `/9`, `/100`.
  - `Trace_matches_the_spec_example`: build the §4.2 tree with only `loan.has-guarantor` satisfied among its leaf alternatives, and `applicant.minimum-age` satisfied. Assert `Decision` is true and the entries equal the seven entries of §6.2, in order, including the reason `FR is not in [BE, LU, NL]` on `/20/10` and no reason elsewhere.
  - `Single_rule_root_has_one_entry_at_slash`.
  - `Repeated_rule_id_is_invoked_with_each_nodes_parameters`: assert the two `Invoked[i].Parameters` values in order.
- [ ] **Step 2:** Run `dotnet test tests/RulesEngine.Domain.Tests`. Expected: FAIL.
- [ ] **Step 3:** Implement a recursive depth-first walk. Each group's entry comes before its children in the list (§6.2), so reserve its slot and fill it once the result is known. The evaluator holds no per-call state in fields.
- [ ] **Step 4:** Run the same command. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(domain): add expression evaluator with trace`

### Task 4: Short-circuit, failures, cancellation

**Files:**
- Create: `RuleFailedException.cs`
- Modify: `ExpressionEvaluator.cs`
- Test: `ShortCircuitTests.cs`, `FailureTests.cs`

**Interfaces:**
- Consumes: the Task 3 types.
- Produces: `sealed class RuleFailedException : Exception` with `string RuleId`, `string Path` and the original exception as `InnerException`. Its message contains neither context values nor the inner message.

- [ ] **Step 1: Write the failing tests**
  - `And_stops_at_first_false`: `Invoked` ids are `["a"]`; `b` is `Skipped`.
  - `Or_stops_at_first_true`: same shape.
  - `Xor_stops_at_second_true`: with `(T,T,F)`, `Invoked` is `["a","b"]`, `c` is `Skipped` and the decision is false.
  - `Xor_does_not_stop_before_a_second_true`: with `(T,F,F)`, all three are invoked.
  - `Every_node_in_a_skipped_subtree_is_traced_as_skipped` (D2): assert the exact paths and `Skipped` results of a nested group.
  - `Full_and_short_circuit_give_the_same_decision`: for every true/false assignment of leaves `a`–`d` in `and(a, or(b, xor(c, not(d))))`, and in `xor(or(a,b), and(c,d), not(a))`, assert equal decisions.
  - `Full_mode_skips_nothing`.
  - `Throwing_rule_reports_rule_id_and_path`: `Assert.ThrowsAsync<RuleFailedException>` for a rule at `/20/10`; assert `RuleId`, `Path`, that `InnerException` is the same instance, and that the message lacks the inner message.
  - `Cancellation_propagates_and_stops_evaluation`: the first rule cancels the token source; expect `OperationCanceledException`, and only that rule in `Invoked`.
  - `Already_cancelled_token_invokes_nothing`.
  - `Rule_cancelling_on_its_own_is_a_rule_failure`: a rule throws `OperationCanceledException` while the token is not cancelled; expect `RuleFailedException`.
- [ ] **Step 2:** Run `dotnet test tests/RulesEngine.Domain.Tests`. Expected: the new tests FAIL. The equivalence, `Full` and "does not stop early" guards may already pass.
- [ ] **Step 3:** Implement. Call `ct.ThrowIfCancellationRequested()` before each invocation. Wrap any rule exception except an `OperationCanceledException` raised while `ct.IsCancellationRequested`.
- [ ] **Step 4:** Run `dotnet build`, then `dotnet test --collect:"XPlat Code Coverage"` (if D1 takes the proposal). Expected: 0 warnings, all tests pass, Domain line coverage of at least 90%.
- [ ] **Step 5:** Commit: `feat(domain): add short-circuit, rule failure and cancellation handling`

After Task 4, summarise the changes and stop for review (§0).
