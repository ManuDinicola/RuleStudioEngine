namespace RulesEngine.Application.Contexts;

/// <summary>What a context field is, as far as conditions are concerned.</summary>
internal enum FieldKind
{
    /// <summary><c>integer</c> or <c>number</c>.</summary>
    Number,

    /// <summary><c>string</c> without an enum or a date format.</summary>
    String,

    /// <summary><c>string</c> with <c>enum</c>.</summary>
    Enum,

    /// <summary><c>string</c> with format <c>date</c>.</summary>
    Date,

    /// <summary><c>string</c> with format <c>date-time</c>.</summary>
    DateTime,

    /// <summary><c>boolean</c>.</summary>
    Boolean,

    /// <summary>An object with properties; only its presence can be tested.</summary>
    Object,

    /// <summary>An array; not addressable.</summary>
    Array,

    /// <summary>Anything else (a dictionary, a polymorphic type, a field without a type); not addressable.</summary>
    Unsupported,
}
