using System.Net;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;

namespace RulesEngine.Api.Tests;

/// <summary>Inline expressions and rule-set validation require the Studio role; everything else is anonymous.</summary>
public sealed class AuthTests
{
    private const string Validate = "/api/v1/rulesets/validate";

    private const string Definition = """
        { "id": "x", "version": 1, "contextSchema": "loan-application",
          "expression": { "kind": "rule", "rule": "loan.has-guarantor" } }
        """;

    private static readonly string Inline = Requests.Inline(Requests.Guarantor);

    public static TheoryData<string, string> Protected() => new()
    {
        { Requests.Evaluations, Requests.Inline(Requests.Guarantor) },
        { Validate, Definition },
    };

    [Theory]
    [MemberData(nameof(Protected))]
    public async Task Without_a_token_the_operation_is_unauthorized(string path, string body)
    {
        using var api = new TestApi { Authorization = null };
        using var client = api.StartClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(
            new Uri(path, UriKind.Relative), content, TestContext.Current.CancellationToken);

        (await ApiResponse.ReadAsync(response)).AssertProblem(HttpStatusCode.Unauthorized, "unauthorized");
        Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
        Assert.Empty(api.Rules.Calls);
    }

    [Theory]
    [MemberData(nameof(Protected))]
    public async Task With_another_role_the_operation_is_forbidden(string path, string body)
    {
        // Role names are case-sensitive.
        using var api = new TestApi { Authorization = "DevAuth RuleStudio.Viewer,rulesengine.studio" };

        var response = await api.PostAsync(path, body);

        response.AssertProblem(HttpStatusCode.Forbidden, "forbidden");
        Assert.Empty(api.Rules.Calls);
    }

    [Theory]
    [InlineData("DevAuth RulesEngine.Studio")]
    [InlineData("DevAuth RuleStudio.Viewer,RulesEngine.Studio")]
    [InlineData("devauth  RuleStudio.Viewer , RulesEngine.Studio")]
    public async Task With_the_role_both_operations_are_allowed(string authorization)
    {
        using var api = new TestApi { Authorization = authorization };

        var evaluation = await api.PostAsync(Requests.Evaluations, Inline);
        var validation = await api.PostAsync(Validate, Definition);

        Assert.True(evaluation.Status == HttpStatusCode.OK, evaluation.Text);
        Assert.True(validation.Status == HttpStatusCode.OK, validation.Text);
        Assert.True(validation.Json.GetProperty("valid").GetBoolean(), validation.Text);
    }

