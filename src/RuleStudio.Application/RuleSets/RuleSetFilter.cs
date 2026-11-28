namespace RuleStudio.Application.RuleSets;

/// <summary>Which rule sets to list.</summary>
/// <param name="Search">Part of the name or the id, in any case; <see langword="null"/> or blank for all.</param>
/// <param name="ContextSchema">Id of a context schema; <see langword="null"/> or blank for all.</param>
/// <param name="IncludeArchived">Whether archived rule sets are listed too.</param>
public sealed record RuleSetFilter(string? Search, string? ContextSchema, bool IncludeArchived);
