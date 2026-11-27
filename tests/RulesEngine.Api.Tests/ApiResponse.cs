using System.Net;
using System.Text.Json;

namespace RulesEngine.Api.Tests;

/// <summary>A response read into memory.</summary>
internal sealed record ApiResponse(HttpStatusCode Status, string? ContentType, string Text)
{
    public JsonElement Json => JsonElement.Parse(Text);

    public static async Task<ApiResponse> ReadAsync(HttpResponseMessage response) =>
        new(
            response.StatusCode,
            response.Content.Headers.ContentType?.MediaType,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    /// <summary>Asserts a problem details response with this status and error type, and no decision.</summary>
    public JsonElement AssertProblem(HttpStatusCode status, string type)
    {
        Assert.True(Status == status, $"Expected {status} but got {Status}: {Text}");
        Assert.Equal("application/problem+json", ContentType);
        var problem = Json;
        Assert.Equal(type, problem.GetProperty("type").GetString());
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.False(problem.TryGetProperty("decision", out _));
        return problem;
    }
}
