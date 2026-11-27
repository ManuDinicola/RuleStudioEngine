namespace RulesEngine.Infrastructure;

/// <summary>Loads the configured rule-set folder as one snapshot.</summary>
internal interface IRuleSetLoader
{
    RuleSetLoad Load();
}
