using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Application.Rules;

namespace RulesEngine.Api.Tests;

/// <summary>
/// The real binder, except for one rule: binding that one throws, as a parameter type of a rule author can.
/// </summary>
internal sealed class ThrowingParameterBinder(IParameterBinder real, string rule) : IParameterBinder
{
    public ParameterBinding Bind(RuleDescriptor descriptor, JsonElement? parameters) =>
        descriptor.Id == rule
            ? throw new OverflowException("SECRET-PARAMETER")
            : real.Bind(descriptor, parameters);

    public static void Replace(IServiceCollection services, string rule)
    {
        var registered = services.Single(service => service.ServiceType == typeof(IParameterBinder));
        services.Remove(registered);
        services.AddSingleton<IParameterBinder>(provider => new ThrowingParameterBinder(
            (IParameterBinder)ActivatorUtilities.CreateInstance(provider, registered.ImplementationType!), rule));
    }
}
