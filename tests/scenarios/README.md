# Golden scenarios

Each `*.json` file in this folder is one test case. Add a file to add a case; no C# is needed. Every case runs in
both evaluation modes, `ShortCircuit` and `Full`, and must give the same decision in both.

| Field | Required | Meaning |
|---|---|---|
| `description` | no | What the case shows. |
| `ruleSetId` | one of these two | A rule set shipped with the service. |
| `ruleSet` | one of these two | A complete rule-set definition, in the format of section 5.1 of the spec, with the required `contextSchema`. |
| `ruleSetVersion` | no | Only with `ruleSetId`; the highest version when left out. |
| `context` | yes | The facts to evaluate. |
| `expectedDecision` | yes | `true` or `false`. |

An unknown field is an error, so a typo cannot silently turn a case into a different one.

Run the cases with `dotnet test tests/RulesEngine.Api.Tests --filter FullyQualifiedName~ScenarioTests`.
