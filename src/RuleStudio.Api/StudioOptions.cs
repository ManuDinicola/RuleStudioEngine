namespace RuleStudio.Api;

/// <summary>Settings of the <c>RuleStudio</c> section.</summary>
internal sealed class StudioOptions
{
    public const string Section = "RuleStudio";

    /// <summary>The last editor of a draft cannot publish it (SPEC 2 section 8). Off in Development.</summary>
    // When it is not configured, Program turns it on in Production only.
    public bool RequireFourEyes { get; set; }

    public bool RequireTestCasesToPublish { get; set; } = true;
}
