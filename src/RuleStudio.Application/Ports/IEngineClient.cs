using System.Text.Json;
using System.Text.Json.Nodes;
using RuleStudio.Application.Engine;
using RuleStudio.Application.Graphs;

namespace RuleStudio.Application.Ports;

/// <summary>
/// The rules engine. Every method throws <see cref="EngineUnavailableException"/> when the engine cannot be reached
/// or answers something unexpected, and <see cref="OperationCanceledException"/> only when <c>ct</c> is cancelled.
/// Expressions may be as deep as <see cref="ExpressionBuilder.Build"/> makes them.
/// </summary>
public interface IEngineClient
{
    /// <summary>The C# rules the engine has. Cached for 60 seconds.</summary>
    Task<IReadOnlyList<EngineCodeRule>> GetCodeRulesAsync(CancellationToken ct);

    /// <summary>The context schemas the engine has. Cached for 60 seconds.</summary>
    Task<IReadOnlyList<EngineContextSchema>> GetContextSchemasAsync(CancellationToken ct);

    /// <summary>Has the engine check a rule-set definition.</summary>
    /// <returns>The engine's errors; empty when the definition is valid.</returns>
    /// <exception cref="EngineRequestTooLargeException">The definition is over the engine's size limit.</exception>
    Task<IReadOnlyList<Problem>> ValidateAsync(EngineRuleSetDefinition definition, CancellationToken ct);

    /// <summary>
    /// Evaluates an expression on a context, always in <c>Full</c> mode with a trace. The context is sent as it is
    /// and is never logged.
    /// </summary>
    /// <exception cref="EngineRequestTooLargeException">The request is over the engine's size limit.</exception>
    Task<EngineEvaluation> EvaluateAsync(
        string contextSchema, JsonNode expression, JsonElement context, CancellationToken ct);
}
