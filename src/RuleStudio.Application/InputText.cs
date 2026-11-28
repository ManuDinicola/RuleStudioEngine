using System.Text.Json;
using RuleStudio.Application.Graphs;

namespace RuleStudio.Application;

/// <summary>
/// The check for text from outside: PostgreSQL stores no U+0000, and an unpaired surrogate cannot be decoded or
/// written.
/// </summary>
public static class InputText
{
    /// <summary>Whether a string has no U+0000 and no unpaired surrogate.</summary>
    public static bool IsClean(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return JsonInput.IsCleanText(value);
    }

    /// <summary>
    /// Whether every string and member name in a parsed JSON value, at any depth, can be decoded and is clean. Walks
    /// without recursion.
    /// </summary>
    public static bool IsClean(JsonElement json)
    {
        var pending = new Stack<JsonElement>([json]);
        while (pending.TryPop(out var element))
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in element.EnumerateObject())
                    {
                        if (!JsonInput.TryReadName(property, out _))
                        {
                            return false;
                        }

                        pending.Push(property.Value);
                    }

                    break;
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                    {
                        pending.Push(item);
                    }

                    break;
                case JsonValueKind.String:
                    if (!JsonInput.TryReadString(element, out _))
                    {
                        return false;
                    }

                    break;
            }
        }

        return true;
    }
}
