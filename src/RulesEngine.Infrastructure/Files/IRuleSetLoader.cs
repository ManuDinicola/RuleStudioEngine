namespace RulesEngine.Infrastructure.Files;

/// <summary>Loads the configured rule-set folder as one snapshot.</summary>
internal interface IRuleSetLoader
{
    RuleSetLoad Load();
}
