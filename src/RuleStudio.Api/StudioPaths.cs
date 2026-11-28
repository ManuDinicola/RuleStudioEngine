namespace RuleStudio.Api;

/// <summary>The path prefixes the host owns. The SPA gets every other path.</summary>
internal static class StudioPaths
{
    public const string Api = "/api";

    /// <summary>Prefixes that never fall back to the SPA's <c>index.html</c>.</summary>
    public static readonly IReadOnlyList<string> Reserved = [Api, "/openapi", "/health", "/auth"];

    public static bool IsApi(HttpRequest request) =>
        request.Path.StartsWithSegments(Api, StringComparison.OrdinalIgnoreCase);
}
