namespace RulesEngine.Application.Contexts;

/// <summary>A field of a context schema, found by its dot path.</summary>
/// <param name="Kind">What the field is.</param>
/// <param name="MayBeMissing">
/// The field, or an object above it, is nullable or optional, so its value may be null or absent.
/// </param>
/// <param name="EnumValues">The names of an enum, without its <c>null</c>; empty for other kinds.</param>
internal sealed record ContextField(FieldKind Kind, bool MayBeMissing, IReadOnlyList<string> EnumValues);
