# Architecture

The repository holds two applications, the **rules engine** and **Rule Studio**. They share no code: Studio calls the
engine over HTTP and the engine reads Studio's published rule sets from PostgreSQL. Each one is a hexagon (ports and
adapters): the core knows no technology, and every dependency points inwards.

```text
  driving adapters and host            core                         driven adapters
  *.Api                                *.Application -> *.Domain     *.Infrastructure
  HTTP endpoints, sign-in      --->    use cases, ports       <---   implement the ports
  Program.cs wires everything
```

In the engine, `RulesEngine.Rules` is also core: the business rules and their context classes, referencing the domain
only.

## Where things go

| Folder | Holds |
|---|---|
| `RulesEngine.Domain` | `Expressions`, `Evaluation`, `Rules` (the rule contract), `Contexts`, `RuleSets` |
| `RulesEngine.Rules` | `Contexts` (context classes), `Rules` (rules and their parameters) |
| `RulesEngine.Application` | `Ports/Driving`, `Ports/Driven`; `Evaluation` (the use case), `Validation`, `Definitions`, `Conditions`, `Contexts`, `Rules` |
| `RulesEngine.Infrastructure` | `Json`, `Registry` (finds rules and contexts), `Files` and `Postgres` (the two rule-set sources), `RuleSets` (the loaded snapshot), `Configuration` |
| `RulesEngine.Api` | `Evaluations`, `Definitions`, `Catalog`, `Auth`, `Http`, `Observability`; `rulesets` is data |
| `RuleStudio.Domain` | `RuleSets`, `Conditions`, `Graphs`, `TestCases`, `Audit` |
| `RuleStudio.Application` | `Ports`, and one folder per feature |
| `RuleStudio.Infrastructure` | `Persistence` (EF Core), `Engine` (HTTP client), and the stores per feature |
| `RuleStudio.Api` | One folder per feature, `Auth`, `Security`, `OpenApi` |

A **driven** port is what the core needs from outside, such as `IRuleSetProvider`; an adapter implements it. A
**driving** port is what outsiders ask of the core. A use case class that has one implementation, such as
`EvaluateDecision`, is called directly and needs no interface.

## Rules, and the tests that keep them

`tests/RulesEngine.ArchitectureTests` fails the build when:

- a project references another one than listed, or Studio references the engine;
- an `Application` project uses ASP.NET Core, EF Core, Npgsql, HTTP or files;
- a public interface of an `Application` project is outside `Ports`, or a type in `Ports` is not an interface;
- an `Api` file other than `Program.cs` (and Studio's database health check) uses `Infrastructure`;
- a namespace differs from its folder. `RulesEngine.Domain`, `RulesEngine.Rules` and `RuleStudio.Domain` keep one
  namespace each: rule authors import the first two, and the EF Core migrations name the types of the third.
