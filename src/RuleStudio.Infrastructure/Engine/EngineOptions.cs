namespace RuleStudio.Infrastructure.Engine;

/// <summary>How Studio reaches the engine, read once at startup.</summary>
public sealed record EngineOptions
{
    /// <summary>Configuration section that holds the settings.</summary>
    public const string SectionName = "RuleStudio:Engine";

    /// <summary>Address of the engine, without <c>/api/v1</c>. HTTPS outside Development.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>The scope of the app token, <c>&lt;engine client id&gt;/.default</c>.</summary>
    public string? Scope { get; set; }

    /// <summary>How long a call may take, the token included.</summary>
    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>Send the engine's development header instead of a token. Development only.</summary>
    public bool DevAuth { get; set; }
}
