namespace RuleStudio.Application.Publishing;

/// <summary>The settings of publishing (SPEC 2 section 8).</summary>
/// <param name="RequireFourEyes">Whether the last editor of a draft may not publish it.</param>
/// <param name="RequireTestCases">Whether a rule set needs a test case to be published.</param>
public sealed record PublishPolicy(bool RequireFourEyes, bool RequireTestCases);
