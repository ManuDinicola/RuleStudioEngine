# M2 — Rules and Registry Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Writing one `[Rule]` class makes a rule available. Its context and parameters are bound from JSON, and the four sample rules reproduce the §6.2 trace.

**Architecture:** `Domain` holds the rule contract. `Application` holds the ports and the `IRuleInvoker` implementation. `Infrastructure` scans the rules assembly, compiles one delegate per rule and binds JSON with System.Text.Json. `Rules` references only `Domain`.

**Tech Stack:** .NET 10, C# 14, System.Text.Json, DataAnnotations, expression trees, xunit.v3.

**Spec:** "SPEC — Business Rules Engine Microservice (.NET 10)", Draft v1, 2026-11-27. It was pasted into the chat and is not in the repo. Section numbers refer to it.

## Global Constraints

- The M1 plan's Global Constraints still apply (warnings as errors, no new NuGet packages, `sealed`, one public type per file, XML docs on Domain and Application, no static mutable state).
- Test packages stay as pinned: `xunit.v3` 3.2.2, `xunit.runner.visualstudio` 3.1.5.
- Context JSON: camelCase, case-insensitive, unknown fields ignored (§3.3).
- Missing `required` members or wrong types are errors found before any rule runs, listing every field and the rule ids that need it.
- Each distinct `TInput` is bound once per evaluation.
- Parameters are bound and validated with DataAnnotations when loaded, never during evaluation.
- Rules are DI singletons. Invokers are compiled once. No reflection on the evaluation path (§3.4).
- Scan errors stop startup: duplicate id, `[Rule]` without `IRule<,>`, `IRule<,>` without `[Rule]`.
- Rules are stateless. No `DateTime.Now`, `Random` or static mutable state.

## Decisions to confirm before execution

- **D1, DI in Infrastructure.** Registering rules needs DI types that a plain class library does not have. **Proposed:** add `<FrameworkReference Include="Microsoft.AspNetCore.App" />` to `Infrastructure`. It adds no NuGet package, and M3 file watching and options can use it too. Alternative: add `Microsoft.Extensions.DependencyInjection.Abstractions`.
- **D2, test project.** §9 has no place for Infrastructure tests. **Proposed:** add `tests/RulesEngine.Infrastructure.Tests`. Alternative: put them in `Api.Tests`.
- **D3, unknown parameter fields.** The spec only says that unknown *context* fields are ignored. **Proposed:** an unknown *parameter* field is an error, so a typo fails at load (§1 "fail fast").
- **D4, unwanted parameters.** For a rule with `NoParameters`: **proposed:** absent, `null` or `{}` is accepted; anything else is an error.
- **D5, country codes.** For `Countries`: **proposed:** check that each entry is two ASCII letters. `XX` would pass. Alternative: embed the official ISO 3166-1 list and keep it up to date.
- **D6, git.** **Proposed:** branch `m2-rules-registry`, commit this plan and then each task.

## Design choices made by this plan

- `IParameterBinder` is a port in addition to those in §9, because M3 validation in `Application` needs to bind parameters.
- `IContextBinder` takes a `JsonElement`. Only `Domain` is barred from System.Text.Json.
- System.Text.Json stops at the first error. The context binder therefore walks the JSON against `JsonTypeInfo` metadata to collect all errors, then deserializes.
- All rules in an expression that share a `TInput` are listed as needing each of its fields. Errors with the same field path from different input types are merged.
- A `null` element inside a context list is an error.
- The scan receives the assembly from the composition root, because `Infrastructure` cannot reference `Rules`. All scan errors are reported together. Ids compare ordinally.
- The scan also rejects blank ids, open generic rule classes and a class with more than one `IRule<,>`. Abstract classes without `[Rule]` are ignored.
- `loan.has-guarantor` and `applicant.is-blacklisted` give no reason (§6.2).
- The `EvaluateDecision` use case, expression validation and rule-set files are not part of M2.

## Review Focus

