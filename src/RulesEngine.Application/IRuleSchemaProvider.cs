namespace RulesEngine.Application;

/// <summary>Describes what a rule reads, as JSON schemas.</summary>
public interface IRuleSchemaProvider
{
    /// <summary>Returns new schema nodes for <paramref name="rule"/>.</summary>
    RuleSchema Describe(RuleDescriptor rule);
}
