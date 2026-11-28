using Microsoft.AspNetCore.Authentication;

namespace RuleStudio.Api.Auth;

/// <summary>The DevAuth user, from <c>RuleStudio:DevAuth</c> (<c>appsettings.Development.json</c>).</summary>
internal sealed class DevAuthOptions : AuthenticationSchemeOptions
{
    /// <summary>The user's name. Empty means nobody is signed in.</summary>
    public string User { get; set; } = "";

    /// <summary>The user's roles, for example <c>RuleStudio.Publisher</c>.</summary>
    public IList<string> Roles { get; } = [];
}
