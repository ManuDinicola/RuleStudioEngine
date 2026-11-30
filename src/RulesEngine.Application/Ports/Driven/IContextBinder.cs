using System.Text.Json;
using RulesEngine.Application.Contexts;

namespace RulesEngine.Application.Ports.Driven;

/// <summary>Turns a request context into the input objects rules read.</summary>
public interface IContextBinder
{
    /// <summary>
    /// Binds <paramref name="context"/> once to each distinct input type and reports every problem. No rule may
    /// run when the result has errors.
    /// </summary>
    ContextBinding Bind(JsonElement context, IReadOnlyList<InputRequirement> requirements);
}
