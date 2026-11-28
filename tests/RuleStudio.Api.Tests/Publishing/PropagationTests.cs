using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RuleStudio.Api.Tests.Engine;
using RuleStudio.Api.Tests.Persistence;
using RuleStudio.Infrastructure.Engine;
using static RuleStudio.Api.Tests.Publishing.PublishHost;
using static RuleStudio.Api.Tests.RuleSets.RuleSetHost;
using static RuleStudio.Api.Tests.Validation.CheckFixtures;

namespace RuleStudio.Api.Tests.Publishing;

/// <summary>
/// End to end on one database: what Studio publishes and retires, the engine serves within 5 seconds (SPEC 2 section
/// 13). The engine polls every 60 seconds, so only Studio's notification can be that fast.
/// </summary>
public sealed class PropagationTests(StudioDatabaseServer server)
{
    private static readonly TimeSpan Propagation = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Startup = TimeSpan.FromSeconds(30);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_publish_and_a_retirement_are_served_within_5_seconds()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var engine = host.CreateEngineClient();
        await EventuallyAsync(() => IsReadyAsync(engine), Startup);
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));
        await EventuallyAsync(() => ServesAsync(engine, 1), Propagation);
        await PublishGraphAsync(editor, publisher, Single());
        await PublishGraphAsync(editor, publisher, Single());
        await EventuallyAsync(() => ServesAsync(engine, 3), Propagation);

        await PublishGraphAsync(editor, publisher, Single());
        await EventuallyAsync(() => ServesAsync(engine, 4), Propagation);
        using var retired = await SendAsync(publisher, HttpMethod.Post, $"{VersionPath(4)}/retire", RetireBody());
        Assert.Equal(HttpStatusCode.OK, retired.StatusCode);
        await EventuallyAsync(() => ServesAsync(engine, 3), Propagation);

        using var archived = await SendAsync(publisher, HttpMethod.Post, ArchivePath);
        Assert.Equal(HttpStatusCode.NoContent, archived.StatusCode);
        await EventuallyAsync(async () => await EvaluateStatusAsync(engine) == HttpStatusCode.NotFound, Propagation);
    }

    [Fact]
    public async Task A_version_whose_code_rule_was_removed_is_unavailable_and_shown_as_broken()
    {
        await using var host = await PublishHost.CreateAsync(server);
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));
        Assert.Equal(["1/False"], await BrokenAsync(editor));

        await using var later = host.WithoutRule("loan.has-guarantor");
        using var engine = later.CreateEngineClient();
        await EventuallyAsync(() => IsReadyAsync(engine), Startup);
        using var viewer = await later.ViewerAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await EvaluateStatusAsync(engine));
        Assert.Equal(["1/True"], await BrokenAsync(viewer));
    }

    [Fact]
    public async Task Broken_is_asked_of_the_engine_once_a_minute_and_never_for_retired_versions()
    {
        var time = new ManualTime();
        await using var host = await PublishHost.CreateAsync(
            server, services => services.AddSingleton<TimeProvider>(time));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));
        await PublishGraphAsync(editor, publisher, Single());
        using var retired = await SendAsync(publisher, HttpMethod.Post, $"{VersionPath(1)}/retire", RetireBody());
        host.EngineRequests.Clear();

        Assert.Equal(["2/False", "1/False"], await BrokenAsync(editor));
        Assert.Single(host.EngineRequests);
        time.Advance(TimeSpan.FromSeconds(59));
        await BrokenAsync(editor);
        Assert.Single(host.EngineRequests);
        time.Advance(TimeSpan.FromSeconds(1));
        await BrokenAsync(editor);
        Assert.Equal(2, host.EngineRequests.Count);
    }

    [Fact]
    public async Task With_the_engine_down_the_detail_is_still_shown_after_one_attempt()
    {
        var down = false;
        var attempts = 0;
        await using var host = await PublishHost.CreateAsync(server, services => services
            .AddHttpClient(EngineHttp.ClientName)
            .AddHttpMessageHandler(() => new Down(() =>
            {
                if (down)
                {
                    attempts++;
                }

                return down;
            })));
        using var editor = await host.EditorAsync();
        using var publisher = await host.PublisherAsync();
        using var first = await PublishAsync(publisher, await PublishableAsync(editor));
        await PublishGraphAsync(editor, publisher, Single());
        down = true;

        Assert.Equal(["2/False", "1/False"], await BrokenAsync(editor));
        Assert.Equal(1, attempts);

        // What could not be asked is not remembered.
        down = false;
        host.EngineRequests.Clear();
        await BrokenAsync(editor);
        Assert.Equal(2, host.EngineRequests.Count);
    }

    private static async Task<IReadOnlyList<string>> BrokenAsync(HttpClient client)
    {
        using var response = await client.GetPathAsync(SetPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return
        [
            .. (await response.ReadJsonAsync()).GetProperty("versions").EnumerateArray().Select(version =>
                $"{version.GetProperty("version").GetInt32()}/{version.GetProperty("broken").GetBoolean()}"),
        ];
    }

    private static async Task<bool> IsReadyAsync(HttpClient engine)
    {
        using var response = await engine.GetAsync(new Uri("/health/ready", UriKind.Relative), Ct);
        return response.IsSuccessStatusCode;
    }

    private static Task<HttpResponseMessage> EvaluateAsync(HttpClient engine) => engine.PostAsync(
        new Uri("/api/v1/evaluations", UriKind.Relative),
        new StringContent(
            $$"""{ "ruleSetId": "loan", "context": {{Guaranteed}} }""", Encoding.UTF8, "application/json"),
        Ct);

    private static async Task<HttpStatusCode> EvaluateStatusAsync(HttpClient engine)
    {
        using var response = await EvaluateAsync(engine);
        return response.StatusCode;
    }

    private static async Task<bool> ServesAsync(HttpClient engine, int version)
    {
        using var response = await EvaluateAsync(engine);
        if (!response.IsSuccessStatusCode)
        {
            return false;
        }

        var body = await response.ReadJsonAsync();
        return body.GetProperty("ruleSetVersion").GetInt32() == version && body.GetProperty("decision").GetBoolean();
    }

    private static async Task EventuallyAsync(Func<Task<bool>> holds, TimeSpan within)
    {
        var started = Stopwatch.StartNew();
        while (!await holds())
        {
            Assert.True(started.Elapsed < within, $"The engine did not get there within {within}.");
            await Task.Delay(50, Ct);
        }
    }

    private sealed class Down(Func<bool> down) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            down() ? throw new HttpRequestException("down") : base.SendAsync(request, cancellationToken);
    }
}
