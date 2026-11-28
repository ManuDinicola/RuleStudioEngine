using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace RuleStudio.Api.Security;

/// <summary>
/// Studio behind a proxy that ends TLS. From the proxies named in <c>RuleStudio:TrustedProxies</c> (addresses, or
/// networks such as <c>10.1.0.0/16</c>), and from nobody else, it takes the caller's scheme and address
/// (<c>X-Forwarded-Proto</c>, <c>X-Forwarded-For</c>). Without the scheme, Studio would take such a request for
/// plain HTTP: no antiforgery cookie, <c>http</c> sign-in addresses, no HSTS. The proxy must keep the <c>Host</c>
/// header. With no proxy named, the headers are ignored.
/// </summary>
internal static class TrustedProxies
{
    private const string Setting = "RuleStudio:TrustedProxies";

    // What ASPNETCORE_FORWARDEDHEADERS_ENABLED sets. It believes the headers of every caller.
    private const string FrameworkSwitch = "ForwardedHeaders_Enabled";

    public static IServiceCollection AddTrustedProxies(this IServiceCollection services, IConfiguration configuration)
    {
        if (string.Equals(configuration[FrameworkSwitch], "true", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"ASPNETCORE_FORWARDEDHEADERS_ENABLED trusts the forwarded headers of every caller. Unset it, and name "
                + $"the proxies in {Setting}.");
        }

        var addresses = new List<IPAddress>();
        var networks = new List<IPNetwork>();
        foreach (var entry in configuration.GetSection(Setting).GetChildren())
        {
            var value = entry.Value ?? "";
            if (value.Contains('/', StringComparison.Ordinal))
            {
                // A prefix of length 0 is every address there is.
                if (!IPNetwork.TryParse(value, out var network) || network.PrefixLength == 0)
                {
                    throw Invalid(value);
                }

                networks.Add(network);
            }
            else
            {
                addresses.Add(IPAddress.TryParse(value, out var address) ? address : throw Invalid(value));
            }
        }

        if (addresses.Count == 0 && networks.Count == 0)
        {
            return services;
        }

        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            // The defaults trust the loopback addresses.
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            addresses.ForEach(options.KnownProxies.Add);
            networks.ForEach(options.KnownIPNetworks.Add);
        });
    }

    // With no proxy named, the options keep ForwardedHeaders.None and the middleware changes nothing.
    public static IApplicationBuilder UseTrustedProxies(this IApplicationBuilder app) => app.UseForwardedHeaders();

    private static InvalidOperationException Invalid(string value) =>
        new($"{Setting}: '{value}' is not an IP address or a network such as 10.1.0.0/16.");
}