1. A non-nullable context member is sent as `null` (`"countryCode": null`): a binding error, not a crash inside a rule. (Task 4)
2. A number is sent as a string, a fraction or out of range (`"34"`, `34.5`, `1e99` for `age`): a binding error. (Task 4)
3. A binding error never repeats a value from the context (§7, §8). (Task 4)
4. The same field is sent twice with different casing (`age`, `Age`): an error, not a silent choice. (Task 4)
5. The context is not an object (array, string, number, `null`): one error at the root. (Task 4)

---

### Task 1: Deferred M1 hardening

**Files:**
- Modify: `src/RulesEngine.Domain/RulesEngine.Domain.csproj`, `src/RulesEngine.Application/RulesEngine.Application.csproj`, `GroupNode.cs`, `RuleNode.cs`
- Test: `GroupNodeTests.cs`, `tests/RulesEngine.ArchitectureTests/DependencyTests.cs`

- [ ] **Step 1:** Write failing tests: `Null_child_is_rejected` (`Assert.Throws<ArgumentException>`), `Rule_node_rejects_null_id_and_parameters` (`Assert.ThrowsAny<ArgumentException>` for each).
- [ ] **Step 2:** Run `dotnet test tests/RulesEngine.Domain.Tests`. Expected: both FAIL.
- [ ] **Step 3:** Add the guards. Keep the `RuleNode` positional signature.
- [ ] **Step 4:** Add `System.IO`, `System.Net`, `System.Data` to the Domain forbidden list. Prove it fails with a temporary type that uses `System.IO.File`, then delete the type.
- [ ] **Step 5:** Set `GenerateDocumentationFile` to `true` in both csproj files. Prove that an undocumented public type fails the build, then delete it.
- [ ] **Step 6:** Run `dotnet build` and `dotnet test`. Expected: 0 warnings, all pass.
- [ ] **Step 7:** Commit: `chore(domain): harden guards and enforce docs and no-I/O rules`

### Task 2: Contract and the four sample rules

**Files:**
- Create in `src/RulesEngine.Domain/`: `IRule.cs`, `RuleAttribute.cs`, `NoParameters.cs`
- Create in `src/RulesEngine.Rules/`: `LoanApplication.cs`, `Applicant.cs`, `MinimumAgeParameters.cs`, `CountryInParameters.cs`, `CountryCodesAttribute.cs`, `MinimumAgeRule.cs`, `CountryInRule.cs`, `HasGuarantorRule.cs`, `IsBlacklistedRule.cs`
- Test: one file per rule in `tests/RulesEngine.Rules.Tests/`, plus `ParameterValidationTests.cs`; `ArchitectureTests`

**Interfaces:**
- Produces: the §3.1 contract and the §3.2 records and rule, verbatim.
- Produces: `CountryInParameters { required IReadOnlyList<string> Countries }`, marked `[Required, MinLength(1), CountryCodes]`.
- Produces: ids and parameter types exactly as in the §3.6 table.

- [ ] **Step 1: Write the failing tests**
  - `minimum-age` with `MinimumAge = 18`: age 18 and 19 are satisfied with a null reason; 17 gives `NotSatisfied("Age 17 is below 18")`.
  - `country-in` with `[BE, LU, NL]`: `BE` and `be` are satisfied; `FR` gives `NotSatisfied("FR is not in [BE, LU, NL]")`; an empty code is not satisfied. A list of one entry works.
  - `has-guarantor`: true is satisfied, false is not; both reasons are null.
  - `is-blacklisted`: true is satisfied, false is not; both reasons are null.
  - Validation through `Validator.TryValidateObject(..., validateAllProperties: true)`: `MinimumAge` 0 and 150 are valid, -1 and 151 invalid. `Countries` `[]`, `["BEL"]`, `["B1"]`, `[""]`, `["ÉÉ"]` and a list holding `null` are invalid; `["be"]` is valid.
  - Architecture: `Every_rule_is_sealed_and_has_the_rule_attribute`. Assert that exactly 4 rules are found, so the test cannot pass on an empty set. `Rules_reference_only_domain` is already covered by the reference theory.
