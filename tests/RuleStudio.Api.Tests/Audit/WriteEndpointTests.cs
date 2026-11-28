using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Tests.Conditions;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Api.Tests.Publishing;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.Conditions.ConditionHost;
using static RuleStudio.Api.Tests.Publishing.PublishHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Audit;

/// <summary>Every change is audited and needs more than the Viewer role (SPEC 2 sections 9 and 11).</summary>
public sealed partial class WriteEndpointTests(StudioDatabaseServer server)
{
    // In every context sent below, so that it would show if a context reached the audit log.
    private const string Secret = "ZZ";

    private const string Context = $$"""
        { "applicant": { "age": 34, "countryCode": "{{Secret}}", "isBlacklisted": false }, "amount": 987654,
          "hasGuarantor": true }
        """;

    // POSTs that change nothing: SPEC 2 section 11 gives them to the Viewer.
    private static readonly string[] ReadingPosts =
    [
        "POST /api/v1/conditions/{id}/evaluate",
        "POST /api/v1/rule-sets/{id}/draft/test-run",
        "POST /api/v1/rule-sets/{id}/draft/validate",
        "POST /api/v1/rule-sets/{id}/test-cases/run",
    ];

    [Fact]
    public async Task Every_write_is_audited_with_actor_and_time_and_without_context_data()
    {
        await using var host = await PublishHost.CreateAsync(server, empty: true);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var viewer = await host.ViewerAsync();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        await CreateSetAsync(editor, Set);
        await CreateConditionAsync(editor);
        await DoAsync(editor, HttpMethod.Post, $"{One}/versions", NewVersion(), HttpStatusCode.Created);
        await CreateConditionAsync(editor, "applicant.unused", "Unused");
        await DoAsync(
            editor, HttpMethod.Post, $"{ConditionHost.Conditions}/applicant.unused/archive", null, HttpStatusCode.NoContent);

        await SaveAsync(editor, Single());
        var caseId = await CreateCaseAsync(editor, "guaranteed", Context);
        await DoAsync(editor, HttpMethod.Put, $"{Cases}/{caseId}", Case("renamed", Context), HttpStatusCode.OK);
        var spare = await CreateCaseAsync(editor, "spare", Context);
        await DoAsync(editor, HttpMethod.Delete, $"{Cases}/{spare}", null, HttpStatusCode.NoContent);

        var (_, etag) = await GetDraftAsync(editor, Set);
        await DoAsync(publisher, HttpMethod.Post, PublishPath, PublishBody(etag), HttpStatusCode.Created);
        await DoAsync(editor, HttpMethod.Post, $"{VersionPath(1)}/restore", null, HttpStatusCode.OK);
        await DoAsync(editor, HttpMethod.Delete, DraftPath, null, HttpStatusCode.NoContent);

        using var export = await viewer.GetPathAsync($"{SetPath}/export");
        var exported = await export.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        await DoAsync(
            editor,
            HttpMethod.Post,
            $"{Sets}/import",
            $$"""{ "id": "copy", "name": "Copy", "definition": {{exported}} }""",
            HttpStatusCode.Created);
        await DoAsync(publisher, HttpMethod.Post, $"{VersionPath(1)}/retire", RetireBody(), HttpStatusCode.OK);
        await DoAsync(publisher, HttpMethod.Post, ArchivePath, null, HttpStatusCode.NoContent);
        await CreateSetAsync(editor, "scrap");
        await DoAsync(editor, HttpMethod.Delete, $"{Sets}/scrap", null, HttpStatusCode.NoContent);

        using var response = await viewer.GetPathAsync("/api/v1/audit?pageSize=200");
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(text);
        var items = document.RootElement.GetProperty("items").EnumerateArray().ToList();

        Assert.Equal(
            Enum.GetNames<AuditAction>().Order(StringComparer.Ordinal),
            items.Select(item => item.GetProperty("action").GetString()!)
                .Distinct()
                .Order(StringComparer.Ordinal));
        Assert.All(items, item =>
        {
            var byPublisher = item.GetProperty("action").GetString() is "Published" or "Retired"
                || (item.GetProperty("action").GetString() == "Archived"
                    && item.GetProperty("entityId").GetString() == Set);
            Assert.Equal(byPublisher ? "pat" : "eve", item.GetProperty("actor").GetString());
            Assert.InRange(
                item.GetProperty("occurredAt").GetDateTimeOffset(), before, DateTimeOffset.UtcNow.AddSeconds(1));
        });
        Assert.DoesNotContain(Secret, text, StringComparison.Ordinal);
        Assert.DoesNotContain("987654", text, StringComparison.Ordinal);
        Assert.DoesNotContain("countryCode", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_endpoint_that_changes_something_refuses_a_Viewer()
    {
        // No database: authorisation answers before anything is read.
        await using var api = new StudioApi();
        using var viewer = await api.CreateClientAsync("vic", StudioRoles.Viewer);
        var endpoints = api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint =>
                (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
                    .Where(method => method is not ("GET" or "HEAD"))
                    .Select(method => (Method: method, Route: "/" + endpoint.RoutePattern.RawText!.Trim('/'))))
            .ToList();
        var writes = endpoints.Where(endpoint => !ReadingPosts.Contains($"{endpoint.Method} {endpoint.Route}"))
            .ToList();

        Assert.Equal(ReadingPosts.Length, endpoints.Count - writes.Count);
        Assert.Contains(("POST", "/api/v1/rule-sets/import"), writes);
        var allowed = new List<string>();
        foreach (var (method, route) in writes)
        {
            using var response = await SendAsync(
                viewer, new HttpMethod(method), Parameter().Replace(route, "1"), "{}");
            if (response.StatusCode != HttpStatusCode.Forbidden
                || await response.ReadProblemTypeAsync() != "forbidden")
            {
                allowed.Add($"{method} {route}: {(int)response.StatusCode}");
            }
        }

        Assert.Empty(allowed);
    }

    private static async Task DoAsync(
        HttpClient client, HttpMethod method, string path, string? body, HttpStatusCode expected)
    {
        using var response = await SendAsync(client, method, path, body);
        Assert.True(
            response.StatusCode == expected,
            $"{method} {path}: {(int)response.StatusCode} "
            + await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parameter();
}
