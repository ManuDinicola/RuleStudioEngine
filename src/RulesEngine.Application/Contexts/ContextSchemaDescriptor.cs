namespace RulesEngine.Application.Contexts;

/// <summary>A registered context schema.</summary>
/// <param name="Id">Stable id.</param>
/// <param name="Name">Name shown to people.</param>
/// <param name="ClrType">Type the context is bound to.</param>
public sealed record ContextSchemaDescriptor(string Id, string Name, Type ClrType);
