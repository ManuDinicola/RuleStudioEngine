using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using RulesEngine.Api.Auth;
using RulesEngine.Api.Catalog;
using RulesEngine.Api.Evaluations;
using RulesEngine.Api.Http;
using RulesEngine.Api.Observability;
using RulesEngine.Api.Definitions;
using RulesEngine.Application.Ports.Driven;
using RulesEngine.Infrastructure.Configuration;
using RulesEngine.Rules;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRules(typeof(MinimumAgeRule).Assembly);
builder.Services.AddRuleSets(builder.Configuration);
builder.Services.AddEngineAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UnexpectedErrorHandler>();
builder.Services.AddSingleton<EvaluationMetrics>();
builder.Services.AddTelemetry(builder.Configuration);

// Structured logs. Scopes carry the trace and span ids that link a log line to its trace.
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
});
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddCheck<RuleSetHealthCheck>("rule-sets", tags: ["ready"]);
builder.Services.ConfigureHttpJsonOptions(
    options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

var app = builder.Build();

// Create every rule now, so that a missing dependency stops startup instead of failing a request.
app.Services.GetRequiredService<IRuleRegistry>();

Telemetry.WarnAboutIgnoredEndpoints(
    app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("RulesEngine.Api.Telemetry"), app.Configuration);

app.UseExceptionHandler();

// No request is authenticated on its way in: callers are anonymous unless an endpoint checks them (StudioAccess).
app.LeaveAuthenticationToEndpoints();

var api = app.MapGroup("/api/v1");
api.MapEvaluations();
api.MapContextSchemas();
api.MapRules();
api.MapRuleSets();

app.MapOpenApi();

// Liveness runs no check: the process answering is enough. Both are outside the API group, without authentication.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

app.Run();