- [ ] **Step 2:** Add the contract and empty rule shells. Run `dotnet test`. Expected: the new behaviour tests FAIL.
- [ ] **Step 3:** Implement the rules and `CountryCodesAttribute`.
- [ ] **Step 4:** Run `dotnet test`. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(rules): add rule contract and sample rules`

### Task 3: Registry, scan and compiled invokers

**Files:**
- Create in `src/RulesEngine.Application/`: `IRuleRegistry.cs`, `RuleDescriptor.cs`, `RuleInvocation.cs`
- Create in `src/RulesEngine.Infrastructure/`: `RuleRegistry.cs`, `RuleScanner.cs`, `RuleRegistrationException.cs`, `RuleServiceCollectionExtensions.cs`
- Modify: `RulesEngine.Infrastructure.csproj` (D1), `src/RulesEngine.Api/Program.cs`, `RulesEngine.slnx`
- Test: `tests/RulesEngine.Infrastructure.Tests/` (D2): `RuleScannerTests.cs`, `RuleRegistrationTests.cs`, `FakeRules/`

**Interfaces:**
- Produces:
  - `delegate ValueTask<RuleOutcome> RuleInvocation(object input, object parameters, CancellationToken ct);`
  - `sealed record RuleDescriptor(string Id, string Description, Type RuleType, Type InputType, Type ParametersType, RuleInvocation InvokeAsync)`
  - `interface IRuleRegistry { IReadOnlyList<RuleDescriptor> Rules { get; } bool TryGet(string id, [NotNullWhen(true)] out RuleDescriptor? rule); }`, with `Rules` sorted by id.
  - `IServiceCollection AddRules(this IServiceCollection services, IEnumerable<Type> candidateTypes)` and an `Assembly` overload.
  - `sealed class RuleRegistrationException : Exception { IReadOnlyList<string> Errors }`, thrown by `AddRules`.

- [ ] **Step 1: Write the failing tests.** Pass fake types explicitly, so that invalid fakes do not affect other tests.
  - Each error case (duplicate id, `[Rule]` without `IRule<,>`, `IRule<,>` without `[Rule]`, blank id, open generic, two `IRule<,>`) throws, and `Errors` names the type.
  - `All_scan_errors_are_reported_together`: three bad types give three errors.
  - Non-rule classes and abstract classes without the attribute are ignored.
  - A rule with a constructor dependency (`TimeProvider`) is resolved and invoked.
  - `Rules_are_singletons`: two invocations reach the same instance.
  - The invocation passes input, parameters and token through, and returns the outcome.
  - The real `Rules` assembly yields exactly the four ids of §3.6.
- [ ] **Step 2:** Add shells and run `dotnet test tests/RulesEngine.Infrastructure.Tests`. Expected: FAIL.
- [ ] **Step 3:** Implement. Compile each invoker with `Expression.Lambda(...).Compile()`, closing over the singleton resolved when the registry is built.
- [ ] **Step 4:** In `Program.cs`, call `AddRules(typeof(MinimumAgeRule).Assembly)` and resolve `IRuleRegistry` before `app.Run()`, so a missing dependency stops startup. Add a test that a rule with an unregistered dependency makes that resolution throw.
- [ ] **Step 5:** Run `dotnet build` and `dotnet test`. Expected: PASS. Start the Api, confirm that it starts without errors, then stop it.
- [ ] **Step 6:** Commit: `feat(infrastructure): add rule registry with assembly scan`

### Task 4: Context binding

**Files:**
- Create in `src/RulesEngine.Application/`: `IContextBinder.cs`, `InputRequirement.cs`, `ContextBinding.cs`, `ContextError.cs`
- Create: `src/RulesEngine.Infrastructure/JsonContextBinder.cs`
- Test: `ContextBinderTests.cs`

**Interfaces:**
- Produces:
  - `sealed record InputRequirement(Type InputType, IReadOnlyList<string> RuleIds)`
  - `sealed record ContextError(string Field, string Message, IReadOnlyList<string> RuleIds)`. `Field` is a camelCase path such as `applicant.age` or `items[0].name`, and `""` for the root.
  - `sealed record ContextBinding(IReadOnlyDictionary<Type, object> Inputs, IReadOnlyList<ContextError> Errors)`. `Inputs` is empty whenever `Errors` is not.
  - `interface IContextBinder { ContextBinding Bind(JsonElement context, IReadOnlyList<InputRequirement> requirements); }`

- [ ] **Step 1: Write the failing tests**
  - The §6.1 context binds to `LoanApplication` with age 34, `FR`, 25000, guarantor true.
  - Names are case-insensitive, unknown fields are ignored, and a missing optional `hasGuarantor` gives false.
  - A context without `applicant.age` gives one error: field `applicant.age`, rule ids including `applicant.minimum-age`.
  - `All_errors_are_reported_together`: missing `amount`, missing `applicant.age` and a numeric `countryCode` give three errors.
  - A missing `applicant` is reported once, as `applicant`.
  - Review Focus 1, 2, 4 and 5, each as a theory with the exact field path expected.
  - Review Focus 3: a context holding `"SECRET-VALUE"` in a wrong-typed field produces no error whose `Message` or `Field` contains it.
  - Nested lists of objects report indexed paths; a `null` list element is an error.
  - Two requirements with different input types that share a missing field give one error with both rule id lists.
  - The same input type listed twice is bound to a single instance.
- [ ] **Step 2:** Add a shell and run the tests. Expected: FAIL.
- [ ] **Step 3:** Implement the walk described under Design choices. Options: camelCase, case-insensitive, `NumberHandling.Strict`, `RespectNullableAnnotations`, `RespectRequiredConstructorParameters`, unmapped members skipped. Never copy a `JsonException` message into an error.
- [ ] **Step 4:** Run the tests. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(infrastructure): add context binding with full error list`

