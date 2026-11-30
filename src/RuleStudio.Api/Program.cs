using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using RuleStudio.Api;
using RuleStudio.Api.Audit;
using RuleStudio.Api.Auth;
using RuleStudio.Api.Catalog;
using RuleStudio.Api.Conditions;
using RuleStudio.Api.ImportExport;
using RuleStudio.Api.Me;
using RuleStudio.Api.OpenApi;
using RuleStudio.Api.Publishing;
using RuleStudio.Api.RuleSets;
using RuleStudio.Api.Security;
using RuleStudio.Api.TestCases;
using RuleStudio.Api.TestRuns;
using RuleStudio.Api.Validation;
using RuleStudio.Application;
using RuleStudio.Application.Ports;
using RuleStudio.Application.Publishing;
using RuleStudio.Infrastructure.Conditions;
using RuleStudio.Infrastructure.Engine;
using RuleStudio.Infrastructure.ImportExport;
using RuleStudio.Infrastructure.Persistence;
using RuleStudio.Infrastructure.Publishing;
using RuleStudio.Infrastructure.RuleSets;
using RuleStudio.Infrastructure.TestCases;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("RuleStudio");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("ConnectionStrings:RuleStudio is not set.");
}

builder.Services.AddDbContext<RuleStudioDbContext>(options => options.UseRuleStudioDatabase(connectionString));

// Four eyes, when not configured: on in Production only.
builder.Services.AddOptions<StudioOptions>()
    .Configure(options => options.RequireFourEyes = builder.Environment.IsProduction())
    .Bind(builder.Configuration.GetSection(StudioOptions.Section));

builder.Services.AddStudioAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddStudioAuthorization();
builder.Services.AddApiAntiforgery(builder.Environment);
builder.Services.AddKeyStorage(builder.Configuration);
builder.Services.AddTrustedProxies(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddRuleSets();
builder.Services.AddConditions();
builder.Services.AddTesting();
builder.Services.AddPublishing();
builder.Services.AddImportExport();
builder.Services.AddScoped(services =>
{
    var options = services.GetRequiredService<IOptions<StudioOptions>>().Value;
    return new PublishPolicy(options.RequireFourEyes, options.RequireTestCasesToPublish);
});

// A token for the engine comes from the same Entra app registration as the sign-in.
builder.Services.AddEngineClient(builder.Configuration, builder.Environment, OpenIdConnectDefaults.AuthenticationScheme);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UnexpectedErrorHandler>();

// Parameters that cannot be bound throw, so that UnexpectedErrorHandler answers them as request-invalid.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddStudioOpenApi();
builder.Services.AddTelemetry(builder.Configuration);

// Structured logs. Scopes carry the trace and span ids that link a log line to its trace.
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
});
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

var app = builder.Build();

Telemetry.WarnAboutIgnoredEndpoints(
    app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("RuleStudio.Api.Telemetry"), app.Configuration);

// First: everything after it sees the scheme the caller used, not the proxy's.
app.UseTrustedProxies();
app.UseSecurityHeaders(app.Environment);
app.UseExceptionHandler();
app.UseStartedResponseErrors();

// Before authorisation: the SPA's files are public.
app.UseStaticFiles();

// Routing after them, so that no endpoint (a fallback for missing files, say) takes a file that exists.
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseApiAntiforgery();

// Every endpoint requires Viewer unless it names a policy: .RequireAuthorization(StudioPolicies.Editor).
var api = app.MapGroup("/api/v1");
api.MapMe();
api.MapCatalog();
api.MapRuleSets();
api.MapConditions();
api.MapValidation();
api.MapTestRuns();
api.MapTestCases();
api.MapPublishing();
api.MapImportExport();
api.MapAudit();

app.MapAuth();
app.MapOpenApi().AllowAnonymous();

// Liveness runs no check: the process answering is enough.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") })
    .AllowAnonymous();

app.MapSpa();

app.Run();
