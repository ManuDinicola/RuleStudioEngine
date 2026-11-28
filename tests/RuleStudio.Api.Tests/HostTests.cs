using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace RuleStudio.Api.Tests;

public sealed class HostTests
{
    [Fact]
    public async Task The_host_starts_and_maps_nothing_yet()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            new Uri("/api/v1/me", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