### Task 5: Parameter binding and end-to-end evaluation

**Files:**
- Create in `src/RulesEngine.Application/`: `IParameterBinder.cs`, `ParameterBinding.cs`, `BoundRuleInvoker.cs`
- Create: `src/RulesEngine.Infrastructure/JsonParameterBinder.cs`
- Modify: `RuleServiceCollectionExtensions.cs` (register both binders as singletons)
- Test: `ParameterBinderTests.cs`, `SampleRuleSetTests.cs`

**Interfaces:**
- Consumes: `RuleDescriptor`, `IRuleRegistry`, `ContextBinding` and `ExpressionEvaluator`.
- Produces:
  - `sealed record ParameterBinding(object? Value, IReadOnlyList<string> Errors)`. `Value` is null exactly when `Errors` is not empty.
  - `interface IParameterBinder { ParameterBinding Bind(RuleDescriptor rule, JsonElement? parameters); }`
  - `sealed class BoundRuleInvoker(IRuleRegistry registry, IReadOnlyDictionary<Type, object> inputs) : IRuleInvoker`

- [ ] **Step 1: Write the failing tests**
  - `{ "minimumAge": 18 }` binds.
  - Errors: parameters absent or `null` for `minimum-age`; `{}` (names `minimumAge`); 151 (range); `"18"` (type); `countries: []`; a non-object.
  - `Missing_and_invalid_parameter_errors_are_all_reported`, using a fake parameter type with two bad properties.
  - D3: `{ "minimumAge": 18, "minimumAg": 1 }` is an error that names `minimumAg`.
  - D4: for `loan.has-guarantor`, absent, `null` and `{}` bind to `NoParameters`; `{ "x": 1 }` and `5` are errors.
  - `Sample_rule_set_reproduces_the_spec_trace`: bind the §5.1 parameters and the §6.1 context, build the §4.2 tree, evaluate in `ShortCircuit` mode with the real rules, and assert `Decision` is true and the trace equals all seven §6.2 entries.
  - `Invalid_context_invokes_no_rule`: errors are returned and a spy rule's count stays 0.
- [ ] **Step 2:** Add shells and run the tests. Expected: FAIL.
- [ ] **Step 3:** Implement. Parameter binding reuses the Task 4 JSON walk, extracted to an `internal` class, with unmapped members disallowed (D3), then runs `Validator.TryValidateObject` with `validateAllProperties: true`. DataAnnotations checks top-level properties only; say so in the XML doc.
- [ ] **Step 4:** Run `dotnet build`, then `dotnet test --collect:"XPlat Code Coverage"`. Expected: 0 warnings, all pass, line coverage at least 90% on Domain and on Rules.
- [ ] **Step 5:** Commit: `feat: add parameter binding and bound rule invoker`

After Task 5, summarise the changes and stop for review (§0).
