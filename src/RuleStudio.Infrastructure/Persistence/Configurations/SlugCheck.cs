namespace RuleStudio.Infrastructure.Persistence.Configurations;

/// <summary>The database form of <see cref="Domain.Slug"/>.</summary>
internal static class SlugCheck
{
    public const string Id = "id ~ '^[a-z0-9]+([.-][a-z0-9]+)*$'";
}
