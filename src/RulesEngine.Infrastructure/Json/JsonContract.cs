using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace RulesEngine.Infrastructure.Json;

/// <summary>Checks at startup that JSON can be bound to a type and to everything it contains.</summary>
internal static class JsonContract
{
    /// <summary>Returns the first problem found, or null when the whole type graph can be bound.</summary>
    public static string? FindProblem(Type root, JsonSerializerOptions options)
    {
        var pending = new Queue<Type>([root]);
        var seen = new HashSet<Type>();

        while (pending.TryDequeue(out var type))
        {
            if (!seen.Add(type))
            {
                continue;
            }

            JsonTypeInfo info;
            try
            {
                info = options.GetTypeInfo(type);
            }
            catch (Exception exception)
                when (exception is InvalidOperationException or NotSupportedException or ArgumentException)
            {
                return $"{type.Name} cannot be read from JSON: {exception.Message}";
            }

            if (info.PolymorphismOptions is { } polymorphism)
            {
                foreach (var derived in polymorphism.DerivedTypes)
                {
                    pending.Enqueue(derived.DerivedType);
                }

                if (type.IsAbstract)
                {
                    continue;
                }
            }

            if (info.Kind == JsonTypeInfoKind.Object)
            {
                if (type.IsAbstract)
                {
                    return $"{type.Name} is an interface or abstract class without [JsonDerivedType].";
                }

                if (info.CreateObject is null && info.ConstructorAttributeProvider is null)
                {
                    return $"{type.Name} has no constructor that JSON can use.";
                }

                // The serializer reports an unmatched constructor parameter only when it first reads a document.
                if (info.ConstructorAttributeProvider is ConstructorInfo constructor
                    && constructor.GetParameters().Length
                        != info.Properties.Count(property => property.AssociatedParameter is not null))
                {
                    return $"{type.Name} has a constructor parameter that matches no property.";
                }

                foreach (var property in info.Properties
                    .Where(property => property.CustomConverter is null && JsonShape.IsRead(info, property)))
                {
                    pending.Enqueue(property.PropertyType);
                }
            }
            else if (info.ElementType is { } element)
            {
                pending.Enqueue(element);
            }
        }

        return null;
    }
}
