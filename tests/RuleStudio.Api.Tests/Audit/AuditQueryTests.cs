using System.Net;
using System.Text.Json;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Api.Tests.RuleSets;
using RuleStudio.Domain;
using static RuleStudio.Api.Tests.Publishing.PublishHost;

namespace RuleStudio.Api.Tests.Audit;

/// <summary>The audit log query (SPEC 2 sections 7 and 11).</summary>
public sealed class AuditQueryTests(StudioDatabaseServer server)
{
    private const string Audit = "/api/v1/audit";

    private static readonly DateTimeOffset Start = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Events_come_newest_first_with_all_their_fields()
    {
        await using var host = await SeededAsync();
        using var viewer = await host.ViewerAsync();

        var page = await ReadAsync(viewer, Audit);

        Assert.Equal(["items", "total", "page", "pageSize"], page.EnumerateObject().Select(member => member.Name));
        Assert.Equal((4, 1, 50), Paging(page));

        // c and d happened at the same time: the one written last comes first.
        Assert.Equal(["d", "c", "b", "a"], Ids(page));
        var first = page.GetProperty("items")[0];
        Assert.Equal(
            ["id", "occurredAt", "actor", "action", "entityType", "entityId", "entityVersion", "details"],
            first.EnumerateObject().Select(member => member.Name));
        Assert.Equal("Retired", first.GetProperty("action").GetString());
        Assert.Equal("RuleSet", first.GetProperty("entityType").GetString());
        Assert.Equal(2, first.GetProperty("entityVersion").GetInt32());
        Assert.Equal("because", first.GetProperty("details").GetProperty("comment").GetString());
        Assert.Equal(Start.AddHours(2), first.GetProperty("occurredAt").GetDateTimeOffset());
        Assert.False(page.GetProperty("items")[3].TryGetProperty("entityVersion", out _));
        Assert.False(page.GetProperty("items")[3].TryGetProperty("details", out _));
    }

    [Theory]
    [InlineData("entityType=Condition", "b")]
    [InlineData("entityType=RuleSet", "d,c,a")]
    [InlineData("entityId=c", "c")]
    [InlineData("actor=pat", "d,b")]
    [InlineData("actor=PAT", "")]
    [InlineData("from=2026-11-01T11:00:00Z", "d,c,b")]
    [InlineData("to=2026-11-01T11:00:00Z", "b,a")]
    [InlineData("from=2026-11-01T12:00:00%2B01:00&to=2026-11-01T11:00:00", "b")]
    [InlineData("entityType=RuleSet&actor=eve&from=2026-11-01T10:30:00Z", "c")]
    [InlineData("entityType=&entityId=&actor=", "d,c,b,a")]
    public async Task The_filters_narrow_the_list(string query, string expected)
    {
        await using var host = await SeededAsync();
        using var viewer = await host.ViewerAsync();

        var page = await ReadAsync(viewer, $"{Audit}?{query}");

        Assert.Equal(expected, string.Join(',', Ids(page)));
        Assert.Equal(Ids(page).Length, page.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task The_list_is_paged()
    {
        await using var host = await SeededAsync();
        using var viewer = await host.ViewerAsync();

        var second = await ReadAsync(viewer, $"{Audit}?page=2&pageSize=3");
        Assert.Equal((4, 2, 3), Paging(second));
        Assert.Equal(["a"], Ids(second));
        Assert.Empty(Ids(await ReadAsync(viewer, $"{Audit}?page=3&pageSize=3")));
        Assert.Empty(Ids(await ReadAsync(viewer, $"{Audit}?page=2147483647&pageSize=200")));
    }

    [Theory]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=201")]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("page=99999999999")]
    [InlineData("pageSize=x")]
    [InlineData("from=yesterday")]
    [InlineData("to=0001-01-01T00:00:00%2B01:00")]
    [InlineData("entityType=ruleset")]
    [InlineData("entityType=1")]
    [InlineData("entityType=a%00")]
    [InlineData("entityId=a%00")]
    [InlineData("actor=a%00")]
    public async Task Bad_filters_are_400(string query)
    {
        await using var host = await SeededAsync();
        using var viewer = await host.ViewerAsync();

        using var response = await viewer.GetPathAsync($"{Audit}?{query}");

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "request-invalid");
    }

    private async Task<RuleSetHost> SeededAsync()
    {
        var host = await RuleSetHost.CreateAsync(server);
        await using var context = host.Database.CreateContext();
        context.AuditEvents.AddRange(
            Event("a", 0, "eve", AuditAction.RuleSetCreated),
            Event("b", 1, "pat", AuditAction.ConditionCreated, AuditEntityType.Condition),
            Event("c", 2, "eve", AuditAction.DraftSaved));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        context.AuditEvents.Add(new AuditEvent
        {
            OccurredAt = Start.AddHours(2),
            Actor = "pat",
            Action = AuditAction.Retired,
            EntityType = AuditEntityType.RuleSet,
            EntityId = "d",
            EntityVersion = 2,
            Details = Entities.Json("""{ "comment": "because" }"""),
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return host;
    }

    private static AuditEvent Event(
        string id, int hours, string actor, AuditAction action, AuditEntityType type = AuditEntityType.RuleSet) => new()
        {
            OccurredAt = Start.AddHours(hours),
            Actor = actor,
            Action = action,
            EntityType = type,
            EntityId = id,
        };

    private static async Task<JsonElement> ReadAsync(HttpClient client, string path)
    {
        using var response = await client.GetPathAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static (int Total, int Page, int Size) Paging(JsonElement page) => (
        page.GetProperty("total").GetInt32(),
        page.GetProperty("page").GetInt32(),
        page.GetProperty("pageSize").GetInt32());

    private static string[] Ids(JsonElement page) =>
        [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("entityId").GetString()!)];
}
