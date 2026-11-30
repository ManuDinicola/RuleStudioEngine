using RuleStudio.Application;
using RuleStudio.Application.Ports;

namespace RuleStudio.Api.Tests;

/// <summary>Stands in for the current user so that <c>GET /api/v1/me</c> fails with a chosen exception.</summary>
internal sealed class ThrowingUser(Func<Exception> failure) : ICurrentUser
{
    public string Name => throw failure();
}
