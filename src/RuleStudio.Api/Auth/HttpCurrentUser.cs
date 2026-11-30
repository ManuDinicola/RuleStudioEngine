using RuleStudio.Application;
using RuleStudio.Application.Ports;

namespace RuleStudio.Api.Auth;

/// <summary>The signed-in user of the request. Every API endpoint requires one (the fallback policy).</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string Name
    {
        get
        {
            var name = accessor.HttpContext?.User.Identity?.Name;
            return string.IsNullOrWhiteSpace(name)
                ? throw new InvalidOperationException("The request has no signed-in user with a name.")
                : name;
        }
    }
}
