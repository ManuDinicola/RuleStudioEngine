# Rule Studio user guide

Rule Studio is a web app to build, test and publish the rule sets that the rules engine evaluates. This guide is for
the people who use it. Installation and settings are in the [README](../README.md#rule-studio-with-docker-compose);
the full specification is [SPEC 2](SPEC-2.md).

All names and data in the pictures are made up.

> **Use fictitious data only** in test runs, test cases and quick tests. Test cases are stored in the database.

## Contents

- [Try it](#try-it)
- [Words used here](#words-used-here)
- [Roles](#roles)
- [Rule sets](#rule-sets)
- [The editor](#the-editor)
- [Test a rule set](#test-a-rule-set)
- [Publish](#publish)
- [Version history](#version-history)
- [Import and export](#import-and-export)
- [Conditions](#conditions)
- [C# rules](#c-rules)
- [Create a context class in C#](#create-a-context-class-in-c)
- [Audit log](#audit-log)
- [When something goes wrong](#when-something-goes-wrong)
- [Not tested](#not-tested)

## Try it

With Docker, from the root of the repository:

```sh
docker compose up --build
```

Then open `http://127.0.0.1:5000`. This stack is for development only: you are signed in as the user `developer` with
the role Publisher, without a password, and four-eyes is off. It starts with no rule sets and no conditions.

## Words used here

| Word | Meaning |
|---|---|
| Context schema | The shape of the data that a rule set reads, such as a loan application |
| C# rule | A rule written by a developer. You can set its parameters, not change its logic |
| Condition | A rule that you build without code: clauses such as `applicant.age >= 18` |
| Gate | AND, OR, XOR (exactly one input is true) or NOT |
| Decision | The one node that gives the result of the rule set: TRUE or FALSE |
| Draft | The one working copy of a rule set. You can save it even when it has errors |
| Version | A published copy of a rule set. It never changes |
| Active version | The highest version that is not retired. The engine uses it when a caller names no version |

## Roles

Each role can also do everything of the roles above it.

| Role | Can |
|---|---|
| Viewer | Read everything, export a version, run test runs, test cases and quick tests. A rule set opens as a read-only diagram |
| Editor | Create, import and delete (never published) rule sets; edit, save and discard drafts; restore a version as a draft; manage test cases and conditions |
| Publisher | Publish, retire a version, archive a rule set |

Your name and role are shown at the top right.

## Rule sets

![The list of rule sets](images/rule-studio/rule-sets.png)

The first page lists the rule sets, with their active version, their draft and when they were last published. You can
search by name or id and filter by context schema.

- **New rule set** asks for an id, a name, an optional description and a context schema. The id has lowercase letters
  and digits, joined by `.` or `-`. You cannot change the id or the context schema later in Studio.
- **Delete** removes a rule set that was never published, with its draft and test cases.
- **Archive** (Publisher) retires every version of a rule set and removes it from the list. The engine then no longer
  answers for it. **This cannot be undone.**

## The editor

![The editor with a selected C# rule](images/rule-studio/editor.png)

- **Left, the palette:** gates, conditions and C# rules of the rule set's context schema. Drag an item onto the canvas,
  or select it and press Enter. The `+` button creates a condition.
- **Middle, the canvas:** draw a line from the dot on the right of a node to the dot on the left of a gate or of the
  Decision. Studio refuses lines that make no sense while you draw them: a cycle, a line into a rule or a condition, a
  second output from a node, or a second input into NOT or the Decision.
- **Run order:** the number on a line is the place of that input in its gate. To change it, select the gate and move
  the inputs up or down in the panel on the right.
- **Right, the properties** of the selected node: the parameters of a C# rule, the clauses of a condition, the operator
  and inputs of a gate. **Output connects to** connects a node without drawing, and **Delete** removes it.
- **Bottom, the tabs:**
  - **Formula:** the whole rule set as one line of text.
  - **Problems:** errors and warnings, checked again shortly after each change. Select one to go to its node. Errors
    stop a publish; warnings (an old condition version, a deprecated rule, no test cases) do not.
  - **Test run** and **Test cases:** see [below](#test-a-rule-set).
  - **JSON:** the graph as text, with [export and import](#import-and-export).

**Auto layout** arranges the nodes from left to right. **Undo** (Ctrl+Z) and **Redo** (Ctrl+Y) work on the canvas, as
do copy and paste (Ctrl+C, Ctrl+V) and the Delete key. You can also work with the keyboard only: Tab moves between
nodes, Enter opens the properties, and **Output connects to** replaces drawing a line. In a JSON text box, press
Ctrl+M to let Tab leave the box.

**Save** (Ctrl+S) stores the draft. Studio warns you before you leave a page with changes that are not saved. If
someone else saved the draft after you opened it, your save is refused. The same happens when there was no saved draft
and someone published or retired a version after you opened the editor. Use **Export my graph** to keep your work, then
**Reload** (this removes your changes from the screen). **Discard draft** removes the draft; the editor then shows the
active version, or an empty canvas. If someone else archives the rule set while you have changes that are not saved,
the editor stays open and says so; they cannot be saved, so export them.

A node keeps the version of the condition it was added with. When a newer version exists, the node says so; press
**Update** to use it.

## Test a rule set

### Test run

![A test run, with the result on each node](images/rule-studio/test-run.png)

Write a context as JSON and press **Run**. It runs the canvas as you see it, saved or not. The engine does the
evaluation. Each node shows its result (satisfied, not satisfied, skipped or error), the panel lists the reasons, and
the Decision shows TRUE or FALSE. A test run evaluates every node.

**Save as test case** keeps the context with a name and the decision you expect.

### Test cases

![The test cases of a rule set](images/rule-studio/test-cases.png)

Here you add, change and delete test cases. **Run all** runs them against the saved draft, or against a version that
you choose. Changes on the canvas that are not saved are not part of this run.

## Publish

![The publish dialog](images/rule-studio/publish.png)

Only a Publisher can publish. Write a comment of 5 characters or more. If the canvas has changes, the button says
**Save and publish**. Studio publishes only when:

1. the draft is still the one you see (otherwise reload it);
2. the graph has no errors;
3. there is at least one test case, and every test case passes (an administrator can drop the "at least one" part with
   `RuleStudio__RequireTestCasesToPublish=false`);
4. with **four-eyes** on, you are not the last person who saved the draft. Another Publisher has to publish your
   changes: **Save**, then ask them. While the canvas has changes, or there is no saved draft, **Save and publish** is
   unavailable, because saving would make you the last editor. To publish the draft that someone else saved, undo or
   discard your changes. Four-eyes is on by default in Production and off in the compose stack.

The result is the next version number. In a test with the compose stack, the engine served a new version well within
5 seconds. See also the [README](../README.md#rule-sets-from-postgresql) for what happens when the connection between
the engine and its database is lost.

## Version history

![The version history](images/rule-studio/history.png)

**Version history** (button in a rule set) lists every version. For each one you can:

- **View** it as a read-only diagram;
- **Compare** its formula with the active version or the saved draft. Condition versions, evaluation mode and layout
  are not part of a formula, so two formulas that read the same can still differ;
- **Export** it as a rule-set definition;
- **Restore** it as the draft (this replaces a saved draft, after you confirm). Publishing it gives a new number;
- **Retire** it (Publisher, with a comment). The engine stops using it. If you retire the active version, the highest
  other published version becomes active, which is the quick way to go back. If no published version is left, the
  engine no longer answers for the rule set.

![Comparing two versions](images/rule-studio/compare.png)

A version marked **Broken** is one that the engine rejects, for example because a C# rule it uses was removed. The
engine answers `503` for it; it does not use an older version instead. Studio may need up to a minute to show the mark.

## Import and export

- **JSON tab, Export** saves the canvas graph. **Import** there replaces the canvas with an exported graph or a rule-set
  definition for the same context schema. **Undo** brings the old canvas back.
- **Import** on the list of rule sets creates a new rule set with a draft from a definition. Conditions of the
  definition that the library does not have, as a condition or as a version with that content, are added to it.
- For an import in the **JSON** tab, the conditions must already be in the library with the same version and content.
- An export does not include test cases.

## Conditions

![The condition editor](images/rule-studio/condition.png)

The **Conditions** page lists the conditions and how many rule sets use each one. A condition has a name, an id, a
context schema, 1 to 20 clauses and a match: **all** clauses or **any** clause must be true. For each clause choose a
field, an operator and a value; the form offers only what fits the field. A sentence below shows how the condition
reads. The operators are listed in the [README](../README.md#conditions).

- **Quick test:** enter values and press **Run test** to see TRUE or FALSE. The other fields get example values.
- Every save makes a new version. Rule sets keep their version until someone updates the node and publishes.
- You can archive a condition only when it is not in use. An archived condition cannot be changed, and its id stays
  taken.

## C# rules

![The catalog of C# rules](images/rule-studio/code-rules.png)

A read-only list of the rules that developers wrote, with their parameters and where they are used. To add one, see
[Add a rule](../README.md#add-a-rule).

## Create a context class in C#

This section is for developers. A **context class** describes the data that a rule set reads. Studio calls it a context
schema, and cannot create one: it offers the context classes of the engine.

**1. Write the class** in `src/RulesEngine.Rules/Contexts`, one public type per file. The engine finds it there by its
`[ContextSchema]` attribute; there is nothing to register.

`InsuranceClaim.cs`

```csharp
using RulesEngine.Domain;

namespace RulesEngine.Rules;

[ContextSchema("insurance-claim", "Insurance claim")]
public sealed record InsuranceClaim
{
    public required PolicyHolder PolicyHolder { get; init; }

    public required decimal Amount { get; init; }

    public required DateOnly IncidentDate { get; init; }

    public required ClaimKind Kind { get; init; }

    public bool PoliceReport { get; init; }

    public decimal? RepairEstimate { get; init; }
}
```

`PolicyHolder.cs`: a nested record, without the attribute

```csharp
namespace RulesEngine.Rules;

public sealed record PolicyHolder
{
    public required int Age { get; init; }

    public string? Email { get; init; }
}
```

`ClaimKind.cs`

```csharp
namespace RulesEngine.Rules;

public enum ClaimKind
{
    Fire,
    Water,
    Theft,
}
```

**2. Know what each part means**

| In C# | Meaning |
|---|---|
| `[ContextSchema("insurance-claim", "Insurance claim")]` | The id that rule sets store, and the name that Studio shows. The id is unique. Only the outermost record has it |
| `required` | The JSON must have the field; without it the answer is `context-invalid` |
| no `required` | The field may be left out: a `bool` is then `false`, a nullable type is `null` |
| `?` | The field may be `null`, and a condition can use `isNull` and `isNotNull`. Without `?`, `null` is refused |
| `init` | Nothing changes the context during an evaluation |
| an enum | Its names are written in the JSON (`"Water"`), and Studio offers them as a list |

Field names become camelCase (`IncidentDate` is `incidentDate`), and any case is accepted. Extra fields are ignored.
Use `decimal` for money, `DateOnly` for a date and `DateTimeOffset` for a moment. The README has
[every supported type](../README.md#context-schemas).

Conditions can use text, numbers, booleans, dates, enums and fields of nested records. Lists and dictionaries are
allowed in the class, but only a C# rule can read them. A property without a setter (a computed one) is not part of
the schema.

**3. Build and start the engine.** If the class cannot be used, the engine does not start and says why: two classes
with the same id, a blank id or name, or a type that JSON cannot read, such as an interface.

```sh
dotnet test
dotnet run --project src/RulesEngine.Api
```

`GET /api/v1/context-schemas` then lists `insurance-claim`. With docker compose, run `docker compose up --build` again.

**4. Use it in Studio.** Within a minute (Studio keeps the list for 60 seconds), **New rule set** and **New condition**
offer *Insurance claim*. You need no C# rule: conditions such as `policyHolder.age >= 18` work at once. This context
fits the class:

```json
{ "policyHolder": { "age": 42, "email": null }, "amount": 1800.50,
  "incidentDate": "2026-03-14", "kind": "Water" }
```

**5. Optionally, write C# rules for it**: a class that implements `IRule<InsuranceClaim, ...>`, in
`src/RulesEngine.Rules/Rules`. See [Add a rule](../README.md#add-a-rule).

**Changing a context class later**

| Change | Effect |
|---|---|
| Add an optional field | Safe |
| Add a `required` field | Callers and test cases that do not send it get `context-invalid` |
| Rename or remove a field, or change its type | Published versions with conditions on it become **Broken**, and the engine answers `503` for them |
| Change the id | Every rule set with the old id becomes broken |

To rename a field safely: add the new one as optional, move callers and conditions to it, publish, retire the old
versions, and only then remove the old field.

## Audit log

![The audit log](images/rule-studio/audit.png)

Who changed what and when, newest first. You can filter by type, id, user and date. The audit log never holds the
context of a test case.

## When something goes wrong

| What you see | What to do |
|---|---|
| "Someone else saved this draft" | Export your graph if you need it, reload, and make your change again |
| "This rule set changed while you were editing" | The same: export, reload, and make your change again |
| "This rule set was archived" | Export your graph if you need it. Your changes cannot be saved |
| Escape does not close a dialog | You typed something in it. Save it, or choose **Cancel** to discard it |
| Publish refused because of test cases | Read the failed cases. Fix the rule set, or the test case if its expectation is wrong |
| Publish refused because of four-eyes | Ask another Publisher |
| The engine does not answer | Nothing is published. Try again later; if it stays, tell the administrator |
| "You are not signed in" | Press **Sign in** |
| An action is missing | Your role does not allow it |

## Not tested

These have **not** been tried; do not rely on them without your own test:

- sign-in with Microsoft Entra ID against a real tenant, including the roles;
- running behind a real proxy that ends TLS;
- a managed PostgreSQL service;
- Firefox, Safari and narrow screens. The automated browser tests use Chromium and Microsoft Edge on Windows.

## About the pictures

A script takes them from a new compose stack with made-up data. In
[tests/RuleStudio.Web.E2E](../tests/RuleStudio.Web.E2E/README.md), run `npm run screenshots`.
