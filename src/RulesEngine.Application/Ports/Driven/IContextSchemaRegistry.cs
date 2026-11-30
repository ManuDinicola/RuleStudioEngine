using System.Diagnostics.CodeAnalysis;
using RulesEngine.Application.Contexts;

namespace RulesEngine.Application.Ports.Driven;

/// <summary>The context schemas rules and rule sets can be written against.</summary>
public interface IContextSchemaRegistry
{
    /// <summary>All registered context schemas, sorted by id.</summary>
    IReadOnlyList<ContextSchemaDescriptor> Schemas { get; }

    /// <summary>Finds a context schema by its exact, case-sensitive id.</summary>
    bool TryGet(string id, [NotNullWhen(true)] out ContextSchemaDescriptor? schema);
}
