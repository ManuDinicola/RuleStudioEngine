using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using RulesEngine.Application.Contexts;
using RulesEngine.Application.Ports.Driven;

namespace RulesEngine.Infrastructure.Registry;

/// <summary>Holds the context schemas found by the scan.</summary>
internal sealed class ContextSchemaRegistry : IContextSchemaRegistry
{
    private readonly FrozenDictionary<string, ContextSchemaDescriptor> _byId;

    public ContextSchemaRegistry(IEnumerable<ContextSchemaDescriptor> schemas)
    {
        ContextSchemaDescriptor[] sorted = [.. schemas.OrderBy(schema => schema.Id, StringComparer.Ordinal)];

        Schemas = Array.AsReadOnly(sorted);
        _byId = sorted.ToFrozenDictionary(schema => schema.Id, StringComparer.Ordinal);
    }

    public IReadOnlyList<ContextSchemaDescriptor> Schemas { get; }

    public bool TryGet(string id, [NotNullWhen(true)] out ContextSchemaDescriptor? schema) =>
        _byId.TryGetValue(id, out schema);
}
