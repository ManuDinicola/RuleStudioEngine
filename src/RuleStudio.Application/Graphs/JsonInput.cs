using System.Globalization;
using System.Text;
using System.Text.Json;

namespace RuleStudio.Application.Graphs;

/// <summary>
/// Checks for user-supplied text and JSON content that would break later steps: unpaired surrogates (they make
/// decoding and writing throw), U+0000 (PostgreSQL <c>jsonb</c> cannot store it), duplicate member names (they break
/// <c>JsonNode</c> trees), deep nesting (it breaks copying and writing) and numbers of unbounded size (<c>jsonb</c>
/// overflows on some and writes the others out in full).
/// </summary>
internal static class JsonInput
{
    /// <summary>The deepest nesting allowed in code rule parameters and condition clauses, counting the outer value.</summary>
    public const int MaxContentDepth = 32;

    /// <summary>The most digits a number may have on each side of the point, written without an exponent.</summary>
    public const int MaxNumberDigits = 100;

    /// <summary>The longest user value quoted in a problem message.</summary>
    public const int MaxEcho = 64;

    public const string BadText = "contains an unpaired surrogate or U+0000";

    /// <summary>Whether a string has no U+0000 and no unpaired surrogate.</summary>
    public static bool IsCleanText(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c == '\0' || char.IsLowSurrogate(c))
            {
                return false;
            }

            if (char.IsHighSurrogate(c))
            {
                if (i + 1 == value.Length || !char.IsLowSurrogate(value[i + 1]))
                {
                    return false;
                }

                i++;
            }
        }

        return true;
    }

    /// <summary>Reads a JSON string. False when it cannot be decoded or is not clean text.</summary>
    public static bool TryReadString(JsonElement element, out string value)
    {
        value = string.Empty;
        try
        {
            value = element.GetString()!;
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        return IsCleanText(value);
    }

    /// <summary>Reads a member name. False when it cannot be decoded or is not clean text.</summary>
    public static bool TryReadName(JsonProperty property, out string name)
    {
        name = string.Empty;
        try
        {
            name = property.Name;
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        return IsCleanText(name);
    }

    /// <summary>
    /// Checks a JSON value and everything inside it, without recursion. Returns the first problem, or
    /// <see langword="null"/> when the value can be copied and written safely.
    /// </summary>
    public static string? ContentProblem(JsonElement root)
    {
        var pending = new Stack<(JsonElement Element, int Depth)>([(root, 1)]);
        while (pending.TryPop(out var item))
        {
            switch (item.Element.ValueKind)
            {
                case JsonValueKind.Object:
                    if (item.Depth > MaxContentDepth)
                    {
                        return NestingProblem;
                    }

                    var names = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var property in item.Element.EnumerateObject())
                    {
                        if (!TryReadName(property, out var name))
                        {
                            return BadText;
                        }

                        if (!names.Add(name))
                        {
                            return $"has the member '{Echo(name)}' twice";
                        }

                        pending.Push((property.Value, item.Depth + 1));
                    }

                    break;
                case JsonValueKind.Array:
                    if (item.Depth > MaxContentDepth)
                    {
                        return NestingProblem;
                    }

                    foreach (var value in item.Element.EnumerateArray())
                    {
                        pending.Push((value, item.Depth + 1));
                    }

                    break;
                case JsonValueKind.String:
                    if (!TryReadString(item.Element, out _))
                    {
                        return BadText;
                    }

                    break;
                case JsonValueKind.Number:
                    if (!IsStorableNumber(item.Element.GetRawText()))
                    {
                        return NumberProblem;
                    }

                    break;
                case JsonValueKind.Undefined:
                    return "has no value";
            }
        }

        return null;
    }

    /// <summary>
    /// Whether a parsed value has, at any depth, a number that cannot be stored (see <see cref="ContentProblem"/>).
    /// Walks without recursion and checks nothing else.
    /// </summary>
    public static bool HasUnstorableNumber(JsonElement root)
    {
        var pending = new Stack<JsonElement>([root]);
        while (pending.TryPop(out var element))
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in element.EnumerateObject())
                    {
                        pending.Push(property.Value);
                    }

                    break;
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                    {
                        pending.Push(item);
                    }

                    break;
                case JsonValueKind.Number:
                    if (!IsStorableNumber(element.GetRawText()))
                    {
                        return true;
                    }

                    break;
            }
        }

        return false;
    }

    // Counted on the number written without an exponent, which is how jsonb gives it back: so a stored number passes
    // again.
    private static bool IsStorableNumber(string number)
    {
        var exponentAt = number.AsSpan().IndexOfAny('e', 'E');
        var mantissa = number.AsSpan(0, exponentAt < 0 ? number.Length : exponentAt).TrimStart('-');
        var exponent = 0;
        if (exponentAt >= 0
            && !int.TryParse(
                number.AsSpan(exponentAt + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
        {
            return false;
        }

        var pointAt = mantissa.IndexOf('.');
        var whole = mantissa[..(pointAt < 0 ? mantissa.Length : pointAt)];
        long before = whole.SequenceEqual("0") ? 0 : whole.Length;
        long after = pointAt < 0 ? 0 : mantissa.Length - pointAt - 1;
        return before + exponent <= MaxNumberDigits && after - exponent <= MaxNumberDigits;
    }

    /// <summary>
    /// The node id to put on a problem: only a valid id (1 to 64 characters of clean text), so a huge or broken id
    /// from the input is never repeated in every problem.
    /// </summary>
    public static string? NodeIdOrNull(string? nodeId) =>
        nodeId is { Length: > 0 and <= GraphShapeCheck.MaxIdLength } && !string.IsNullOrWhiteSpace(nodeId) && IsCleanText(nodeId)
            ? nodeId
            : null;

    /// <summary>
    /// Writes a checked value (see <see cref="ContentProblem"/>) as text with every object's members sorted by name,
    /// so that two values that differ only in member order give the same text. Array order is kept.
    /// </summary>
    public static string Canonical(JsonElement value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            WriteCanonical(writer, value);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    // Recursive, but only over checked content, which nests at most MaxContentDepth levels.
    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in value.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteCanonical(writer, property.Value);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in value.EnumerateArray())
                {
                    WriteCanonical(writer, item);
                }

                writer.WriteEndArray();
                break;
            default:
                value.WriteTo(writer);
                break;
        }
    }

    /// <summary>A user value made safe to quote in a message: at most 64 characters, bad characters replaced.</summary>
    public static string Echo(string? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        var text = new StringBuilder(Math.Min(value.Length, MaxEcho + 1));
        for (var i = 0; i < value.Length && text.Length < MaxEcho; i++)
        {
            var c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                text.Append(c).Append(value[++i]);
            }
            else
            {
                text.Append(char.IsSurrogate(c) || char.IsControl(c) ? '�' : c);
            }
        }

        if (text.Length < value.Length)
        {
            text.Append('…');
        }

        return text.ToString();
    }

    private static readonly string NumberProblem = string.Create(
        CultureInfo.InvariantCulture,
        $"contains a number with more than {MaxNumberDigits} digits before or after the decimal point");

    private static readonly string NestingProblem = $"must not be nested more than {MaxContentDepth} levels";
}
