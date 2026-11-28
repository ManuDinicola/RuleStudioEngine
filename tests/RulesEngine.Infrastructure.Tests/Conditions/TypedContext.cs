using System.Text.Json.Serialization;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Tests.Conditions;

/// <summary>A context with a field of every kind that conditions support, and some they do not.</summary>
[ContextSchema("typed", "Typed context")]
internal sealed record TypedContext
{
    public required int Age { get; init; }

    public int? MaybeAge { get; init; }

    public required decimal Amount { get; init; }

    public required string Name { get; init; }

    public string? Nickname { get; init; }

    public required Color Color { get; init; }

    public Color? MaybeColor { get; init; }

    public required DateOnly Born { get; init; }

    public DateOnly? Died { get; init; }

    public required DateTimeOffset At { get; init; }

    public DateTimeOffset? Seen { get; init; }

    public DateTime? Local { get; init; }

    public required bool Active { get; init; }

    public bool? MaybeActive { get; init; }

    /// <summary>Optional but not nullable: it may be absent, never null.</summary>
    public int Count { get; init; }

    public required Child Child { get; init; }

    public Child? Parent { get; init; }

    public IReadOnlyList<string>? Tags { get; init; }

    public Dictionary<string, int>? Scores { get; init; }

    public TypedContext? Next { get; init; }

    public Shape? Shape { get; init; }
}

internal enum Color
{
    Red,
    Green,
    [JsonStringEnumMemberName("deep-blue")]
    Blue,
}

internal sealed record Child
{
    public required int Age { get; init; }

    public required string Name { get; init; }
}

[JsonDerivedType(typeof(Circle), "circle")]
internal abstract record Shape;

internal sealed record Circle : Shape
{
    public required int Radius { get; init; }
}
