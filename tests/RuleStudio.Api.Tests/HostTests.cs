using System.Net;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Persistence;

namespace RuleStudio.Api.Tests;

public sealed class HostTests(StudioDatabaseServer server) : IDisposable
{
    private readonly SpaFolder _spa = new();

    [Theory]
    [InlineData("/")]
    [InlineData("/rule-sets")]
    [InlineData("/rule-sets/loan-eligibility/edit")]
    [InlineData("/conditions/is-adult")]
    public async Task Pages_of_the_SPA_get_its_index_without_signing_in(string path)
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(SpaFolder.Index, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Files_of_the_SPA_are_served_without_signing_in()
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync("/assets/app.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(SpaFolder.Script, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/v2/rule-sets")]
    [InlineData("/API/v1/nothing-here")]
    public async Task API_paths_never_fall_back_to_the_SPA(string path)
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        using var response = await client.GetPathAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not-found", await response.ReadProblemTypeAsync());
    }

    [Theory]
    [InlineData("/openapi")]
    [InlineData("/openapi/v1/other")]
    [InlineData("/health")]
    [InlineData("/health/nothing-here")]
    [InlineData("/auth")]
    [InlineData("/auth/nothing-here")]
    public async Task Host_paths_never_fall_back_to_the_SPA_and_need_no_sign_in(string path)
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not-found", await response.ReadProblemTypeAsync());
    }

    [Fact]
    public async Task A_missing_file_is_not_the_index()
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateClientWithoutToken("ann", StudioRoles.Viewer);

        using var response = await client.GetPathAsync("/assets/missing.js");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/rule-sets/loan.eligibility")]
    [InlineData("/conditions/applicant.is-adult")]
    public async Task A_page_whose_id_has_a_dot_loads_the_app(string path)
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(SpaFolder.Index, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("/favicon.ico")]
    [InlineData("/assets/missing.js")]
    public async Task A_missing_file_is_404_without_signing_in(string path)
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not-found", await response.ReadProblemTypeAsync());
    }

    [Fact]
    public async Task An_unknown_API_path_like_a_file_still_needs_Viewer()
    {
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync("/api/v1/missing.json");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // The files are served before routing, so no endpoint, not even a reserved prefix's, hides them.
    [Fact]
    public async Task A_file_under_a_host_prefix_is_still_served()
    {
        Directory.CreateDirectory(Path.Combine(_spa.Path, "auth"));
        await File.WriteAllTextAsync(
            Path.Combine(_spa.Path, "auth", "help.txt"), "help", TestContext.Current.CancellationToken);
        await using var api = new StudioApi { WebRoot = _spa.Path };
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync("/auth/help.txt");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task The_OpenAPI_document_is_public_and_lists_me()
    {
        await using var api = new StudioApi();
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.ReadJsonAsync();
        var me = document.GetProperty("paths").GetProperty("/api/v1/me").GetProperty("get");
        Assert.True(me.GetProperty("responses").TryGetProperty("200", out _));
    }

    [Fact]
    public async Task Liveness_needs_nothing()
    {
        await using var api = new StudioApi();
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Readiness_needs_the_database()
    {
        await using var api = new StudioApi();
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync("/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Readiness_is_healthy_with_the_database()
    {
        await using var database = await server.CreateDatabaseAsync();
        await using var api = new StudioApi().WithDatabase(database);
        using var client = api.CreateAnonymousClient();

        using var response = await client.GetPathAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task The_host_does_not_start_without_a_connection_string()
    {
        await using var api = new StudioApi().WithSetting("ConnectionStrings:RuleStudio", "");

        var failure = Assert.ThrowsAny<Exception>(() => api.Services);

        Assert.Contains("ConnectionStrings:RuleStudio", failure.ToString(), StringComparison.Ordinal);
    }

    public void Dispose() => _spa.Dispose();
}
