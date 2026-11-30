using System.Reflection;
using RulesEngine.Domain;

namespace RulesEngine.Infrastructure.Registry;

/// <summary>A valid rule class found by the scan.</summary>
internal sealed record ScannedRule(Type RuleType, RuleAttribute Attribute, Type Contract)
{
    public Type InputType => Contract.GetGenericArguments()[0];

    public Type ParametersType => Contract.GetGenericArguments()[1];

    public string ContextSchemaId => InputType.GetCustomAttribute<ContextSchemaAttribute>(inherit: false)!.Id;
}