    [Theory]
    [InlineData("DevAuth")]
    [InlineData("DevAuth , ")]
    [InlineData("DevAuthRulesEngine.Studio")]
    [InlineData("Basic RulesEngine.Studio")]
    [InlineData("Bearer RulesEngine.Studio")]
    public async Task A_header_that_names_no_caller_is_unauthorized(string authorization)
    {
        using var api = new TestApi { Authorization = authorization };

        var response = await api.PostAsync(Validate, Definition);

        response.AssertProblem(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("DevAuth RuleStudio.Viewer")]
    public async Task Everything_else_stays_anonymous(string? authorization)
    {
        using var api = new TestApi { Authorization = authorization };

        var evaluation = await api.PostAsync(Requests.Evaluations, Requests.Spec);
        var explicitNull = await api.PostAsync(
            Requests.Evaluations,
            $$"""{ "ruleSetId": "loan-eligibility", "expression": null, "context": {{Requests.Context}} }""");

        Assert.True(evaluation.Status == HttpStatusCode.OK, evaluation.Text);
        Assert.True(explicitNull.Status == HttpStatusCode.OK, explicitNull.Text);
        string[] paths =
        [
            "/api/v1/rules", "/api/v1/context-schemas", "/api/v1/rulesets", "/api/v1/rulesets/loan-eligibility",
            "/health/live", "/health/ready", "/openapi/v1.json",
        ];
        foreach (var path in paths)
        {
            Assert.Equal(HttpStatusCode.OK, (await api.GetAsync(path)).Status);
        }
    }

    // Bodies that are otherwise answered with a 400 or a 422: none of that is told to a caller without the role.
    [Theory]
    [InlineData("""{ "expression": {} }""")]
    [InlineData("""{ "expression": { "kind": "nand" }, "contextSchema": "loan-application", "context": {} }""")]
    [InlineData("""{ "ruleSetId": "loan-eligibility", "expression": {}, "unknown": 1 }""")]
    [InlineData("""{ "expression": 5, "options": 5 }""")]
    public async Task An_inline_request_is_authorized_before_it_is_validated(string body)
    {
        using var anonymous = new TestApi { Authorization = null };
        using var other = new TestApi { Authorization = "DevAuth RuleStudio.Viewer" };

        (await anonymous.PostAsync(Requests.Evaluations, body))
            .AssertProblem(HttpStatusCode.Unauthorized, "unauthorized");
        (await other.PostAsync(Requests.Evaluations, body)).AssertProblem(HttpStatusCode.Forbidden, "forbidden");
    }

    [Theory]
    [InlineData("{", "application/json")]
    [InlineData("[]", "application/json")]
    [InlineData("{}", "application/json")]
    [InlineData("{}", "text/plain")]
    public async Task Validation_is_authorized_before_the_body_is_read(string body, string contentType)
    {
        using var api = new TestApi { Authorization = null }.With("MaxRequestBodyBytes", "1");

        var response = await api.PostAsync(Validate, body, contentType);

        response.AssertProblem(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task Disabled_inline_expressions_are_only_reported_to_a_caller_with_the_role()
    {
        using var api = new TestApi { Authorization = null }.With("AllowInlineExpressions", "false");

        var response = await api.PostAsync(Requests.Evaluations, Inline);

        response.AssertProblem(HttpStatusCode.Unauthorized, "unauthorized");
    }

    // A null setting keeps what the settings files of that environment say.
    [Theory]
    [InlineData("Production", "true")]
    [InlineData("Staging", "true")]
    [InlineData("Production", null)]
    [InlineData("Development", "false")]
    public async Task The_development_scheme_needs_both_the_environment_and_the_setting(
        string environment, string? setting)
    {
        using var api = new TestApi { EnvironmentName = environment };
        if (setting is not null)
        {
            api.With("Authentication:DevAuth", setting);
        }

        (string Path, string Body)[] operations = [(Requests.Evaluations, Inline), (Validate, Definition)];
        foreach (var (path, body) in operations)
        {
            (await api.PostAsync(path, body)).AssertProblem(HttpStatusCode.Unauthorized, "unauthorized");
        }

        var schemes = api.Services.GetRequiredService<IAuthenticationSchemeProvider>();
        Assert.Empty(await schemes.GetAllSchemesAsync());
        Assert.Equal(HttpStatusCode.OK, (await api.PostAsync(Requests.Evaluations, Requests.Spec)).Status);
    }

    [Fact]
    public async Task The_shipped_development_settings_register_the_development_scheme()
    {
        using var api = new TestApi { EnvironmentName = "Development" };
        using var client = api.StartClient();

        var schemes = api.Services.GetRequiredService<IAuthenticationSchemeProvider>();

        Assert.NotNull(await schemes.GetSchemeAsync("DevAuth"));
    }

    // Otherwise every request, anonymous ones included, would fail.
    [Fact]
    public void Incomplete_Entra_settings_stop_startup()
    {
        using var api = new TestApi()
            .WithHostSetting("AzureAd:ClientId", "22222222-2222-2222-2222-222222222222");

        var thrown = Record.Exception(() => api.StartClient());

        Assert.NotNull(thrown);
        Assert.Contains("IDW10106", thrown.ToString(), StringComparison.Ordinal);
    }

    // A shared endpoint would accept the tokens of any tenant, or of personal accounts.
    [Theory]
    [InlineData("common")]
    [InlineData("Organizations")]
    [InlineData("consumers")]
    [InlineData(" common")]
    [InlineData("contoso")]
    [InlineData("10.0.0.1")]
    [InlineData("contoso.com/../common")]
    public void A_tenant_id_that_does_not_name_one_tenant_stops_startup(string tenant)
    {
        using var api = EntraApi(tenant);

        var thrown = Record.Exception(() => api.StartClient());

        Assert.NotNull(thrown);
        Assert.Contains("AzureAd:TenantId", thrown.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("11111111-1111-1111-1111-111111111111")]
    [InlineData("contoso.onmicrosoft.com")]
    public async Task A_tenant_guid_or_domain_starts(string tenant)
    {
        using var api = EntraApi(tenant);

        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/health/ready")).Status);
    }

    // It would be used instead of the authority made from Instance and TenantId, past the check of the tenant.
    [Fact]
    public void An_authority_setting_stops_startup()
    {
        using var api = EntraApi("11111111-1111-1111-1111-111111111111")
            .WithHostSetting("AzureAd:Authority", "https://login.microsoftonline.com/common/v2.0");

        var thrown = Record.Exception(() => api.StartClient());

        Assert.NotNull(thrown);
        Assert.Contains("AzureAd:Authority", thrown.ToString(), StringComparison.Ordinal);
    }

    private static TestApi EntraApi(string tenant) =>
        new TestApi { Authorization = null }
            .WithHostSetting("AzureAd:Instance", "https://login.microsoftonline.com/")
            .WithHostSetting("AzureAd:TenantId", tenant)
            .WithHostSetting("AzureAd:ClientId", "22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task The_document_lists_401_and_403_for_the_protected_operations_only()
    {
        using var api = new TestApi();

        var paths = (await api.GetAsync("/openapi/v1.json")).Json.GetProperty("paths");

        foreach (var path in new[] { Requests.Evaluations, Validate })
        {
            var responses = paths.GetProperty(path).GetProperty("post").GetProperty("responses");
            Assert.True(responses.TryGetProperty("401", out _), path);
            Assert.True(responses.TryGetProperty("403", out _), path);
        }

        var rules = paths.GetProperty("/api/v1/rules").GetProperty("get").GetProperty("responses");
        Assert.False(rules.TryGetProperty("401", out _));
    }
}
